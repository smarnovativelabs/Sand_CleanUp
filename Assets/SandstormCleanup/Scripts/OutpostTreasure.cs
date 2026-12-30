using System.Collections;
using AdsMediation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    public sealed partial class OutpostTutorial
    {
        // Array order is the checkpoint ID. These street samples were checked with BurialPoint.
        static readonly Vector2[] pockets={
            new(-8,195),new(-39,160),new(32,160),new(-78,116),new(-6,116),new(62,116),
            new(-39,75),new(32,75),new(-78,29),new(-6,29),new(62,29),new(-39,-15),
            new(32,-15),new(-78,-66),new(-8,-64),new(62,-66),new(-39,-113),new(32,-113),
            new(-78,-151),new(-6,-151),new(62,-151),new(-82,-19),new(32,197),new(-78,160),
            new(-6,75),new(-39,-66),new(32,-66),
            new(-39,116),new(-39,-151),
            new(32,116),new(32,-151)
        };
        static readonly string[] prizes={"Gold Trio","Gold Sack","Gold Chest"};
        [System.Serializable] public struct TreasureRecord
        {
            public int seed,claimed,pending; // pending is one-based, zero means no preview.
            public int shuffledCount;
        }
        internal TreasureRecord TreasureState=>treasure;
        TreasureRecord treasure;
        readonly Vector3[] buried=new Vector3[pockets.Length];
        readonly int[] payout=new int[pockets.Length];
        readonly int[] kind=new int[pockets.Length];
        readonly GameObject[] models=new GameObject[3];
        bool treasureOpen,watchingTreasure,coinFlight;
        int adTicket;
        [Header("Treasure reward")]
        [SerializeField] RectTransform treasurePanel;
        [SerializeField] Button doubleKey,takeKey;
        [SerializeField] TMP_Text prizeCount,adHint;
        RectTransform coinTarget;
        Transform chestLid;
        float lidTime;
        readonly RectTransform[] flying=new RectTransform[7];

        void PrepareTreasures()
        {
            for(int i=0;i<pockets.Length;i++)
            {
                Vector3 p=new(pockets[i].x,0,pockets[i].y);
                p.y=save.burial.SurfaceHeight(p)-1.25f;
                buried[i]=p;
            }
            for(int i=0;i<models.Length;i++)
                models[i]=Resources.Load<GameObject>("CoinFinds/"+prizes[i]);
            coinTarget=mainHud?mainHud.CoinTarget:null;
            treasurePanel.gameObject.SetActive(false);
            doubleKey.onClick.AddListener(WatchTreasure);
            takeKey.onClick.AddListener(()=>CollectTreasure(false));
            RestoreTreasures(default);
        }

        internal void RestoreTreasures(TreasureRecord state)
        {
            if(treasureOpen){EndTreasure();Close();}
            adTicket++;
            treasure=state;
            if(treasure.seed<=0)
            {
                treasure=new TreasureRecord{seed=UnityEngine.Random.Range(1,int.MaxValue),shuffledCount=pockets.Length};
                // Don't pop a queue of retroactive rewards in already excavated streets.
                for(int i=0;i<buried.Length;i++)
                    if(Exposed(i))treasure.claimed|=1<<i;
            }
            if(treasure.pending<1 || treasure.pending>buried.Length ||
               (treasure.claimed & (1<<(treasure.pending-1)))!=0)treasure.pending=0;
            var rng=new System.Random(treasure.seed);
            // Replay each save's original shuffle so claimed and pending IDs keep their type.
            int count=treasure.shuffledCount switch {31=>31,29=>29,27=>27,_=>24};
            int chests=count==31?3:1;
            int bags=count>=29?8:6;
            for(int i=0;i<count;i++)
            {
                int j=rng.Next(i+1);
                kind[i]=kind[j];
                kind[j]=i<chests?2:i<chests+bags?1:0;
            }
            // Append trios at IDs 24–26, bags at 27–28 and chests at 29–30 for older saves.
            for(int i=count;i<kind.Length;i++)kind[i]=i<27?0:i<29?1:2;
            for(int i=0;i<payout.Length;i++)
                payout[i]=kind[i] switch {2=>rng.Next(4500,5001),1=>rng.Next(1800,2101),_=>rng.Next(200,301)};
        }
        bool Exposed(int i)=>save.burial.SurfaceHeight(buried[i])<=buried[i].y;
        bool TryTreasure(Vector3 player)
        {
            if(!issued || !CampaignOpen)return false;
            if(treasure.pending==0)
            {
                float reach=Mathf.Max(25,save.vacuum.Range+save.vacuum.Radius);
                for(int i=0;i<buried.Length;i++)
                {
                    if((treasure.claimed & (1<<i))!=0)continue;
                    var delta=player-buried[i];
                    if(delta.x*delta.x+delta.z*delta.z>reach*reach || !Exposed(i))continue;
                    treasure.pending=i+1;
                    save.SaveInBackground();
                    break;
                }
            }
            if(treasure.pending==0)return false;
            fieldReview=treasureOpen=true;
            Open("Treasure");
            Sound(discovery);
            return true;
        }

        void DrawTreasure()
        {
            foreach(var key in closeKeys)key.transform.parent.gameObject.SetActive(false);

            treasurePanel.gameObject.SetActive(true);
            int index=treasure.pending-1;
            int tier=kind[index];
            prizeCount.text=$"+{payout[index]:N0} COINS";
            adHint.text=$"Watch a video for {2*payout[index]:N0} coins";
            doubleKey.interactable=takeKey.interactable=true;
            specimenTitle.text="RECOVERED  /  "+prizes[tier];
            shown=-10-tier;gunPreview=flyFromShelf=false;
            if(!sparkles)sparkles=Stretch(gesture.transform,"Find sparkles").gameObject.AddComponent<RecoverySparkles>();
            sparkles.enabled=true;
            var model=models[tier];
            specimen.sharedMesh=model.GetComponent<MeshFilter>().sharedMesh;
            specimenRenderer.sharedMaterial=model.GetComponent<MeshRenderer>().sharedMaterial;
            var lid=model.transform.Find("Lid");
            if(lid)
            {
                if(!chestLid)
                {
                    chestLid=Instantiate(lid,specimen.transform,false);
                    chestLid.gameObject.layer=specimen.gameObject.layer;
                }
                lidTime=save.campaign && save.campaign.reducedMotion?1f:0f;
                chestLid.localRotation=Quaternion.Euler(-103f*lidTime,0,0);
                chestLid.gameObject.SetActive(true);
            }
            unfold=0;
            gesture.ResetPose();
            gesture.gameObject.SetActive(true);
            specimen.gameObject.SetActive(true);
        }
        void WatchTreasure()
        {
            if(!treasureOpen || watchingTreasure)return;
            var ads=AdsMediationManager.instance;
            if(!ads){adHint.text="Video unavailable. Collect your coins.";return;}
            int ticket=++adTicket;
            watchingTreasure=true;
            Invoke(nameof(VideoTimeout),90);
            doubleKey.interactable=takeKey.interactable=false;
            adHint.text="Waiting for video...";
            try{ads.ShowRewardedVideo(_=>FinishVideo(ticket,true),_=>FinishVideo(ticket,false));}
            catch(System.Exception ex){Debug.LogWarning(ex.Message);FinishVideo(ticket,false);}
        }
        void VideoTimeout()=>FinishVideo(adTicket,false);
        void FinishVideo(int ticket,bool earned)
        {
            if(!this || ticket!=adTicket || !watchingTreasure || !treasureOpen)return;
            CancelInvoke(nameof(VideoTimeout));
            watchingTreasure=false;
            if(earned){CollectTreasure(true);return;}
            doubleKey.interactable=takeKey.interactable=true;
            adHint.text="No bonus. Retry or collect your coins.";
        }
        void EndTreasure()
        {
            CancelInvoke(nameof(VideoTimeout));
            if(chestLid)chestLid.gameObject.SetActive(false);
            treasureOpen=watchingTreasure=false;
            treasurePanel.gameObject.SetActive(false);
        }
        void FrameChest(ref Bounds bounds)
        {
            // Wait for the initial reveal, then rotate about the imported rear hinge.
            if(lidTime<1f)
            {
                lidTime=Mathf.Min(1f,lidTime+Time.deltaTime);
                float opening=Mathf.SmoothStep(0,1,(lidTime-.38f)/.62f);
                chestLid.localRotation=Quaternion.Euler(-103f*opening,0,0);
            }
            // A fixed frame avoids the camera zooming as the lid swings up.
            bounds.Encapsulate(new Vector3(0,5.7f,-3.5f));
        }
        void CollectTreasure(bool doubled)
        {
            if(!treasureOpen || watchingTreasure || treasure.pending==0)return;
            int index=treasure.pending-1;
            var source=prizeCount.transform.position;
            treasure.claimed|=1<<index;
            treasure.pending=0;
            int value=payout[index]*(doubled?2:1);
            EndTreasure();
            Close();
            save.upgrades.ChangeCoins(value);
            save.SaveInBackground();
            if(mainHud)mainHud.Refresh();
            Notify($"+{value:N0} coins");
            if(coinTarget && !(save.campaign && save.campaign.reducedMotion))StartCoroutine(FlyCoins(source));
        }
        IEnumerator FlyCoins(Vector3 source)
        {
            coinFlight=true;
            var parent=(RectTransform)panel.parent;
            for(int i=0;i<flying.Length;i++)
            {
                if(!flying[i])
                {
                    var icon=Icon(parent,Glyph.Coin,Center,0,0,32,Color.white);
                    if(coinTarget.TryGetComponent<Image>(out var hudIcon) && hudIcon.sprite)
                        icon.sprite=hudIcon.sprite;
                    flying[i]=icon.rectTransform;
                }
                flying[i].SetAsLastSibling();
                flying[i].gameObject.SetActive(true);
            }
            for(float t=0;t<.84f;t+=Time.unscaledDeltaTime)
            {
                var target=coinTarget.position;
                for(int i=0;i<flying.Length;i++)
                {
                    float u=Mathf.Clamp01((t-i*.045f)/.56f);
                    float arc=4*u*(1-u);
                    flying[i].position=Vector3.Lerp(source,target,u*u)+new Vector3((i-3)*13,67+i*7,0)*(parent.lossyScale.y*arc);
                    flying[i].localScale=Vector3.one*(u>=1?0:1-.42f*u);
                }
                yield return null;
            }
            foreach(var icon in flying)icon.gameObject.SetActive(false);
            coinFlight=false;
        }
    }
}
