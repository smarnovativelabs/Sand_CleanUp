using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace CanEmAll
{
    // Owns the original items, so vacuuming never produces money or duplicates pool entries.
    public sealed class FactoryVacuumGun : MonoBehaviour
    {
        public FactoryPlayer player;
        public Transform visual, muzzle;
        public Material airflowMaterial;
        public AudioClip suctionSound, captureSound, ejectSound;
        FactoryVacuumAudio gunAudio;
        public int capacity = 20;
        public float range = 6, suctionSpeed = 12, shotSpeed = 9, shotInterval = .18f;
        public bool Selected { get; private set; }
        public bool Sucking { get; private set; }
        public int Count => stored.Count;
        public FactoryItemKind SelectedKind { get; private set; } = FactoryItemKind.Creature;
        public bool TouchSuck, TouchFire;
        // Opt-in adapter for the city scene; factory cargo behaviour is unchanged.
        public bool SandMode, SandSuction;
        public float SandMotorPitch { get; set; } = 1f;
        sealed class Cargo
        {
            public FactoryItem item;
            public Collider[] colliders;
            public bool[] enabled;
            public RigidbodyInterpolation interpolation;
            public Vector3 origin, scale, localCentre, startCentre, direction;
            public float started, duration, radius, barrelScale, speed, exitTravel;
        }
        readonly List<Cargo> stored = new List<Cargo>();
        readonly Collider[] nearby = new Collider[128];
        readonly RaycastHit[] rays = new RaycastHit[64];
        Cargo incoming, outgoing;
        float nextShot, nextScan;
        FactoryVacuumAirflow airflow;
        [Header("Scene UI")]
        public TextMeshProUGUI counter;
        Button equipButton;
        public GameObject actions;
        Vector3 restPosition;
        Quaternion restRotation;
        float recoilStarted = -10;
        const float EjectSeconds = .16f;
        public bool Ready => Selected && !player.input.Blocked && !player.Held && Time.timeScale > 0;
        void Start()
        {
            restPosition = visual.localPosition; restRotation = visual.localRotation;
            visual.gameObject.SetActive(false);
            var effect = new GameObject("Vacuum airflow"); effect.transform.SetParent(transform,false);
            airflow = effect.AddComponent<FactoryVacuumAirflow>();
            airflow.Initialize(muzzle, player.view.transform, airflowMaterial);
            // The airflow shader boosts RGB by 2.2; compensate to keep the sand golden.
            if (SandMode) airflow.Tint = new Color(0.85f / 2.2f, 0.65f / 2.2f, 0.35f / 2.2f, 1f);
            gunAudio = new FactoryVacuumAudio(transform, suctionSound, captureSound, ejectSound);
            if (!SandMode) CreateControls();
        }
        public void Toggle() => Select(!Selected);
        public void Select(bool value)
        {
            if (value && player.TutorialEquipmentLocked) return;
            if(!player.TutorialEquipmentLocked && (player.input.Blocked || player.Held || player.PunchPending || player.MeleeAttacking))return;
            if (Selected == value) return;
            player.ActionAudio.EquipmentChanged();
            if(value && player.bat)player.bat.Select(false);
            if(value && player.knife)player.knife.Select(false);
            if(value)player.DeselectGuns();
            Selected=value; TouchSuck=TouchFire=false;player.input.PunchHeld=false;
            if(!value){CancelIncoming();gunAudio?.Stop();}
        }
        public void CycleKind(){SelectedKind=SelectedKind==FactoryItemKind.Creature?FactoryItemKind.Can:FactoryItemKind.Creature;}
        void Update()
        {
            if (SandMode)
            {
                Sucking = Ready && SandSuction;
                visual.gameObject.SetActive(Ready);
                // The city adapter draws actual sand grains and local dust instead of wind rings.
                if (airflow) airflow.Clear();
                gunAudio?.Present(Ready, Sucking, SandMotorPitch);
                return;
            }
            if (Selected && player.TutorialEquipmentLocked) Select(false);
            UpdateOutgoing();
            var kb=Keyboard.current;var mouse=Mouse.current;
            if(kb!=null && (kb.vKey.wasPressedThisFrame || kb.digit3Key.wasPressedThisFrame))Toggle();
            if(Ready && kb!=null && kb.qKey.wasPressedThisFrame)CycleKind();
            if(Ready && mouse!=null && Mathf.Abs(mouse.scroll.ReadValue().y)>0)CycleKind();
            bool desktop=player.input.DesktopWorldPointer;
            Sucking=Ready && (TouchSuck || player.input.PunchHeld || (desktop && mouse!=null && mouse.leftButton.isPressed));
            bool firing=Ready && (TouchFire || (desktop && mouse!=null && mouse.rightButton.isPressed));
            visual.gameObject.SetActive(Ready);
            if(!Ready || !Sucking || firing)CancelIncoming();
            if(!Ready)TouchSuck=TouchFire=false;
            if(Sucking && !firing)
            {
                if(incoming==null && Count<capacity && Time.time>=nextScan){nextScan=Time.time+.05f;FindCargo();}
                PullIncoming();
            }
            if(firing)TriggerShot();
            if(actions)actions.SetActive(Ready);
            if(equipButton){equipButton.interactable=!player.TutorialEquipmentLocked&&!player.input.Blocked&&!player.Held&&!player.PunchPending;equipButton.GetComponentInChildren<TextMeshProUGUI>().text=Selected?"HANDS":"VACUUM";}
            if(counter)counter.text="VACUUM  "+Count+" / "+capacity+"\n"+(SelectedKind==FactoryItemKind.Can?"CANS":"CREATURES")+"  "+KindCount(SelectedKind);
            if(airflow){if(Ready)airflow.Present(Sucking && !firing);else airflow.Clear();}
            gunAudio?.Present(Ready, Sucking && !firing);
        }
        void LateUpdate() { if(visual)UpdateGunPose(); }
        public int KindCount(FactoryItemKind kind){int n=0;foreach(var c in stored)if(c.item && c.item.kind==kind)n++;return n;}
        public bool CanCollect(FactoryItem item)
        {
            if(!item || !item.gameObject.activeInHierarchy || !item.CanPickItem() || !item.Body || item.kind==FactoryItemKind.Crate)return false;
            var creature=item.GetComponent<FactoryCreature>();
            return !creature || (creature.Health<=0 && !creature.Delivering);
        }
        Vector3 Centre(FactoryItem item)=>item.Body.worldCenterOfMass;
        bool ClearLine(Vector3 from,Vector3 to,FactoryItem item)
        {
            Vector3 delta=to-from;int n=Physics.RaycastNonAlloc(from,delta.normalized,rays,delta.magnitude,FactoryBarrierLayer.QueryMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){var c=rays[i].collider;if(c.transform.IsChildOf(player.transform) || c.GetComponentInParent<FactoryItem>()==item)continue;return false;}return true;
        }
        void FindCargo()
        {
            var cam=player.view.transform;int n=Physics.OverlapSphereNonAlloc(cam.position,range,nearby,FactoryBarrierLayer.QueryMask,QueryTriggerInteraction.Ignore);
            FactoryItem best=null;float score=float.MaxValue;
            for(int i=0;i<n;i++){
                var item=nearby[i].GetComponentInParent<FactoryItem>();if(!CanCollect(item))continue;
                Vector3 d=Centre(item)-cam.position;float alignment=Vector3.Dot(cam.forward,d.normalized);
                float s=d.magnitude+(1-alignment)*10;
                if(alignment<.9f || s>=score || !ClearLine(cam.position,Centre(item),item) || !ClearLine(muzzle.position,Centre(item),item))continue;
                score=s;best=item;
            }
            if(best)BeginCollect(best);
        }
        public bool BeginCollect(FactoryItem item)
        {
            if(!Ready || incoming!=null || (Count+(outgoing!=null?1:0))>=capacity || !CanCollect(item) || Vector3.Distance(player.view.transform.position,Centre(item))>range || !ClearLine(muzzle.position,Centre(item),item))return false;
            if(item.Container)item.Container.Remove(item);
            var ragdoll=item.GetComponent<FactoryCreatureRagdoll>();if(ragdoll)ragdoll.Suspend();
            incoming=new Cargo{item=item,origin=item.transform.position,scale=item.transform.localScale,interpolation=item.Body.interpolation,colliders=item.GetComponentsInChildren<Collider>()};
            var bounds=new Bounds(Centre(item),Vector3.zero);bool hasBounds=false;
            foreach(var renderer in item.GetComponentsInChildren<Renderer>())
                if(renderer.enabled && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
                {if(!hasBounds){bounds=renderer.bounds;hasBounds=true;}else bounds.Encapsulate(renderer.bounds);}
            incoming.localCentre=item.transform.InverseTransformPoint(bounds.center);
            incoming.startCentre=bounds.center;incoming.radius=Mathf.Max(.08f,bounds.extents.magnitude);
            incoming.barrelScale=Mathf.Clamp(.045f/incoming.radius,.025f,.2f);
            incoming.started=Time.time;
            incoming.duration=Mathf.Clamp(Vector3.Distance(bounds.center,muzzle.position)/Mathf.Max(1,suctionSpeed),.25f,.65f);
            incoming.enabled=new bool[incoming.colliders.Length];
            for(int i=0;i<incoming.colliders.Length;i++){incoming.enabled[i]=incoming.colliders[i].enabled;incoming.colliders[i].enabled=false;}
            if(!item.Body.isKinematic){item.Body.linearVelocity=Vector3.zero;item.Body.angularVelocity=Vector3.zero;}
            item.Body.isKinematic=true;item.Body.interpolation=RigidbodyInterpolation.None;item.Claimed=true;
            item.itemCondition=ItemPickandPlace.ItemState.ready;
            return true;
        }
        void PullIncoming()
        {
            if(incoming==null)return;var item=incoming.item;
            if(!item || !ClearLine(muzzle.position,item.transform.position,item)){CancelIncoming();return;}
            float t=Mathf.Clamp01((Time.time-incoming.started)/incoming.duration);
            Vector3 destination=muzzle.position-player.view.transform.forward*.035f;
            Vector3 centre=Vector3.Lerp(incoming.startCentre,destination,t*t);
            float scale=Mathf.Lerp(1,incoming.barrelScale,Mathf.SmoothStep(0,1,t));
            SetCargoPose(incoming,centre,scale);
            if(t>=1){SelectedKind=item.kind;stored.Add(incoming);item.gameObject.SetActive(false);incoming=null;gunAudio?.Capture();}
        }
        static void SetCargoPose(Cargo cargo,Vector3 centre,float scale)
        {
            var item=cargo.item;
            item.transform.localScale=cargo.scale*scale;
            item.transform.position=centre-item.transform.TransformVector(cargo.localCentre);
            item.Body.position=item.transform.position;
        }
        public void SetSandPose(Vector3 position,Quaternion rotation)
        {
            restPosition=position;
            restRotation=rotation;
        }
        void UpdateGunPose()
        {
            // Apply the kick immediately and hold its peak for a rendered frame, even at 30 FPS.
            float t=Mathf.Clamp01((Time.time-recoilStarted-.03f)/.21f);
            float kick=1-Mathf.SmoothStep(0,1,t);
            visual.localPosition=restPosition+new Vector3(0,.01f,-.08f)*kick+(Sucking?new Vector3(Mathf.Sin(Time.time*55)*.0015f,Mathf.Cos(Time.time*47)*.0015f,0):Vector3.zero);
            visual.localRotation=Quaternion.Euler(-6* kick,0,0)*restRotation;
        }

        void Restore(Cargo cargo,Vector3 position)
        {
            var item=cargo.item;if(!item)return;
            item.transform.position=position;item.transform.localScale=cargo.scale;item.gameObject.SetActive(true);
            item.Body.position=position;item.Body.rotation=item.transform.rotation;
            for(int i=0;i<cargo.colliders.Length;i++)if(cargo.colliders[i])cargo.colliders[i].enabled=cargo.enabled[i];
            item.Claimed=false;item.Body.isKinematic=false;item.Body.useGravity=true;item.Body.interpolation=cargo.interpolation;
        }
        void CancelIncoming(){if(incoming==null)return;Restore(incoming,incoming.origin);incoming=null;}
        public bool TriggerShot()
        {
            if(Time.time<nextShot)return false;
            if(!Fire())return false;
            nextShot=Time.time+shotInterval;
            return true;
        }
        public bool Fire()
        {
            if(!Ready || outgoing!=null)return false;
            int index=stored.FindIndex(c=>c.item && c.item.kind==SelectedKind);
            // TYPE can point to an empty category while the other category still has cargo.
            // Eject available cargo instead of silently ignoring the button in that state.
            if(index<0)index=stored.FindIndex(c=>c.item);
            if(index<0)return false;
            var cam=player.view.transform;var cargo=stored[index];
            int mask=ShotMask;
            Vector3 target=cam.position+cam.forward*30;
            if(Physics.Raycast(cam.position,cam.forward,out var aim,30,mask,QueryTriggerInteraction.Ignore))target=aim.point;
            Vector3 origin=muzzle.position;
            Vector3 direction=(target-origin).normalized;
            float travel=shotSpeed*EjectSeconds;
            // Cargo leaves the barrel at barrel size, so only that small size needs clearance here.
            // Checking the full-size radius (~.75m for a corpse) refused every shot aimed down near the pit rim, floor or machines.
            // Shorten the visual exit near the floor/walls; the item then hits that surface through normal physics.
            float barrelRadius=cargo.radius*cargo.barrelScale;
            if(Physics.Linecast(cam.position,origin,mask,QueryTriggerInteraction.Ignore)
                || Physics.CheckSphere(origin,barrelRadius,mask,QueryTriggerInteraction.Ignore))return false;
            if(Physics.SphereCast(origin,barrelRadius,direction,out var obstruction,travel,mask,QueryTriggerInteraction.Ignore))
                travel=Mathf.Max(0,obstruction.distance-.025f);
            if(travel<.025f)return false;
            SelectedKind=cargo.item.kind;
            stored.RemoveAt(index);outgoing=cargo;
            cargo.startCentre=origin;cargo.direction=direction;cargo.started=Time.time;cargo.speed=shotSpeed;cargo.exitTravel=travel;
            SetCargoPose(cargo,origin,cargo.barrelScale);
            cargo.item.gameObject.SetActive(true);
            recoilStarted=Time.time;
            UpdateGunPose();
            if(airflow)airflow.Eject();
            gunAudio?.Eject();
            return true;
        }
        int ShotMask => FactoryBarrierLayer.QueryMask & ~(1<<player.gameObject.layer) & ~LayerMask.GetMask("Player Clip");
        void UpdateOutgoing()
        {
            if(outgoing==null)return;
            var cargo=outgoing;
            if(!cargo.item){outgoing=null;return;}
            float t=Mathf.Clamp01((Time.time-cargo.started)/EjectSeconds);
            float scale=Mathf.Lerp(cargo.barrelScale,1,Mathf.SmoothStep(0,1,t));
            Vector3 centre=cargo.startCentre+cargo.direction*(cargo.exitTravel*t);
            Vector3 previous=cargo.item.transform.TransformPoint(cargo.localCentre),delta=centre-previous;
            // Once the growing cargo would touch the floor/rim/wall, hand it to physics at its last clear pose
            // (continuous collision pushes it out) instead of silently putting it back in the gun.
            bool blocked=Physics.CheckSphere(centre,cargo.radius*scale,ShotMask,QueryTriggerInteraction.Ignore)
                || (delta.sqrMagnitude>.000001f && Physics.SphereCast(previous,cargo.radius*scale,delta.normalized,out _,delta.magnitude,ShotMask,QueryTriggerInteraction.Ignore));
            if(!blocked)SetCargoPose(cargo,centre,scale);
            if(t<1 && !blocked)return;
            outgoing=null;
            Restore(cargo,cargo.item.transform.position);
            cargo.item.Body.linearVelocity=cargo.direction*cargo.speed;
            cargo.item.Body.angularVelocity=Vector3.zero;
        }
        void ReturnOutgoingToStorage()
        {
            if(outgoing==null)return;
            if(outgoing.item){outgoing.item.gameObject.SetActive(false);stored.Add(outgoing);}
            outgoing=null;
        }
        public void ClearCreaturesForNewShift()
        {
            CancelIncoming();ReturnOutgoingToStorage();
            for(int i=stored.Count-1;i>=0;i--)if(!stored[i].item || stored[i].item.kind==FactoryItemKind.Creature){if(stored[i].item){stored[i].item.transform.localScale=stored[i].scale;stored[i].item.Claimed=false;}stored.RemoveAt(i);}
            TouchSuck=TouchFire=false;
        }
        void CreateControls()
        {
            if (actions) { actions.SetActive(false); return; }
            var hud=FindFirstObjectByType<FactoryHUD>();if(!hud)return;
            // The scene weapon strip owns equipment selection when present.
            if (!hud.GetComponent<FactoryWeaponSelection>())
                equipButton=MakeButton(hud.controls.transform,"VACUUM",new Vector2(650,65),Toggle);
            actions=new GameObject("Vacuum controls",typeof(RectTransform));actions.transform.SetParent(hud.controls.transform,false);
            var rect=(RectTransform)actions.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var type=MakeButton(actions.transform,"TYPE",new Vector2(800,65),CycleKind);
            var fire=MakeButton(actions.transform,"EJECT",new Vector2(950,65),null);var hold=fire.gameObject.AddComponent<FactoryVacuumHold>();hold.gun=this;
            if (hud.GetComponent<FactoryWeaponSelection>())
            {
                var typeRect=(RectTransform)type.transform; var fireRect=(RectTransform)fire.transform;
                typeRect.anchorMin=typeRect.anchorMax=fireRect.anchorMin=fireRect.anchorMax=new Vector2(1,0);
                typeRect.anchoredPosition=new Vector2(-310,390);
                fireRect.anchoredPosition=new Vector2(-140,390);
            }
            var label=new GameObject("Vacuum capacity",typeof(RectTransform),typeof(TextMeshProUGUI));label.transform.SetParent(actions.transform,false);counter=label.GetComponent<TextMeshProUGUI>();counter.font=hud.stats.font;counter.fontSize=22;counter.alignment=TextAlignmentOptions.Center;counter.raycastTarget=false;
            counter.rectTransform.anchorMin=counter.rectTransform.anchorMax=new Vector2(1,0);counter.rectTransform.anchoredPosition=new Vector2(-300,430);counter.rectTransform.sizeDelta=new Vector2(280,75);
        }
        Button MakeButton(Transform parent,string label,Vector2 position,UnityEngine.Events.UnityAction action)
        {
            var go=new GameObject(label,typeof(RectTransform),typeof(Image),typeof(Button));go.transform.SetParent(parent,false);
            var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=Vector2.zero;r.anchoredPosition=position;r.sizeDelta=new Vector2(130,54);
            go.GetComponent<Image>().color=new Color(.04f,.17f,.26f,.92f);var b=go.GetComponent<Button>();if(action!=null)b.onClick.AddListener(action);
            var text=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));text.transform.SetParent(go.transform,false);var t=text.GetComponent<TextMeshProUGUI>();t.text=label;t.fontSize=22;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;t.rectTransform.offsetMin=t.rectTransform.offsetMax=Vector2.zero;return b;
        }
        void OnDisable(){gunAudio?.Stop();TouchSuck=TouchFire=false;Sucking=false;CancelIncoming();ReturnOutgoingToStorage();if(visual)visual.gameObject.SetActive(false);if(airflow)airflow.Clear();}
    }
}


