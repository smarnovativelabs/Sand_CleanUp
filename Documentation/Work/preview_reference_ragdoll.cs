var p=UnityEngine.Object.FindFirstObjectByType<CanEmAll.FactoryPlayer>();p.session.PersistProgress=false;p.input.previewTouchControls=true;
p.GetComponent<RFPSFull.FPSRigidBodyWalker>().enabled=false;p.GetComponent<UnityEngine.Rigidbody>().constraints=UnityEngine.RigidbodyConstraints.FreezeAll;p.GetComponent<UnityEngine.Rigidbody>().position=new UnityEngine.Vector3(-10,1,18);p.transform.position=new UnityEngine.Vector3(-10,1,18);
var look=p.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();look.enabled=false;
foreach(var old in UnityEngine.Object.FindObjectsByType<CanEmAll.FactoryCreature>(UnityEngine.FindObjectsSortMode.None))old.gameObject.SetActive(false);
var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/_Can Em All/Prefabs/Can Em All/OrangeCreature.prefab");var go=UnityEngine.Object.Instantiate(prefab,new UnityEngine.Vector3(-10,.05f,20),UnityEngine.Quaternion.identity);go.name="Ragdoll Motion Preview";var c=go.GetComponent<CanEmAll.FactoryCreature>();c.maxHealth=2;c.Spawn(p.session);c.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled=false;go.transform.rotation=UnityEngine.Quaternion.Euler(0,180,0);
p.bat.Select(true);UnityEngine.Time.timeScale=.35f;float start=UnityEngine.Time.time,next=start;int index=0;bool hit=false;
UnityEditor.EditorApplication.CallbackFunction captureMotion=null;
captureMotion=()=>{if(!UnityEngine.Application.isPlaying){UnityEditor.EditorApplication.update-=captureMotion;return;}float t=UnityEngine.Time.time-start;
 if(t<.45f)look.transform.rotation=UnityEngine.Quaternion.LookRotation(new UnityEngine.Vector3(-10,.55f,21)-p.view.transform.position);
 if(t>.55f&&!hit){hit=true;p.Punch();}
 
 if(UnityEngine.Time.time<next)return;next=UnityEngine.Time.time+.12f;
 UnityEngine.ScreenCapture.CaptureScreenshot("Documentation/ReferencePolish/motion_"+(index++).ToString("D2")+".png");
 if(t>2.6f){UnityEditor.EditorApplication.update-=captureMotion;UnityEngine.Time.timeScale=1;}
};UnityEditor.EditorApplication.update+=captureMotion;return "Recording ragdoll motion";


