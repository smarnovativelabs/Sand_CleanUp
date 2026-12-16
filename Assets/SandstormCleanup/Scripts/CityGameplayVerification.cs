#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
namespace SandstormCleanup.Editor
{
    public sealed class CityGameplayVerification : MonoBehaviour
    {
        const string Report="Temp/City Gameplay Verification.txt";
        void Check(bool condition,string message)
        {
            File.AppendAllText(Report,(condition?"PASS: ":"FAIL: ")+message+"\n");
            if(!condition)throw new System.Exception(message);
        }
        IEnumerator Start()
        {
            File.WriteAllText(Report,"City cleaning Play-mode verification\n");
            var v=FindFirstObjectByType<VacuumGun>();var save=FindFirstObjectByType<SaveSystem>();
            v.autoVacuum=false;save.persistence=false;
            yield return new WaitForSeconds(.5f);
            Check(v.original.Selected&&v.original.Ready,"Existing vacuum is equipped and ready.");
            Check(save.surfaces.Length>=241,"Whole city has independently cleanable mesh surfaces.");
            Check(FindFirstObjectByType<DustyWind>().GetComponent<ParticleSystem>().particleCount>0,"Dusty wind emits particles.");
            save.player.Teleport(new Vector3(-94.64f,1.5f,-50));
            var look=v.original.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();look.rotationY=-32;
            yield return new WaitForSeconds(.3f);
            Vector3 start=v.original.player.transform.position;v.original.player.input.TouchMove=Vector2.up;
            yield return new WaitForSeconds(.5f);v.original.player.input.TouchMove=Vector2.zero;
            Check(Vector3.Distance(start,v.original.player.transform.position)>1,"Existing RFPS walker responds to movement input.");
            yield return new WaitForSeconds(.2f);
            var camera=v.original.player.view.transform;
            Check(Physics.Raycast(camera.position,camera.forward,out var hit,v.Range,v.QueryMask,QueryTriggerInteraction.Ignore),"Aim ray hits a reachable city surface.");
            var surface=hit.collider.GetComponent<SandSurface>();Check(surface!=null,"Ray-hit surface is cleanable.");
            string before=surface.Capture();double beforeMass=surface.RemainingMass;
            v.Stored=0;float collected=0;
            for(int i=0;i<20;i++)collected+=v.CleanAt(hit,2);
            Check(collected>0&&surface.RemainingMass<beforeMass,"Suction removes sand and increases tank mass.");
            Check(System.Math.Abs((beforeMass-surface.RemainingMass)-collected)<.01,"Removed surface mass equals collected tank mass.");
            string cleaned=surface.Capture();surface.Restore(before);surface.Restore(cleaned);
            Check(surface.Capture()==cleaned,"Surface mask round-trip preserves cleared pixels.");
            v.Stored=v.Capacity;double fullMass=surface.RemainingMass;
            Check(v.CleanAt(hit,10)==0&&surface.RemainingMass==fullMass,"Full tank blocks removal.");
            Check(v.Unload(10)==0,"Dumping away from a bin cannot award coins.");
            v.Stored=20;float coins=v.upgrades.Coins;
            var destination=v.truck ? v.truck.machine : v.bins[0];
            save.player.Teleport(destination.transform.position+Vector3.right*3+Vector3.up);
            Check(Mathf.Abs(v.Unload(100)-20)<.001f,"Bin unload removes exactly the stored mass.");
            Check(Mathf.Abs(v.upgrades.Coins-coins-40)<.001f&&v.Unload(100)==0,"Dump pays once; empty tank pays nothing.");
            v.upgrades.Coins=0;int level=v.upgrades.levels[2];
            Check(!v.upgrades.Purchase(2)&&v.upgrades.levels[2]==level,"Unaffordable upgrades are rejected.");
            v.upgrades.Coins=1000;float capacity=v.Capacity;int price=v.upgrades.Cost(2);
            Check(v.upgrades.Purchase(2)&&v.Capacity>capacity&&v.upgrades.Coins==1000-price,"Paid tank upgrade changes capacity and deducts its price.");
            save.saveSlot="SandstormCity-verification";save.persistence=true;v.Stored=12;save.Save();
            Check(File.Exists(save.FilePath),"JSON save is written.");
            v.Stored=0;v.upgrades.Coins=0;surface.Restore(before);save.Load();
            Check(Mathf.Abs(v.Stored-12)<.01f&&v.upgrades.Coins>0&&surface.Capture()==cleaned,"Save/load restores capacity contents, economy and sand masks.");
            save.persistence=false;
            // Touch UI dispatch: drag the existing joystick and check its input output.
            var areas=FindObjectsByType<CanEmAll.FactoryTouchArea>(FindObjectsSortMode.None);
            foreach(var area in areas)if(area.isJoystick){
                var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){pointerId=42,position=RectTransformUtility.WorldToScreenPoint(null,area.transform.position)+Vector2.up*60};
                area.OnPointerDown(e);Check(v.original.player.input.TouchMove.y>0,"Touch joystick feeds the reused input adapter.");area.OnPointerUp(e);Check(v.original.player.input.TouchMove==Vector2.zero,"Touch release clears movement.");
            }
            save.player.Teleport(new Vector3(-94.64f,1.5f,-50));look.rotationY=-32;
            v.Stored=0;v.upgrades.Coins=0;v.autoVacuum=true;
            yield return new WaitForSeconds(3);
            ScreenCapture.CaptureScreenshot("Temp/City Gameplay Verified.png");
            Check(true,"Completed.");
        }
    }
}

#endif
