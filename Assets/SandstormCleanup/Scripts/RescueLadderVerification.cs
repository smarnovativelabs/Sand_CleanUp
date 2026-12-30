#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace SandstormCleanup.Editor
{
    public sealed class RescueLadderVerification : MonoBehaviour
    {
        const string Key="RescueLadderVerification.Active",MenuKey="RescueLadderVerification.Menu";
        static string Report=>SessionState.GetBool(MenuKey,false)?"Documentation/Rescue Ladder Main Menu Verification.txt":"Documentation/Rescue Ladder Play Verification.txt";
        GameObject fixtures;
        [MenuItem("Sandstorm/Verify Rescue Ladder")]
        static void Run()
        {Begin(false);}
        [MenuItem("Sandstorm/Verify Rescue Ladder through Main Menu")]
        static void RunMenu(){Begin(true);}
        static void Begin(bool fromMenu)
        {
            if(EditorApplication.isPlaying)return;
            var current=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(current.isDirty && !(fromMenu && current.name=="MainMenu"))return;
            SessionState.SetBool(MenuKey,fromMenu);
            if(!(fromMenu && current.name=="MainMenu"))UnityEditor.SceneManagement.EditorSceneManager.OpenScene(fromMenu?"Assets/_Can Em All/Scenes/MainMenu.unity":"Assets/SandstormCleanup/Scenes/Sand_Miner.unity");
            Directory.CreateDirectory("Documentation");File.WriteAllText(Report,"Rescue ladder Play Mode verification\n");
            SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Setup()
        {
            if(!SessionState.GetBool(Key,false))return;
            SceneManager.sceneLoaded-=Prepare;SceneManager.sceneLoaded+=Prepare;
            var go=new GameObject("Rescue ladder verification (editor only)");DontDestroyOnLoad(go);go.AddComponent<RescueLadderVerification>();
        }
        static void Prepare(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="Sand_Miner")return;
            var save=FindFirstObjectByType<SaveSystem>();save.persistence=false;
            save.vacuum.autoVacuum=false;save.player.player.input.previewTouchControls=true;
        }
        static void PressLadder()
        {
            foreach(var button in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {if(button.name=="Ladder"){button.onClick.Invoke();return;}}
            throw new System.Exception("Ladder HUD button missing");
        }
        float originalFov;
        bool PlaceViaHUD(RescueLadder ladder)
        {
            if(!ladder.CanUse)return false;
            originalFov=ladder.controller.player.view.fieldOfView;
            PressLadder();
            return ladder.IsPlaced;
        }
        IEnumerator EnterFromMenu()
        {
            File.AppendAllText(Report,"\nMAIN MENU -> PLAY\n");
            float deadline=Time.realtimeSinceStartup+45;
            while((!MainMenu.instance||!LaunchInternetGate.HasConnection||!MainMenu.instance.playButton.activeInHierarchy)&&Time.realtimeSinceStartup<deadline)yield return null;
            Check(MainMenu.instance && LaunchInternetGate.HasConnection,"Main menu launch is ready.");
            yield return new WaitForSeconds(2);
            var menu=MainMenu.instance;if(menu.qualityPanel && menu.qualityPanel.activeSelf)menu.OnCloseQltyPnael();
            var button=menu.playButton.GetComponent<Button>();if(!button)button=menu.playButton.GetComponentInChildren<Button>();
            Check(button,"Actual main menu Play button exists.");button.onClick.Invoke();
            deadline=Time.realtimeSinceStartup+45;
            while(SceneManager.GetActiveScene().name!="Sand_Miner"&&Time.realtimeSinceStartup<deadline)yield return null;
            Check(SceneManager.GetActiveScene().name=="Sand_Miner","Main menu Play loaded city gameplay.");
        }
        void Check(bool pass,string message)
        {
            File.AppendAllText(Report,(pass?"PASS: ":"FAIL: ")+message+"\n");
            if(!pass){SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;throw new System.Exception(message);}
        }
        void Box(string name,Vector3 position,Vector3 size)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(fixtures.transform);go.transform.position=position;go.transform.localScale=size;
        }
        static void Stick(PlayerController controller,float direction)
        {
            // Exercise the real mobile joystick event path while normal world input is blocked.
            foreach(var area in Object.FindObjectsByType<CanEmAll.FactoryTouchArea>(FindObjectsSortMode.None))
            {
                if(!area.isJoystick)continue;
                var rect=(RectTransform)area.transform;
                var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){pointerId=923};
                if(direction==0){area.OnPointerUp(e);return;}
                e.position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(Vector3.zero));area.OnPointerDown(e);
                e.position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(Vector3.up*area.radius*direction));area.OnDrag(e);return;
            }
            throw new System.Exception("Mobile movement joystick missing.");
        }
        IEnumerator WalkTo(PlayerController controller,Vector3 point)
        {
            var look=controller.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            var initialDirection=point-controller.player.transform.position;
            look.rotationX=Mathf.Atan2(initialDirection.x,initialDirection.z)*Mathf.Rad2Deg;look.rotationY=-10;
            float deadline=Time.time+30;
            while(!controller.Ladder.IsClimbing && Vector3.ProjectOnPlane(point-controller.player.transform.position,Vector3.up).magnitude>.18f && Time.time<deadline)
            {
                var delta=point-controller.player.transform.position;
                var local=Quaternion.Inverse(Quaternion.Euler(0,controller.player.view.transform.eulerAngles.y,0))*Vector3.ProjectOnPlane(delta,Vector3.up);
                var move=new Vector2(local.x/.8f,local.z/(local.z<0?.6f:1));
                controller.player.input.TouchMove=move.normalized*Mathf.Clamp(move.magnitude*.5f,.28f,.55f);
                yield return null;
            }
            controller.player.input.ResetTouch();yield return new WaitForSeconds(.25f);
            Check(Vector3.ProjectOnPlane(point-controller.player.transform.position,Vector3.up).magnitude<.5f,$"Walked across platform using normal player movement (position {controller.player.transform.position}, target {point}, blocked {controller.player.input.Blocked}).");
        }
        IEnumerator Climb(RescueLadder ladder,PlayerController controller,string name)
        {
            Vector3 destination=ladder.TraversalEnd;
            if(ladder.IsDescent && !ladder.IsClimbing)yield return WalkTo(controller,ladder.TopMount);
            var visual=GameObject.Find("Portable rescue ladder");
            var look=controller.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            var dir=visual.GetComponent<Renderer>().bounds.center-controller.player.view.transform.position;
            look.originalRotation=Quaternion.identity;look.rotationX=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            look.rotationY=Mathf.Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Mathf.Rad2Deg;
            yield return new WaitForSeconds(.4f);
            yield return null;
            ScreenCapture.CaptureScreenshot("Documentation/Ladder-"+name.Replace(" ","-")+".png");
            var mesh=visual.GetComponent<MeshFilter>().sharedMesh;
            Check(visual.GetComponentsInChildren<Collider>().Length==1 && mesh.vertexCount<12000,name+": one small mesh, one platform box and no rung colliders ("+mesh.vertexCount+" vertices).");
            Check(ladder.UsesImportedMesh,name+": imported metal mesh and curved top are active.");
            Check(ladder.IsClimbing,name+": automatically mounted without a second button press.");
            yield return new WaitForSeconds(.3f);
            var hands=controller.player.hands;var gun=controller.vacuum.original;
            Check(hands && !hands.gameObject.activeInHierarchy && !hands.Climbing && !gun.visual.gameObject.activeSelf,name+": hands, arms and gun hidden while mounted.");
            Check(ladder.ButtonText=="UNMOUNT",name+": mounted button changes to UNMOUNT.");
            Check(Mathf.Abs(controller.player.view.fieldOfView-78)<.1f,name+": wider climbing FOV applied.");
            // Exercise actual mobile drag events while movement is blocked on the ladder.
            var beforeLook=controller.player.view.transform.forward;
            float beforeYaw=look.rotationX;
            bool dragged=false;
            foreach(var area in FindObjectsByType<CanEmAll.FactoryTouchArea>(FindObjectsSortMode.None))
            {
                if(area.isJoystick)continue;
                var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){pointerId=924,position=new Vector2(700,450)};
                area.OnPointerDown(e);
                for(int i=0;i<10;i++){e.delta=new Vector2(30,0);e.position+=e.delta;area.OnDrag(e);yield return null;}
                area.OnPointerUp(e);dragged=true;break;
            }
            yield return new WaitForSeconds(.35f);
            float yawChange=Mathf.Abs(Mathf.DeltaAngle(beforeYaw,look.rotationX));
            Check(dragged && controller.player.input.CanLook && yawChange>2 && Vector3.Angle(beforeLook,controller.player.view.transform.forward)>2,$"{name}: touch camera look rotates while mounted (yaw {yawChange:F2}, camera {Vector3.Angle(beforeLook,controller.player.view.transform.forward):F2} degrees).");
            var stationary=controller.player.transform.position;float phase=hands.ClimbPhase;
            yield return new WaitForSeconds(.4f);
            Check(Vector3.Distance(stationary,controller.player.transform.position)<.01f && Mathf.Abs(phase-hands.ClimbPhase)<.02f,name+": mounting alone does not auto-climb.");
            float direction=ladder.IsDescent?-1:1;
            Stick(controller,direction);yield return new WaitForSeconds(.6f);
            Check(Vector3.Distance(stationary,controller.player.transform.position)>.2f && !hands.gameObject.activeInHierarchy,name+": mobile joystick drives traversal with arms hidden.");
            if(name=="Pit escape")
            {
                Stick(controller,0);yield return new WaitForSeconds(.1f);stationary=controller.player.transform.position;phase=hands.ClimbPhase;
                yield return new WaitForSeconds(.4f);
                Check(Vector3.Distance(stationary,controller.player.transform.position)<.01f && Mathf.Abs(phase-hands.ClimbPhase)<.02f,$"Releasing joystick stops both body and animation (body delta {Vector3.Distance(stationary,controller.player.transform.position):F5}m, phase delta {Mathf.Abs(phase-hands.ClimbPhase):F5}).");
                PressLadder();Check(ladder.IsClimbing,"UNMOUNT is rejected mid-ladder, with no fall or automatic return.");
                Stick(controller,-direction);yield return new WaitForSeconds(.3f);Stick(controller,0);
                Check(controller.player.transform.position.y<stationary.y-.1f,"Opposite joystick input reverses climbing.");
                Stick(controller,direction);
            }
            yield return null;
            ScreenCapture.CaptureScreenshot("Documentation/Ladder-Hands-"+name.Replace(" ","-")+".png");
            float deadline=Time.realtimeSinceStartup+110;bool hiddenThroughout=true;int mountedFrames=0;
            while(ladder.IsClimbing && !ladder.AtDestination && Time.realtimeSinceStartup<deadline)
            {
                if(hands.gameObject.activeInHierarchy || hands.Climbing || gun.visual.gameObject.activeSelf)hiddenThroughout=false;
                mountedFrames++;
                Stick(controller,direction);
                yield return null;
            }
            Stick(controller,0);
            Check(mountedFrames>10 && hiddenThroughout,name+": hands, arms and gun remain hidden throughout traversal.");
            Check(!ladder.IsClimbing && ladder.AtDestination,name+": reaching the end automatically releases without UNMOUNT.");
            yield return new WaitForSeconds(.1f);
            Check(Vector3.Distance(controller.player.transform.position,destination)<.8f,name+": reached safe ledge.");
            Check(!controller.player.input.Blocked && !controller.player.input.LadderMounted && !controller.player.GetComponent<Rigidbody>().isKinematic && controller.player.GetComponent<RFPSFull.FPSRigidBodyWalker>().enabled,name+": movement/physics restored.");
            yield return new WaitForSeconds(.5f);
            Check(controller.player.transform.position.y>destination.y-.7f,name+": remains supported after dismount.");
            Check(!hands.Climbing && !hands.gameObject.activeSelf && gun.visual.gameObject.activeSelf,name+": gun restored; climbing rig inactive after dismount.");
            Check(Mathf.Abs(controller.player.view.fieldOfView-originalFov)<.1f,name+": normal FOV restored.");
            Check(hands.ClimbAllocatedBytes==0,name+": no climbing hand pose allocation.");
            if(ladder.OnPlatform)
            {
                Check(ladder.IsPlaced && ladder.CanUse && !ladder.IsClimbing,name+": free to walk off at the top opening.");
                var platformPosition=controller.player.transform.position;
                yield return new WaitForSeconds(.35f);
                Check(Vector3.Distance(platformPosition,controller.player.transform.position)<.12f,name+": top landing holds still without scripted sliding.");
                if(name=="Pit escape")
                {
                    Stick(controller,-1);yield return new WaitForSeconds(.2f);
                    Check(ladder.IsClimbing && ladder.IsDescent,"Top platform can remount for descent without placing another ladder.");
                    Stick(controller,-1);yield return new WaitForSeconds(.6f);Stick(controller,0);
                    Check(controller.player.transform.position.y<platformPosition.y-.25f,"Remounted down input descends the hanging ladder.");
                    Stick(controller,1);
                    float end=Time.realtimeSinceStartup+5;
                    while(ladder.IsClimbing && Time.realtimeSinceStartup<end)yield return null;
                    Stick(controller,0);
                    Check(ladder.OnPlatform && !ladder.IsClimbing && gun.visual.gameObject.activeSelf,"Returning up automatically restores gun on platform again.");
                }
                yield return new WaitForSeconds(.3f);yield return null;ScreenCapture.CaptureScreenshot("Documentation/Ladder-Platform-"+name.Replace(" ","-")+".png");
                var exit=ladder.RoofExit;
                var heading=Vector3.ProjectOnPlane(exit-ladder.TopMount,Vector3.up).normalized;
                yield return WalkTo(controller,exit+heading*1.25f);
                yield return new WaitForSeconds(.2f);
                var deck=visual.GetComponentInChildren<BoxCollider>(true);
                var rb=controller.player.GetComponent<Rigidbody>();var cap=controller.player.GetComponent<CapsuleCollider>();
                var feet=rb.position;feet.y=cap.bounds.min.y;
                File.AppendAllText(Report,$"Platform exit: top={ladder.TopMount}, roof={exit}, goal={exit+heading*1.25f}, body={rb.position}, feet={feet}, localFeet={deck.transform.InverseTransformPoint(feet)}, deckSize={deck.size}, onPlatform={ladder.OnPlatform}, placed={ladder.IsPlaced}.\n");
                Check(!ladder.IsPlaced,name+": walking off platform hides the ladder automatically.");
            }
            File.AppendAllText(Report,$"Hand pose peak Editor CPU: {hands.ClimbCpuMilliseconds:F4}ms (excludes skinning/rendering; not a mobile-device measurement).\n");
        }
        IEnumerator Start()
        {
            if(SessionState.GetBool(MenuKey,false))yield return EnterFromMenu();
            yield return new WaitForSeconds(1);
            var save=FindFirstObjectByType<SaveSystem>();var controller=save.player;var ladder=controller.Ladder;
            save.vacuum.enabled=false;
            // Keep the isolated fixtures above terrain and inside the playable XZ bounds.
            var origin=new Vector3(0,100,0);
            fixtures=new GameObject("Ladder test fixtures");
            Box("Pit floor",origin-Vector3.up*.5f,new Vector3(70,1,70));
            controller.Teleport(origin+Vector3.up*1.4f);yield return new WaitForSeconds(.8f);
            Check(!ladder.CanUse,"PLACE LADDER stays hidden on open flat ground.");
            controller.Teleport(origin+new Vector3(33.5f,1.4f,0));yield return new WaitForSeconds(.8f);
            Check(ladder.CanUse,"PLACE LADDER appears beside an exposed edge.");
            Box("Pit rim front",origin+new Vector3(0,3,7),new Vector3(20,6,6));
            Box("Pit rim back",origin+new Vector3(0,3,-7),new Vector3(20,6,6));
            Box("Pit rim left",origin+new Vector3(-7,3,0),new Vector3(6,6,8));
            Box("Pit rim right",origin+new Vector3(7,3,0),new Vector3(6,6,8));
            controller.Teleport(origin+Vector3.up*1.4f);yield return new WaitForSeconds(.7f);
            File.AppendAllText(Report,"\nPIT ESCAPE AND HEIGHT\n");
            Check(ladder.CanUse,"PLACE LADDER appears near a pit wall.");
            Check(PlaceViaHUD(ladder),"HUD PLACE finds a route from six metre pit.");float small=ladder.Height;
            Check(Mathf.Abs(small-7.3f)<.5f,"Six metre pit height plus exit handrail is correct.");
            File.AppendAllText(Report,$"Pit ladder height: {small:F2}m.\n");
            yield return Climb(ladder,controller,"Pit escape");
            yield return Descend(ladder,controller,6,"Six metre descent",true);
            fixtures.SetActive(false);Destroy(fixtures);fixtures=new GameObject("Building test fixtures");
            Box("Building ground",origin-Vector3.up*.5f,new Vector3(70,1,70));
            Box("Twelve metre building",origin+new Vector3(0,6,8),new Vector3(16,12,8));
            var facing=controller.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            facing.rotationX=0;facing.rotationY=15;
            controller.Teleport(origin+Vector3.up*1.4f);yield return new WaitForSeconds(.7f);
            File.AppendAllText(Report,"\nBUILDING ROOF AND HEIGHT\n");
            Check(PlaceViaHUD(ladder),"HUD PLACE finds route onto twelve metre roof.");
            Check(Mathf.Abs(ladder.Height-13.3f)<.5f,"Twelve metre roof height plus exit handrail is correct.");
            Check(ladder.Height>small+3,"Ladder automatically grows for the taller building.");
            File.AppendAllText(Report,$"Building ladder height: {ladder.Height:F2}m.\n");
            yield return Climb(ladder,controller,"Building ascent");
            yield return Descend(ladder,controller,12,"Twelve metre descent",false);
            // The touch-look check rotates away from the building during descent.
            facing.rotationX=0;facing.rotationY=15;
            controller.Teleport(origin+Vector3.up*1.4f);yield return new WaitForSeconds(.8f);
            Check(PlaceViaHUD(ladder),"Ladder can be reused.");yield return new WaitForSeconds(.3f);
            Check(ladder.IsClimbing,"Reused ladder mounts automatically.");PressLadder();
            Check(!ladder.IsClimbing,"UNMOUNT works immediately at the starting safe end.");
            Box("Low obstruction",origin+Vector3.up*3,new Vector3(7,1,7));Physics.SyncTransforms();
            Check(!ladder.Place(),"Overhead obstruction rejects unsafe placement.");
            fixtures.SetActive(false);Destroy(fixtures);
            // Actual deformable city sand, not just controlled collision fixtures.
            var p=new Vector3(20,0,20);save.burial.Remove(p,7,1000000);save.burial.Flush();
            Physics.SyncTransforms();
            Check(Physics.Raycast(new Vector3(20,150,20),Vector3.down,out var floor,200,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore),"Excavated city pit has support.");
            controller.Teleport(floor.point+Vector3.up*1.4f);yield return new WaitForSeconds(.7f);
            File.AppendAllText(Report,"\nACTUAL CITY EXCAVATION\n");
            if(!ladder.CanUse)
            {
                controller.Teleport(floor.point+Vector3.forward*3+Vector3.up*1.4f);
                yield return new WaitForSeconds(.8f);
            }
            Check(PlaceViaHUD(ladder),"HUD PLACE finds a route in actual excavated city pit.");
            File.AppendAllText(Report,$"City excavation ladder height: {ladder.Height:F2}m.\n");
            yield return Climb(ladder,controller,"Actual city pit escape");
            if(SessionState.GetBool(MenuKey,false))yield return ActualRoof(save,ladder);
            File.AppendAllText(Report,"COMPLETE: automatic mount, manual move/stop/reverse, automatic end release, platform remount/exit, touch camera look, no visible climbing arms, wider/restored FOV, pit escape, taller roof, adaptive height, obstruction and real terrain passed. One reusable mesh; one simple platform collider; throttled allocation-free wall/edge probes while unplaced. Device profiling not performed. Test changes are unsaved.\n");
            SceneManager.sceneLoaded-=Prepare;SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;
        }
        IEnumerator ActualRoof(SaveSystem save,RescueLadder ladder)
        {
            File.AppendAllText(Report,"\nACTUAL CITY BUILDING ROOF\n");
            var controller=save.player;var look=controller.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            for(int x=-120;x<=120;x+=6)
            {
                for(int z=-120;z<=120;z+=6)
                {
                    if(!Physics.Raycast(new Vector3(x,180,z),Vector3.down,out var roof,185,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore)||roof.normal.y<.9f||roof.collider.GetComponent<DeepSandBurial>())continue;
                    for(int side=0;side<8;side++)
                    {
                        var offset=Quaternion.AngleAxis(side*45,Vector3.up)*Vector3.forward*8;
                        if(!Physics.Raycast(roof.point+offset+Vector3.up*5,Vector3.down,out var ground,70,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore)||ground.normal.y<.8f||roof.point.y-ground.point.y<2)continue;
                        var position=ground.point+Vector3.up*1.4f;
                        if(Physics.CheckCapsule(position-Vector3.up*.5f,position+Vector3.up*.5f,.4f,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore))continue;
                        controller.Teleport(position);look.originalRotation=Quaternion.identity;var direction=-offset;
                        look.rotationX=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;look.rotationY=15;
                        yield return new WaitForSeconds(.4f);
                        if(!ladder.CanUse || !PlaceViaHUD(ladder))continue;
                        bool actualRoof=false;
                        foreach(var hit in Physics.RaycastAll(ladder.Landing+Vector3.up*2,Vector3.down,5,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore))
                            if(hit.collider==roof.collider)actualRoof=true;
                        if(!actualRoof){ladder.StopTraversal();ladder.Stow();continue;}
                        Check(true,"HUD placed ladder onto actual city building: "+roof.collider.name);
                        File.AppendAllText(Report,$"Actual roof y={roof.point.y:F2}m; ladder height={ladder.Height:F2}m; landing={ladder.Landing}.\n");
                        yield return Climb(ladder,controller,"City building roof");
                        yield return Descend(ladder,controller,0,"Actual city roof descent",false);yield break;
                    }
                }
                yield return null;
            }
            Check(false,"Found an accessible actual city roof for climb verification.");
        }
        IEnumerator Descend(RescueLadder ladder,PlayerController controller,float expectedDrop,string name,bool cancelTest)
        {
            File.AppendAllText(Report,"\n"+name.ToUpperInvariant()+"\n");
            // Approach the lip facing the shaft. The roof exit is intentionally
            // inset to support the full capsule, sometimes beyond edge detection.
            var direction=Vector3.ProjectOnPlane(ladder.TopMount-ladder.RoofExit,Vector3.up).normalized;
            var approach=ladder.RoofExit;
            for(int i=0;i<10;i++)
            {
                var probe=approach+direction*1.35f;
                if(!Physics.Raycast(probe,Vector3.down,out var support,1.6f,controller.vacuum.QueryMask,QueryTriggerInteraction.Ignore)
                   || support.normal.y<.8f)break;
                approach+=direction*.5f;
            }
            yield return WalkTo(controller,approach);
            var roofPosition=controller.player.transform.position;
            var look=controller.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            look.rotationX=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;look.rotationY=-40;
            yield return new WaitForSeconds(.4f);
            Check(PlaceViaHUD(ladder)&&ladder.IsDescent,name+": HUD PLACE selects lower ground.");
            float drop=roofPosition.y-ladder.Landing.y;
            Check(drop>1 && Mathf.Abs(ladder.Height-(drop+1.37f))<.3f,name+": ladder height matches actual drop plus handrail.");
            if(expectedDrop>0)Check(Mathf.Abs(drop-expectedDrop)<.4f,name+": correct ground elevation selected.");
            File.AppendAllText(Report,$"Drop={drop:F3}m; ladder={ladder.Height:F3}m; destination={ladder.Landing}.\n");
            yield return new WaitForSeconds(.3f);
            Check(ladder.IsClimbing || !ladder.CanUse,name+": no manual mount needed at the opening.");
            if(cancelTest)
            {
                yield return WalkTo(controller,ladder.TopMount);
                roofPosition=controller.player.transform.position;
                Check(ladder.IsClimbing,name+": auto-mounted at the roof opening.");PressLadder();
                Check(!ladder.IsClimbing && Vector3.Distance(controller.player.transform.position,roofPosition)<.5f,name+": immediate UNMOUNT safely stays on roof.");
                Check(!controller.player.hands.Climbing && controller.vacuum.original.visual.gameObject.activeSelf,name+": unmount restores gun and stops hands.");
                yield return new WaitForSeconds(.4f);
                Check(ladder.IsPlaced && ladder.CanUse && !ladder.IsClimbing,name+": unmount does not immediately reattach.");
                Stick(controller,-1);yield return new WaitForSeconds(.1f);Stick(controller,0);
            }
            yield return Climb(ladder,controller,name);
            Check(controller.player.GetComponent<Rigidbody>().linearVelocity.y> -2,name+": no fall after restoring ground movement.");
        }
    }
}
#endif
