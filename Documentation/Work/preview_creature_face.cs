var p=UnityEngine.Object.FindFirstObjectByType<CanEmAll.FactoryPlayer>();p.session.PersistProgress=false;
p.GetComponent<RFPSFull.FPSRigidBodyWalker>().enabled=false;p.GetComponent<UnityEngine.Rigidbody>().constraints=UnityEngine.RigidbodyConstraints.FreezeAll;p.transform.position=new UnityEngine.Vector3(-10,1,18);p.GetComponent<UnityEngine.Rigidbody>().position=p.transform.position;
var look=p.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();look.enabled=false;
var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/_Can Em All/Prefabs/Can Em All/OrangeCreature.prefab");
var go=UnityEngine.Object.Instantiate(prefab,new UnityEngine.Vector3(-10,.1f,20),UnityEngine.Quaternion.identity);go.name="Ragdoll Visual Check";
var c=go.GetComponent<CanEmAll.FactoryCreature>();c.Spawn(p.session);c.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled=false;go.transform.rotation=UnityEngine.Quaternion.Euler(0,180,0);
c.Hit(100,UnityEngine.Vector3.forward,true);c.GetComponent<CanEmAll.FactoryCreatureRagdoll>().Suspend();c.GetComponent<UnityEngine.Rigidbody>().isKinematic=true;
look.transform.rotation=UnityEngine.Quaternion.LookRotation(go.transform.position+UnityEngine.Vector3.up*.5f-p.view.transform.position);
return "Face pose ready";
