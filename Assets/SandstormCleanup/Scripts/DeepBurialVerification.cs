#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
namespace SandstormCleanup
{
    public sealed class DeepBurialVerification : MonoBehaviour
    {
        const string Report="Temp/Deep Burial Verification.txt";
        void Check(bool pass,string message){File.AppendAllText(Report,(pass?"PASS: ":"FAIL: ")+message+"\n");if(!pass)throw new System.Exception(message);}
        IEnumerator Start()
        {
            File.WriteAllText(Report,"Deep city burial Play-mode checks\n");
            var save=FindFirstObjectByType<SaveSystem>();var burial=save.burial;var v=save.vacuum;
            save.persistence=false;v.autoVacuum=false;
            yield return new WaitForSeconds(.5f);
            Check(burial.SurfaceHeight(save.player.player.transform.position)>30,"Streets remain buried beneath over 30 metres of sand.");
            Check(Mathf.Abs(save.player.player.transform.position.y-burial.SurfaceHeight(save.player.player.transform.position))<2,"Existing controller stands on the dune collider.");
            var baseline=burial.Capture();double initialMass=burial.RemainingMass;
            var view=v.original.player.view.transform;
            view.parent.GetComponent<RFPSFull.SmoothMouseLook>().rotationY=-28;
            yield return new WaitForSeconds(.2f);
            Check(Physics.Raycast(view.position,view.forward,out var hit,v.Range,v.QueryMask,QueryTriggerInteraction.Ignore)&&hit.collider.GetComponent<DeepSandBurial>(),"Vacuum aim ray hits deep sand.");
            Vector3 point=hit.point;float before=burial.SurfaceHeight(point);
            v.Stored=0;float collected=0;
            for(int i=0;i<40;i++)collected+=v.CleanAt(hit,2);
            burial.Flush();
            Check(collected>0&&burial.SurfaceHeight(point)<before-.1f,"Vacuum lowers the actual dune height.");
            Check(v.Stored<=v.Capacity+.001f&&System.Math.Abs(initialMass-burial.RemainingMass-collected)<.02,"Excavated volume matches tank mass and respects capacity.");
            Physics.SyncTransforms();
            Check(Physics.Raycast(point+Vector3.up*5,Vector3.down,out var lower,20,v.QueryMask,QueryTriggerInteraction.Ignore)&&lower.point.y<before-.1f,"Terrain collision follows the excavated surface.");
            v.Stored=v.Capacity;double full=burial.RemainingMass;
            Check(v.CleanAt(hit,20)==0&&burial.RemainingMass==full,"Full tank stops deep excavation.");
            float savedHeight=burial.SurfaceHeight(point);
            save.saveSlot="SandstormCity-DeepBurial-verification";save.persistence=true;v.Stored=17;save.Save();
            Check(File.Exists(save.FilePath),"Deep-burial save was written to a separate verification slot.");
            burial.Restore(baseline);
            Check(Mathf.Abs(burial.SurfaceHeight(point)-before)<.02,"Restoring untouched snapshot restores the dune.");
            save.Load();
            Check(Mathf.Abs(burial.SurfaceHeight(point)-savedHeight)<.02&&Mathf.Abs(v.Stored-17)<.01,"Save/load restores deformed terrain, collider and tank.");
            save.persistence=false;
            burial.Remove(point,12,1000000);burial.Flush();Physics.SyncTransforms();
            Check(Physics.Raycast(point+Vector3.up*5,Vector3.down,out var exposed,150,v.QueryMask,QueryTriggerInteraction.Ignore)&&exposed.collider.GetComponent<SandSurface>(),"Deep excavation reveals the original buried street collider.");
            burial.Restore(baseline);save.player.ReturnToCamp();
            yield return new WaitForSeconds(.3f);
            Check(v.NearestBin().Contains(v.original.player.transform.position),"Return-to-camp reaches an unloading bin on top of sand.");
            v.Stored=20;float coins=v.upgrades.Coins;float unloaded=v.Unload(100);
            Check(Mathf.Abs(unloaded-20)<.001f&&Mathf.Abs(v.upgrades.Coins-coins-40)<.01f,"Raised camp unloads sand and pays the expected coins.");
            save.player.Teleport(save.player.spawn);v.Stored=0;v.autoVacuum=true;
            yield return new WaitForSeconds(.8f);
            Check(v.Stored>0,"Automatic suction works on deep sand in normal Update.");
            v.autoVacuum=false;burial.Restore(baseline);v.Stored=0;v.upgrades.Coins=0;
            save.player.Teleport(save.player.spawn);
            yield return new WaitForSeconds(.3f);
            ScreenCapture.CaptureScreenshot("Temp/Buried City Gameplay.png");
            Check(true,"Completed.");
        }
    }
}
#endif
