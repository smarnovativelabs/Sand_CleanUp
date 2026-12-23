using UnityEngine;
using UnityEngine.UI;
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
        [SerializeField] MeshFilter specimen;
        [SerializeField] TMP_Text specimenTitle;
        [SerializeField] MeshRenderer specimenRenderer;
        [SerializeField] Transform scanner;
        [SerializeField] CanvasGroup cardFade;
        Camera view;
        CityHUD mainHud;
        Vector3 restEye;
        Quaternion restLook;
        float restFov,amount,raise=-1,unfold,subtitleEnd,scanStart,turnTime;
        Transform destination;
        Quaternion turnFrom,turnTo;
        int shown=-1;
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
            HideReview();
            cardFade.alpha=1;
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
            ClearGunHighlight();
            shown=-1;
            if(!view || !save)return;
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
        }
        void Review(int index)
        {
            if(index<0 || !Found(index)){HideReview();return;}
            if(shown==index)return;
            shown=index;
            var it=items[index];
            specimen.sharedMesh=it.field.GetComponent<MeshFilter>().sharedMesh;
            specimenRenderer.sharedMaterial=it.field.GetComponent<MeshRenderer>().sharedMaterial;
            specimenTitle.text=(fieldReview?"RECOVERED  /  ":"OUTPOST  /  ")+it.label;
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
            if(shown<0)return;
            unfold=Mathf.Min(1,unfold+Time.deltaTime*2);
            float ease=blend.Evaluate(unfold);
            float depth=Mathf.Max(view.nearClipPlane*3,.18f);
            float height=2*depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            var tr=specimen.transform;
            // Reserve the title and drag hint on compact displays as well as wide phones.
            var panel=(RectTransform)gesture.transform;
            var center=RectTransformUtility.WorldToScreenPoint(null,panel.TransformPoint(panel.rect.center));
            float available=panel.rect.height*panel.lossyScale.y*.44f/Mathf.Max(1,view.pixelHeight);
            tr.localScale=Vector3.one*(height*Mathf.Min(gesture.screenHeight,available)*Mathf.Lerp(.12f,1,ease));
            tr.SetPositionAndRotation(view.ScreenToWorldPoint(new(center.x,center.y-view.pixelHeight*.08f*(1-ease),depth)),
                eye.rotation*gesture.Turn(ease));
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
                float x=Mathf.Clamp(point.x,.035f,.965f)-.5f;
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
