using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using TMPro;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    public sealed partial class OutpostTutorial
    {
        [System.Serializable] public class RadioCue
        {
            public AudioClip audio;
            [TextArea] public string subtitle;
        }
        [Header("Mara • one line per stage, then first discovery")]
        public RadioCue[] radio;
        public TMP_Text radioName;
        [SerializeField] AudioSource speaker,foley;
        [SerializeField] AudioClip latch,scanTone,discovery,confirmTone;
        [SerializeField] RectTransform captions,arrow,halo;
        [SerializeField] TMP_Text dialogue;
        [SerializeField] Button repeat;
        [Header("Interaction shots • equipment, artifacts, collectables, map")]
        [SerializeField] Transform[] shots;
        [SerializeField,Range(.15f,1f)] float travel=.46f;
        [SerializeField,Range(42,85)] float lens=65;
        [SerializeField,Range(1f,1.2f)] float equipmentZoom=1.12f;
        [SerializeField] AnimationCurve blend=AnimationCurve.EaseInOut(0,0,1,1);
        [SerializeField] AnimationCurve equipLift=AnimationCurve.EaseInOut(0,0,1,1);
        [SerializeField,Range(.25f,1.4f)] float equipTime=.68f;
        [SerializeField] Vector3 drawOffset=new(.14f,-.55f,-.11f);
        [SerializeField] Vector3 drawAngle=new(32,15,-22);
        [Header("Recovery viewer")]
        [SerializeField] RecoveryInspection gesture;
        RecoverySparkles sparkles;
        [SerializeField] MeshFilter specimen;
        [SerializeField] TMP_Text specimenTitle;
        [SerializeField] MeshRenderer specimenRenderer;
        [SerializeField] Transform scanner;
        [SerializeField] CanvasGroup cardFade;
        [SerializeField,Range(.8f,2.5f)] float gunPreviewScale=1.45f;
        Camera view;
        CityHUD mainHud;
        Vector3 restEye;
        Quaternion restLook;
        float restFov,amount,raise=-1,unfold,subtitleEnd,scanStart,turnTime;
        Transform destination;
        Quaternion turnFrom,turnTo;
        int shown=-1;
        bool gunPreview,flyFromShelf;
        Vector3 shelfStartPos;
        Quaternion shelfStartRot;
        float shelfStartScale;
        Vector3 destinationPoint;
        bool guiding,fieldReview;
        float pendingAt;
        int pending=-1;
        RadioCue currentLine,nextOrder,interrupted;
        readonly System.Collections.Generic.Queue<RadioCue> reports=new();
        internal void ClearMissionRadio()
        {
            reports.Clear();currentLine=interrupted=nextOrder=null;
            pending=-1;subtitleEnd=0;
            if(speaker)speaker.Stop();
        }
        internal void MissionLine(RadioCue line,bool result=false)
        {
            if(line==null || !line.audio)return;
            pending=-1;
            nextOrder=null;
            if(result)reports.Enqueue(line);
            else nextOrder=line;
        }

        void PreparePresentation()
        {
            view=save.player.player.view;
            mainHud=controls.GetComponentInParent<CityHUD>(true);
            if(!mainHud)mainHud=FindFirstObjectByType<CityHUD>();
            repeat.onClick.AddListener(()=>{if(currentLine!=null)PlayRadio(currentLine);});
            arrow.gameObject.SetActive(false);
            halo.gameObject.SetActive(false);
            scanner.gameObject.SetActive(false);
            SetupCupboards();
            HideReview();
            cardFade.alpha=1;
        }
        struct CupboardTarget
        {
            public Collider collider;
            public MeshRenderer highlight;
            public Transform anchor;
            public string page;
        }
        readonly CupboardTarget[] shelves=new CupboardTarget[3];
        int hoveredShelf=-1;
        static readonly System.Collections.Generic.List<RaycastResult> uiHits=new(8);
        void SetupCupboards()
        {
            // Only the look surface owns world taps. It rejects swipes, holds
            // and cancelled gestures before handing us a release position.
            foreach(var area in controls.GetComponentsInChildren<CanEmAll.FactoryTouchArea>(true))
                if(!area.isJoystick)area.TryWorldTap=TryTapCupboard;
            Transform[] racks={gunRack,archiveRack,keepsakeRack};
            string[] pages={"Equipment","Artifacts","Collectables"};
            var boxes=FindObjectsByType<BoxCollider>(FindObjectsSortMode.None);
            for(int i=0;i<3;i++)
            {
                shelves[i]=new CupboardTarget{anchor=racks[i],page=pages[i]};
                if(!racks[i])continue;
                BoxCollider best=null;
                float bestDist=1.5f*1.5f;
                foreach(var box in boxes)
                {
                    if(!box || !box.GetComponent<MeshFilter>())continue;
                    float d=(box.transform.position-racks[i].position).sqrMagnitude;
                    if(d<bestDist){bestDist=d;best=box;}
                }
                if(!best)continue;
                shelves[i].collider=best;
                var mf=best.GetComponent<MeshFilter>();
                if(!mf || !mf.sharedMesh || !gunOutline)continue;
                var existing=best.transform.Find("Cupboard Highlight");
                var go=existing?existing.gameObject:new GameObject("Cupboard Highlight");
                if(!existing)go.transform.SetParent(best.transform,false);
                if(!go.TryGetComponent<MeshFilter>(out var highlightFilter))highlightFilter=go.AddComponent<MeshFilter>();
                highlightFilter.sharedMesh=mf.sharedMesh;
                if(!go.TryGetComponent<MeshRenderer>(out var mr))mr=go.AddComponent<MeshRenderer>();
                int subCount=Mathf.Max(1,mf.sharedMesh.subMeshCount);
                var mats=new Material[subCount];
                for(int m=0;m<subCount;m++)mats[m]=gunOutline;
                mr.sharedMaterials=mats;
                mr.shadowCastingMode=ShadowCastingMode.Off;
                mr.receiveShadows=false;
                mr.enabled=false;
                shelves[i].highlight=mr;
            }
        }
        bool CanOpenShelf(string shelfPage)=>shelfPage=="Equipment"?(stage==Stage.Issue || stage>=Stage.Dig):stage>=Stage.Dig;
        internal void ClearCupboardHover()
        {
            hoveredShelf=-1;
            for(int i=0;i<shelves.Length;i++)
                if(shelves[i].highlight)shelves[i].highlight.enabled=false;
        }
        bool PointerOverHudButton(Vector2 pos)
        {
            if(Cursor.lockState==CursorLockMode.Locked)return false;
            var es=EventSystem.current;
            if(!es)return false;
            var ped=new PointerEventData(es){position=pos};
            uiHits.Clear();
            es.RaycastAll(ped,uiHits);
            for(int i=0;i<uiHits.Count;i++)
                if(uiHits[i].gameObject.GetComponentInParent<Selectable>())return true;
            return false;
        }
        bool TryTapCupboard(Vector2 position)
        {
            if(!isActiveAndEnabled || !save || !save.player.player.input.UseTouchControls ||
               save.Opening || Modal || amount>0 || Time.timeScale<=0 ||
               !Inside(eye.position) || eye.position.y>22)return false;
            int shelf=ShelfAt(view.ScreenPointToRay(position));
            if(shelf<0)return false;
            Open(shelves[shelf].page);
            return true;
        }
        int ShelfAt(Ray ray)
        {
            if(Physics.Raycast(ray,out var hit,cupboardRange+2.2f,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore))
            {
                for(int i=0;i<shelves.Length;i++)
                {
                    if(shelves[i].collider!=hit.collider || !CanOpenShelf(shelves[i].page))continue;
                    if(shelves[i].anchor && Planar(eye.position,shelves[i].anchor.position)<=cupboardRange+1.5f)
                        return i;
                }
            }
            return -1;
        }
        void UpdateCupboardHover()
        {
            if(!Inside(eye.position) || eye.position.y>22){ClearCupboardHover();return;}
            var input=save.player.player.input;
            var mouse=Mouse.current;
            bool pointerRay=!input.UseTouchControls && Cursor.lockState!=CursorLockMode.Locked && mouse!=null;
            Ray ray=pointerRay?view.ScreenPointToRay(mouse.position.ReadValue()):new Ray(eye.position,eye.forward);
            int hitShelf=ShelfAt(ray);
            if(hoveredShelf!=hitShelf)
            {
                hoveredShelf=hitShelf;
                for(int i=0;i<shelves.Length;i++)
                    if(shelves[i].highlight)shelves[i].highlight.enabled=i==hoveredShelf;
                if(hoveredShelf>=0)Offer(shelves[hoveredShelf].page);
            }
            if(!input.UseTouchControls && hoveredShelf>=0 && mouse!=null &&
               mouse.leftButton.wasPressedThisFrame && !PointerOverHudButton(mouse.position.ReadValue()))
                Open(shelves[hoveredShelf].page);
        }
        bool SoundEnabled=>!mainHud || mainHud.AudioOn(false);
        internal void PlayScanTone()=>Sound(scanTone);
        void Sound(AudioClip clip)
        {
            if(clip && SoundEnabled)foley.PlayOneShot(clip);
        }
        void StageCue()
        {
            if(CampaignOpen && save.campaign && save.campaign.jobs[0].presentation)
            {
                if(stage==Stage.Dig)
                {
                    Sound(scanTone);
                    MissionLine(save.campaign.jobs[0].presentation.briefing);
                }
                return;
            }
            pending=(int)stage-1;
            pendingAt=Time.time+.16f;
            if(stage==Stage.Done)Sound(confirmTone);
            if(stage==Stage.Table || stage==Stage.Dig)Scan();
        }
        void Speak(int index)
        {
            pending=-1;
            if(index<0 || index>=radio.Length)return;
            PlayRadio(radio[index]);
        }
        void PlayRadio(RadioCue line)
        {
            currentLine=line;
            speaker.Stop();
            speaker.clip=line.audio;
            if(line.audio && SoundEnabled)speaker.Play();
            int split=line.subtitle.IndexOf("   /   ",System.StringComparison.Ordinal);
            if(radioName)radioName.text=split<0?"MARA":line.subtitle.Substring(0,split).ToUpperInvariant();
            dialogue.text=split<0?line.subtitle:line.subtitle.Substring(split+7);
            subtitleEnd=Time.time+Mathf.Max(2.2f,line.audio?line.audio.length+.3f:line.subtitle.Length*.06f);
            captions.SetAsLastSibling();
        }
        void RadioFrame()
        {
            if(touring)return;
            bool canTalk=!save.Opening && Time.timeScale>0 && (Modal || controls.gameObject.activeInHierarchy && !save.player.player.input.Blocked);
            if(amount>0 && !destination){if(captions.gameObject.activeSelf)captions.gameObject.SetActive(false);return;}
            if(!canTalk)
            {
                if(captions.gameObject.activeSelf)captions.gameObject.SetActive(false);
                if(speaker.isPlaying)
                {
                    speaker.Stop();
                    if(pending<0)interrupted=currentLine;
                }
                subtitleEnd=0;
                return;
            }
            if(interrupted!=null)
            {
                PlayRadio(interrupted);interrupted=null;
            }
            if(!SoundEnabled && speaker.isPlaying)speaker.Stop();
            if(!Modal && !speaker.isPlaying && Time.time>=subtitleEnd)
            {
                if(reports.Count>0)PlayRadio(reports.Dequeue());
                else if(nextOrder!=null && (!save.campaign || !save.campaign.ShowingReward)){PlayRadio(nextOrder);nextOrder=null;}
            }
            if(pending>=0 && Time.time>=pendingAt && (!speaker.isPlaying || Time.time>=subtitleEnd-.25f))Speak(pending);
            bool show=Time.time<subtitleEnd;
            if(captions.gameObject.activeSelf!=show)captions.gameObject.SetActive(show);
        }
        void OnDisable()
        {
            ClearCupboardHover();
            ClearGunHighlight();
            shown=-1;
            if(!view || !save)return;
            RefreshGunRack();
            RefreshShelves();
            bool releasing=amount>0;
            if(releasing)
            {
                eye.SetLocalPositionAndRotation(restEye,restLook);
                view.fieldOfView=restFov;
                view.ResetProjectionMatrix();
                amount=0;
            }
            if(speaker)speaker.Stop();
            if(foley)foley.Stop();
            if(captions)captions.gameObject.SetActive(false);
            if(specimen)specimen.gameObject.SetActive(false);
            if((Modal || releasing) && controls && save.player && save.player.player && save.player.player.input)
            {
                panel.gameObject.SetActive(false);
                controls.gameObject.SetActive(true);
                save.player.player.input.Blocked=false;
            }
        }
        void EnterShot()
        {
            if(!fieldReview)
            {
                destination=shots[page switch {"Equipment"=>0,"Artifacts"=>1,"Collectables"=>2,_=>3}];
                if(amount<=0)
                {
                    restEye=eye.localPosition;restLook=eye.localRotation;restFov=view.fieldOfView;
                }
                if(page=="City map")Scan();else Sound(confirmTone);
            }
            cardFade.alpha=0;
        }
        void ExitShot()
        {
            destination=null;
            HideReview();
            fieldReview=false;
        }
        void ReleaseControls()
        {
            save.player.player.input.ResetTouch();
            save.player.player.input.Blocked=false;
            controls.gameObject.SetActive(true);
            if(issued)save.vacuum.original.Select(true);
        }
        // Stay inside the stair railing, even when the tallest model turns broadside.
        internal const float SiteAzimuth=90f;
        public static void SiteFrame(Bounds bounds,Vector3 table,out Vector3 position,out Quaternion rotation)
        {
            float h=bounds.extents.y;
            float angle=Mathf.Lerp(36f,14f,Mathf.Clamp01(h*2));
            rotation=Quaternion.Euler(angle,SiteAzimuth,0);
            // Aim slightly below centre to allow for the near edge of the rotating footprint.
            position=table+Vector3.up*(OutpostCampaign.SiteHeight-.01f+h)-rotation*Vector3.forward*2.6f;
        }
        float siteFov=50f;
        void AnimateCamera()
        {
            if(!destination && amount<=0)return;
            amount=Mathf.MoveTowards(amount,destination?1:0,Time.deltaTime/travel);
            float u=blend.Evaluate(amount);
            eye.SetPositionAndRotation(Vector3.Lerp(eye.parent.TransformPoint(restEye),lastShotPosition,u),
                Quaternion.Slerp(eye.parent.rotation*restLook,lastShotRotation,u));
            float framed=page=="Inspect site"?Mathf.Max(siteFov,2*Mathf.Atan(.61f/view.aspect)*Mathf.Rad2Deg):
                Mathf.Max(lens,2*Mathf.Atan(.99f/Mathf.Max(1,view.aspect))*Mathf.Rad2Deg);
            if(page=="Equipment")
            {
                // Limit horizontal magnification on narrower screens to keep the Disc clear of the panel.
                float halfHeight=Mathf.Tan(lens*.5f*Mathf.Deg2Rad)/equipmentZoom;
                framed=2*Mathf.Atan(Mathf.Max(halfHeight,1f/view.aspect))*Mathf.Rad2Deg;
            }
            view.fieldOfView=Mathf.Lerp(restFov,framed,u);
            // Off-centre frustum keeps the cabinet vertical beside the briefing card.
            var matrix=Matrix4x4.Perspective(view.fieldOfView,view.aspect,view.nearClipPlane,view.farClipPlane);
            // The full mission card has no adjacent preview. Keep its pixels and touch targets aligned.
            matrix.m02=page=="Mission board" || page=="Inspect site" || page=="Briefing"?0:.505f*u;
            view.projectionMatrix=matrix;
            if(amount==0)
            {
                eye.SetLocalPositionAndRotation(restEye,restLook);
                view.fieldOfView=restFov;
                view.ResetProjectionMatrix();
                ReleaseControls();
            }
        }
        Vector3 lastShotPosition;
        Quaternion lastShotRotation;
        void StartEquip()
        {
            raise=0;
            Sound(latch);
        }
        void Scan()
        {
            scanStart=Time.time;
            scanner.gameObject.SetActive(true);
            Sound(scanTone);
        }
        void TurnMap(bool north)
        {
            turnFrom=projection.localRotation;
            turnTo=north?mapNorth:(turnTime>0?turnTo:turnFrom)*Quaternion.Euler(0,45,0);
            turnTime=.35f;
            Scan();
        }
        void HideReview()
        {
            gesture.gameObject.SetActive(false);
            specimen.gameObject.SetActive(false);
            shown=-1;
            gunPreview=false;
            flyFromShelf=false;
        }
        void Review(int index)
        {
            if(index<0 || !Found(index)){HideReview();return;}
            var it=items[index];
            specimenTitle.text=(fieldReview?"RECOVERED  /  ":"OUTPOST  /  ")+it.label;
            if(shown==index)return;
            shown=index;
            gunPreview=false;
            if(!sparkles)
                sparkles=SandHudArt.Stretch(gesture.transform,"Find sparkles").gameObject.AddComponent<RecoverySparkles>();
            sparkles.enabled=true;
            flyFromShelf=!fieldReview && it.slot;
            if(flyFromShelf)
            {
                var slotFilter=it.slot.GetComponent<MeshFilter>();
                var slotBounds=slotFilter && slotFilter.sharedMesh?slotFilter.sharedMesh.bounds:new Bounds(Vector3.zero,Vector3.one);
                shelfStartPos=it.slot.transform.TransformPoint(slotBounds.center);
                shelfStartRot=it.slot.transform.rotation;
                shelfStartScale=it.slot.transform.lossyScale.x;
            }
            specimen.sharedMesh=it.field.GetComponent<MeshFilter>().sharedMesh;
            specimenRenderer.sharedMaterial=it.field.GetComponent<MeshRenderer>().sharedMaterial;
            unfold=0;
            gesture.ResetPose();
            gesture.gameObject.SetActive(true);
            specimen.gameObject.SetActive(true);
        }
        void ReviewGun(int gun)
        {
            if(gun<0 || !gunRack){HideReview();return;}
            var gunSlot=gunRack.Find("Vacuum "+(gun+1));
            var filter=gunSlot?gunSlot.GetComponentInChildren<MeshFilter>(true):null;
            var mr=gunSlot?gunSlot.GetComponentInChildren<MeshRenderer>(true):null;
            if(!filter || !filter.sharedMesh || !mr){HideReview();return;}
            int key=-2-gun;
            var locker=save.upgrades?save.upgrades.locker:null;
            string label=locker && gun<locker.models.Length?locker.models[gun].label:gun switch{0=>"Standard",1=>"Wide",_=>"Disc"};
            string tag=locker?(locker.Owned(gun)?(gun==locker.Equipped && issued?"EQUIPPED":"OWNED"):(locker.Unlocked(gun)?(gun==0?"FREE":"AVAILABLE"):"LOCKED")):"OUTPOST";
            specimenTitle.text=tag+"  /  "+label;
            if(shown==key)return;
            shown=key;
            gunPreview=true;
            if(sparkles)sparkles.enabled=false;
            flyFromShelf=true;
            shelfStartPos=mr.transform.TransformPoint(filter.sharedMesh.bounds.center);
            shelfStartRot=mr.transform.rotation;
            shelfStartScale=mr.transform.lossyScale.x;
            specimen.sharedMesh=filter.sharedMesh;
            specimenRenderer.sharedMaterial=mr.sharedMaterial;
            unfold=0;
            gesture.ResetPose();
            gesture.gameObject.SetActive(true);
            specimen.gameObject.SetActive(true);
        }
        void Reveal(int id)
        {
            fieldReview=true;
            Open(items[id].code.StartsWith("AR")?"Artifacts":"Collectables");
            Draw(id);
            back.gameObject.SetActive(false);
            Sound(discovery);
            if((Mask & (Mask-1))==0)
            {
                if(CampaignOpen && save.campaign)reports.Enqueue(radio[14]);
                else Speak(14);
            }
        }
        void ReviewFrame()
        {
            if(shown==-1)return;
            unfold=Mathf.Min(1,unfold+Time.deltaTime*(flyFromShelf?1.8f:2f));
            float ease=blend.Evaluate(unfold);
            float depth=Mathf.Max(view.nearClipPlane*3,.18f);
            float height=2*depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            var tr=specimen.transform;
            // Reserve the title and drag hint on compact displays as well as wide phones.
            var panel=(RectTransform)gesture.transform;
            var center=RectTransformUtility.WorldToScreenPoint(null,panel.TransformPoint(panel.rect.center));
            float available=panel.rect.height*panel.lossyScale.y*.44f/Mathf.Max(1,view.pixelHeight);
            if(!gunPreview && sparkles)
                sparkles.Tick(Mathf.Min(gesture.screenHeight,available)*view.pixelHeight/Mathf.Max(.001f,panel.lossyScale.y),unfold);
            var bounds=specimen.sharedMesh?specimen.sharedMesh.bounds:new Bounds(Vector3.zero,Vector3.one);
            if(treasureOpen && chestLid && chestLid.gameObject.activeSelf)FrameChest(ref bounds);
            float maxExtent=Mathf.Max(.001f,Mathf.Max(bounds.extents.x,Mathf.Max(bounds.extents.y,bounds.extents.z)));
            float fit=.5f/maxExtent;
            float targetScale=height*Mathf.Min(gesture.screenHeight,available)*fit*(gunPreview?gunPreviewScale:1f);
            Quaternion turn=gesture.Turn(ease);
            Quaternion targetRot=eye.rotation*turn;
            if(flyFromShelf)
            {
                Vector3 targetCenter=view.ScreenToWorldPoint(new(center.x,center.y,depth));
                Vector3 curCenter=Vector3.Lerp(shelfStartPos,targetCenter,ease);
                Quaternion curRot=Quaternion.Slerp(shelfStartRot,targetRot,ease);
                float curScale=Mathf.Lerp(shelfStartScale,targetScale,ease);
                tr.localScale=Vector3.one*curScale;
                tr.SetPositionAndRotation(curCenter-curRot*(bounds.center*curScale),curRot);
                return;
            }
            float scale=targetScale*Mathf.Lerp(.12f,1,ease);
            tr.localScale=Vector3.one*scale;
            Vector3 targetPos=view.ScreenToWorldPoint(new(center.x,center.y-view.pixelHeight*.08f*(1-ease),depth));
            if(treasureOpen)
            {
                // The preview is off-axis. Face the lens and show the open top.
                var facing=Quaternion.LookRotation(targetPos-eye.position,eye.up);
                targetRot=facing*Quaternion.Euler(-34,shown==-10?0:14,0)*turn*Quaternion.Euler(0,180,0);
            }
            tr.SetPositionAndRotation(targetPos-targetRot*(bounds.center*scale),targetRot);
        }
        bool markerBelow;
        void GuideFrame()
        {
            if(!guiding || Modal || !controls.gameObject.activeInHierarchy)return;
            // Keep the destination cached while the truck takes priority, even inside
            // the truck marker's 15 m cutoff and throughout the pour.
            var gun=save.vacuum;
            bool unloading=gun.truck && (gun.TankFull || gun.State==VacuumGun.Mode.Dumping);
            bool climbing=save.player.Ladder && save.player.Ladder.IsClimbing;
            bool show=!unloading && !climbing && (!walkingGuide || (Planar(eye.position,destinationPoint)>1.5f &&
                !(stage==Stage.Issue && action.gameObject.activeSelf)));
            if(arrow.gameObject.activeSelf!=show)arrow.gameObject.SetActive(show);
            if(!show)
            {
                if(halo.gameObject.activeSelf)halo.gameObject.SetActive(false);
                return;
            }
            var area=lessonHud.rect;
            // Project every frame so a camera turn never leaves a stale turn
            // instruction over an already visible door or cupboard.
            var point=view.WorldToViewportPoint(destinationPoint);
            bool inFront=point.z>view.nearClipPlane;
            bool across=inFront && point.x>=.045f && point.x<=.855f;
            // Keep the whole chevron below the clearance panel, radio and
            // completion card, including while looking steeply down the ramp.
            float ceiling=point.x<.36f || point.x>.83f || captions.gameObject.activeSelf?.65f:.80f;
            if(save.campaign && save.campaign.receipt && save.campaign.receipt.activeSelf &&
               point.x>.22f && point.x<.78f)ceiling=.52f;
            bool bracket=!walkingGuide && across && point.x>.15f && point.x<.85f && point.y>.22f && point.y<ceiling-.04f;
            if(halo.gameObject.activeSelf!=bracket)halo.gameObject.SetActive(bracket);
            if(bracket)
            {
                halo.anchorMin=halo.anchorMax=new Vector2(point.x,point.y);
                var site=save.campaign?save.campaign.Active:null;
                float pulse=site && site.LastPatch && !save.campaign.reducedMotion ?
                    1.18f+.17f*Mathf.Sin(Time.time*5):1;
                halo.localScale=Vector3.one*pulse;
            }
            Vector2 marker;
            if(across)
            {
                turnSide=0;
                // Only move below the target if the top HUD leaves no space.
                // Keep a margin before switching back when the camera bobs.
                markerBelow=point.y>ceiling-(markerBelow?.16f:.09f);
                float inset=Mathf.Clamp((arrow.rect.width*.5f*arrow.localScale.x+6f)/area.width,.035f,.5f);
                float x=Mathf.Clamp(point.x,inset,1f-inset)-.5f;
                float y=markerBelow?Mathf.Min(point.y-.10f,ceiling):Mathf.Clamp(point.y+.10f,.23f,ceiling);
                marker=new Vector2(x*area.width,(y-.5f)*area.height);
                arrow.localRotation=Quaternion.Euler(0,0,markerBelow?90:-90);
            }
            else
            {
                var offset=destinationPoint-eye.position;
                float right=Vector3.Dot(offset,eye.right);
                if(inFront || turnSide==0 || Mathf.Abs(right)>.12f*offset.magnitude)
                    turnSide=right<0?-1:1;
                marker=new Vector2(turnSide*area.width*.31f,0);
                arrow.localRotation=Quaternion.Euler(0,0,turnSide<0?180:0);
            }
            arrow.anchoredPosition=mainHud?mainHud.AvoidLadderHint(marker):marker;
        }
        void PresentationFrame()
        {
            RadioFrame();
            if(save.campaign && save.campaign.Ready)
                save.campaign.UpdateReceipt(captions.gameObject.activeSelf || Modal || !controls.gameObject.activeInHierarchy);
            if(save.Opening || Time.timeScale<=0)return;
            if(destination){lastShotPosition=destination.position;lastShotRotation=destination.rotation;}
            if(destination && InspectingSite && CanInspect)
            {
                var model=save.campaign.focus;
                siteFov=model.sharedMesh.bounds.extents.y>.4f?54f:50f;
                SiteFrame(model.sharedMesh.bounds,Table,out lastShotPosition,out lastShotRotation);
            }
            AnimateCamera();
            if(Modal && cardFade.alpha<1)cardFade.alpha=Mathf.MoveTowards(cardFade.alpha,1,Time.deltaTime*5);
            ReviewFrame();
            GuideFrame();
            if(raise>=0 && amount==0 && !Modal)
            {
                raise=Mathf.Min(1,raise+Time.deltaTime/equipTime);
                var gun=save.vacuum.original.visual;
                float u=1-equipLift.Evaluate(raise);
                gun.localPosition+=drawOffset*u;
                gun.localRotation*=Quaternion.Euler(drawAngle*u);
                if(raise>=1)raise=-1;
            }
            if(turnTime>0)
            {
                turnTime=Mathf.Max(0,turnTime-Time.deltaTime);
                projection.localRotation=Quaternion.Slerp(turnFrom,turnTo,blend.Evaluate(1-turnTime/.35f));
            }
            if(scanner.gameObject.activeSelf)
            {
                float t=(Time.time-scanStart)/1.35f;
                scanner.localPosition=Vector3.up*(.025f+.52f*Mathf.Repeat(t*2,1));
                if(t>=1)scanner.gameObject.SetActive(false);
            }
        }
    }
}
