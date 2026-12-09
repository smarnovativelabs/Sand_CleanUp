var p=UnityEngine.Object.FindFirstObjectByType<CanEmAll.FactoryPlayer>();p.session.PersistProgress=false;p.input.Blocked=true;
p.GetComponent<RFPSFull.FPSRigidBodyWalker>().enabled=false;p.view.GetComponent<RFPSFull.CameraControl>().enabled=false;p.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>().enabled=false;
p.view.transform.position=new UnityEngine.Vector3(-10,1.05f,18);p.view.transform.rotation=UnityEngine.Quaternion.LookRotation(new UnityEngine.Vector3(0,-.4f,3));
foreach(var c in UnityEngine.Object.FindObjectsByType<CanEmAll.FactoryCreature>(UnityEngine.FindObjectsSortMode.None))c.gameObject.SetActive(false);
var names=new[]{"Orange","Blue","Pink","Red","Creepy"};
for(int i=0;i<names.Length;i++){
 var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/_Can Em All/Prefabs/Can Em All/"+names[i]+"Creature.prefab");var go=UnityEngine.Object.Instantiate(prefab,new UnityEngine.Vector3(-10+(i-2)*.7f,.03f,21),UnityEngine.Quaternion.identity);var c=go.GetComponent<CanEmAll.FactoryCreature>();c.Spawn(p.session);c.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled=false;c.Hit(100,UnityEngine.Vector3.forward,true);var r=c.GetComponent<CanEmAll.FactoryCreatureRagdoll>();r.Suspend();var rb=c.GetComponent<UnityEngine.Rigidbody>();rb.isKinematic=true;rb.rotation=UnityEngine.Quaternion.Euler(0,180,0);go.transform.rotation=rb.rotation;
}
return "Five knockout expressions staged in Play Mode";
