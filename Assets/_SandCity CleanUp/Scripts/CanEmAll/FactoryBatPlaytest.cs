#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
namespace CanEmAll.Editor
{
    public sealed class FactoryBatPlaytest:MonoBehaviour
    {
        readonly List<string> passed=new List<string>();
        void Check(bool value,string name){if(!value)throw new Exception(name);passed.Add(name);Debug.Log("Bat PASS: "+name);}
        public void Begin()=>StartCoroutine(Guard());
        IEnumerator Guard(){var run=Run();while(true){bool next;try{next=run.MoveNext();}catch(Exception e){System.IO.File.WriteAllText("Temp/BatPlaytest.txt",string.Join("\n",passed)+"\nFAIL "+e);Debug.LogException(e);yield break;}if(!next)break;yield return run.Current;}System.IO.File.WriteAllText("Temp/BatPlaytest.txt","PASS\n"+string.Join("\n",passed));}
        IEnumerator Run()
        {
            var session=FindFirstObjectByType<FactorySession>();session.PersistProgress=false;session.unlockAllWeapons=true;var p=session.player;var bat=p.bat;
            Check(p.GetComponent<RFPSFull.FPSRigidBodyWalker>() && p.GetComponent<RFPSFull.FPSRigidBodyWalker>().enabled,"Original full RFPS walker is authoritative");
            Check(FindObjectsByType<RFPS.FPSRigidBodyWalker>(FindObjectsSortMode.None).Length==0,"Extracted walker is inactive");
            Check(FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(x=>x.enabled)==1,"One active audio listener");
            Check(p.holdPoint.parent==p.view.transform,"Original pick/place follows RFPS camera");
            p.transform.position=new Vector3(-10,1.3f,18);p.GetComponent<Rigidbody>().position=p.transform.position;
            yield return new WaitForSeconds(.3f);var movementOrigin=p.transform.position;
            p.input.TouchMove=new Vector2(0,.7f);yield return new WaitForSeconds(.5f);
            Check(Vector3.Distance(movementOrigin,p.transform.position)>.25f,"Mobile joystick drives original RFPS movement");
            p.input.TouchMove=Vector2.zero;yield return new WaitForSeconds(.3f);
            var fullLook=p.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();float yaw=fullLook.rotationX;p.input.AddLook(new Vector2(40,0));yield return null;yield return null;
            Check(Mathf.Abs(fullLook.rotationX-yaw)>.1f,"Mobile look input drives RFPS camera");
            Check(Vector3.Distance(bat.visual.lossyScale,new Vector3(.6f,.72f,.6f))<.005f,"Supplied bat retains its previous world scale");
            bat.Select(true);Check(!p.Punch(),"Equip animation blocks premature attacks");yield return new WaitForSeconds(.4f);
            Check(bat.Selected && bat.Ready && bat.Visible && p.hands.HandsVisible,"Bat equips with visible right hand");
            yield return new WaitForEndOfFrame();
            Check(bat.GripError<.001f,"Equipped handle stays locked to palm within 1 mm");
            session.SpawnWave();yield return new WaitForSeconds(.2f);
            var creature=FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).First(c=>c.Health>0);var agent=creature.GetComponent<NavMeshAgent>();
            NavMesh.SamplePosition(new Vector3(-10,0,20),out var spot,2,NavMesh.AllAreas);agent.Warp(spot.position);creature.GetComponent<Rigidbody>().position=spot.position;agent.ResetPath();agent.isStopped=true;
            var body=p.GetComponent<Rigidbody>();body.position=spot.position+new Vector3(0,.95f,-1.3f);p.transform.position=body.position;
            Behaviour look=p.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();if(!look)look=p.GetComponentInChildren<RFPS.SmoothMouseLook>();look.enabled=false;
            yield return new WaitForSeconds(.3f); // Full RFPS camera follows its sibling player object.
            look.transform.rotation=Quaternion.LookRotation(spot.position+Vector3.up*.65f-p.view.transform.position);
            yield return new WaitForSeconds(.1f);
            int hp=creature.Health;float stamina=p.Stamina;var beforeHit=creature.transform.position;int sounds=bat.ImpactCount;
            float swingAt=Time.time;
            Check(p.Punch() && bat.SwingCount==1,"Attack input starts bat swing");
            Check(creature.Health==hp && p.Stamina<stamina,"Bat charges stamina before contact without instant damage");
            Check(!p.Punch(),"Bat recovery prevents duplicate same-frame attack");bat.Select(false);Check(bat.Selected,"Weapon switch cannot cancel pending contact");
            // Check in the contact frame itself: a fixed wait overshoots the 0.32 s stagger when the Editor hitches (dt hits the 0.333 cap).
            for(float waited=0;waited<1.5f&&creature.Health==hp;waited+=Time.deltaTime)yield return null;
            Check(creature.Health==Mathf.Max(0,hp-p.damage-1),"Bat contact applies configured bonus damage once");hp=creature.Health;
            Check(bat.ImpactCount==sounds+1,"Successful bat contact plays one impact sound");
            Check(creature.Staggered,"Surviving creature staggers at contact (t+"+(Time.time-swingAt).ToString("F3")+"s, dt "+Time.deltaTime.ToString("F3")+")");
            yield return null;yield return null; // let the knock-back move it
            Check(Vector3.Dot(creature.transform.position-beforeHit,Vector3.forward)>.1f,"Bat pushes surviving creature away from attacker");
            Check(!creature.GetComponent<FactoryItem>().available,"Staggered live creature remains unavailable for pickup");
            yield return new WaitForEndOfFrame();
            Check(bat.GripError<.001f,"Handle stays attached during swing follow-through");
            yield return new WaitForSeconds(p.punchCooldown*1.45f);
            Check(creature.Health==hp && bat.Ready,"Recovery does not repeat damage and returns to ready pose");
            Check(!creature.Staggered && !agent.isStopped,"Creature navigation resumes after stagger");
            Check(bat.ImpactCount==sounds+1,"Recovery does not replay impact sound");
            var knockoutOrigin=creature.transform.position;
            creature.Hit(100,Vector3.forward,true);
            Check(!agent.enabled && !creature.Staggered && creature.GetComponent<FactoryItem>().available,"Bat knockout hands creature over to pickup physics");
            yield return new WaitForFixedUpdate();
            Check(creature.GetComponent<Rigidbody>().linearVelocity.z>1,"Knockout launches creature away from attacker");
            yield return new WaitForSeconds(.16f);
            Check(creature.transform.position.z>knockoutOrigin.z+.25f && creature.transform.position.y>knockoutOrigin.y+.1f,"Knockout travels backward and upward through the scene");
            var items=new[]{creature.GetComponent<FactoryItem>(),session.SpawnCan(),FindFirstObjectByType<FactoryCrate>().GetComponent<FactoryItem>()};
            foreach(var item in items)
            {
                Check(p.Pick(item),item.kind+" pickup succeeds with bat selected");
                Check(!bat.Visible && !p.hands.HandsVisible,item.kind+" immediately hides bat and hands");
                Check(!p.Punch(),item.kind+" carry blocks weapon attack");
                p.RotateHeld(45);yield return new WaitForSeconds(.6f);
                Check(!bat.Visible && !p.hands.HandsVisible,item.kind+" rotation keeps weapon hidden");
                p.Drop();yield return new WaitForSeconds(.4f);
                Check(bat.Selected && bat.Ready && bat.Visible,item.kind+" release restores selected bat");
            }
            bat.Select(false);yield return new WaitForSeconds(.08f);Check(bat.Visible,"Unequip lowers weapon before disabling renderer");
            yield return new WaitForSeconds(.35f);Check(!bat.Visible && !p.hands.HandsVisible,"Unequip ends with weapon and hands hidden");
            Check(p.Punch(),"Fist attack remains available after unequip");yield return new WaitForSeconds(p.punchCooldown+.1f);
            bat.Select(true);yield return new WaitForSeconds(.35f);p.input.Blocked=true;yield return null;yield return new WaitForEndOfFrame();Check(!bat.Visible && !p.hands.HandsVisible,"Blocked gameplay suppresses equipped viewmodel");p.input.Blocked=false;yield return new WaitForSeconds(.35f);Check(bat.Ready,"Equipment recovers after gameplay resumes");
            // An empty swing must not produce a body impact, and pooled creatures must recover cleanly.
            look.enabled=false;look.transform.rotation=Quaternion.LookRotation(Vector3.up);
            yield return new WaitForSeconds(1);
            sounds=bat.ImpactCount;Check(p.Punch(),"Empty bat swing starts normally");
            yield return new WaitForSeconds(p.punchCooldown*1.45f+.1f);
            Check(bat.ImpactCount==sounds,"Missed bat swing produces no creature impact sound");
            creature.transform.position=spot.position;creature.Spawn(session);
            Check(creature.Health==creature.maxHealth && !creature.Staggered && agent.enabled && !agent.isStopped,"Reused creature resets stagger and navigation state");
            bat.Select(false);look.enabled=true;
        }
    }
}
#endif
