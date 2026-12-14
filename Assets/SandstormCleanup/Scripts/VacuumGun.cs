using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using CanEmAll;
namespace SandstormCleanup
{
    [DefaultExecutionOrder(-100)]
    public sealed class VacuumGun : MonoBehaviour
    {
        public FactoryVacuumGun original;
        public UpgradeManager upgrades;
        public DumpsterZone[] bins;
        public Material particleMaterial;
        public float Stored;
        public bool autoVacuum=false;
        public bool touchHeld;
        public enum Mode { Ready, Suction, Full, Dumping }
        public Mode State {get;private set;}
        public SandSurface Target {get;private set;}
        public DeepSandBurial BurialTarget {get;private set;}
        public float Capacity=>upgrades.tool.capacity*upgrades.Stat(2);
        public float Range=>upgrades.tool.range*upgrades.Stat(0);
        public float Radius=>upgrades.tool.radius*Mathf.Sqrt(upgrades.Stat(0));
        public float RemovedLastStroke {get;private set;}
        SandVacuumEffects effects;
        AudioSource dumpAudio;
        float nextStroke,nextHaptic;
        public int QueryMask=>Physics.DefaultRaycastLayers & ~(1<<original.player.gameObject.layer) & ~(1<<8);
        IEnumerator Start()
        {
            var go=new GameObject("Natural sand vacuum effects");go.transform.SetParent(transform,false);
            effects=go.AddComponent<SandVacuumEffects>();effects.Initialize(original.muzzle);
            dumpAudio=go.AddComponent<AudioSource>();dumpAudio.clip=original.ejectSound;dumpAudio.loop=true;dumpAudio.playOnAwake=false;dumpAudio.volume=.3f;
            yield return null;original.Select(true);
        }
        void Update()
        {
            if(!effects)return;
            original.SandSuction=false;
            if(original.player.input.Blocked){State=Mode.Ready;dumpAudio.Stop();return;}
            DumpsterZone near=NearestBin();
            if(near&&near.Contains(original.player.transform.position)&&Stored>0)
            {
                State=Mode.Dumping;
                float amount=Unload(Time.deltaTime*upgrades.tool.dumpPerSecond);
                Vector3 outlet=near.SandLandingPoint;
                if(amount>0){effects.Dump(outlet,Time.deltaTime);if(!dumpAudio.isPlaying)dumpAudio.Play();Haptic();}
            }
            else
            {
                if(dumpAudio.isPlaying)dumpAudio.Stop();
                bool requested=autoVacuum||touchHeld||(Mouse.current!=null&&Mouse.current.leftButton.isPressed&&original.player.input.DesktopWorldPointer);
                State=Stored>=Capacity-.001f?Mode.Full:Mode.Ready;
                var view=original.player.view.transform;
                Target=null;
                BurialTarget=null;
                if(Physics.Raycast(view.position,view.forward,out var hit,Range,QueryMask,QueryTriggerInteraction.Ignore))
                {
                    Target=hit.collider.GetComponent<SandSurface>();
                    BurialTarget=hit.collider.GetComponent<DeepSandBurial>();
                    if(requested&&(Target||BurialTarget)&&State!=Mode.Full&&Time.time>=nextStroke)
                    {
                        nextStroke=Time.time+.05f;
                        float mass=CleanAt(hit,upgrades.tool.kilogramsPerSecond*upgrades.Stat(1)*.05f);
                        if(mass>0){effects.Collect(hit.point,hit.normal,Radius);Haptic();}
                    }
                }
                if(requested&&(Target||BurialTarget)&&Stored<Capacity-.001f&&Time.time<nextStroke&&RemovedLastStroke>0)
                {State=Mode.Suction;original.SandSuction=true;}
            }
        }
        public float CleanAt(RaycastHit hit,float budget)
        {
            // Only collider hits in range enter here; geometry blocks suction behind walls.
            var surface=hit.collider?hit.collider.GetComponent<SandSurface>():null;
            var burial=hit.collider?hit.collider.GetComponent<DeepSandBurial>():null;
            if((!surface&&!burial)||Vector3.Distance(original.player.view.transform.position,hit.point)>Range+.1f){RemovedLastStroke=0;return 0;}
            float available=Mathf.Min(budget,Mathf.Max(0,Capacity-Stored));
            float amount=burial?burial.Remove(hit.point,Radius,available):surface.Remove(hit.point,Radius,available);
            Stored+=amount;RemovedLastStroke=amount;return amount;
        }
        public float Unload(float budget)
        {
            var bin=NearestBin();if(!bin||!bin.Contains(original.player.transform.position))return 0;
            if(!float.IsFinite(budget)||budget<=0)return 0;
            float amount=Mathf.Min(Stored,Mathf.Max(0,budget));Stored-=amount;upgrades.Coins+=amount*upgrades.tool.coinsPerKg;
            bin.Deposit(amount);return amount;
        }
        public DumpsterZone NearestBin()
        {
            DumpsterZone best=null;float distance=float.MaxValue;
            foreach(var bin in bins){if(!bin)continue;float d=(bin.transform.position-original.player.transform.position).sqrMagnitude;if(d<distance){best=bin;distance=d;}}
            return best;
        }
        void Haptic()
        {
            if(!Application.isMobilePlatform||Time.time<nextHaptic)return;nextHaptic=Time.time+2;
            CandyCoded.HapticFeedback.HapticFeedback.LightFeedback();
        }
        void OnDisable(){if(original)original.SandSuction=false;if(dumpAudio)dumpAudio.Stop();if(effects)effects.Clear();}
    }
}
