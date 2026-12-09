var matPath="Assets/_Can Em All/Art/KnockoutEyes.mat";
var mat=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(matPath);
if(!mat){mat=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Unlit"));mat.SetColor("_BaseColor",new UnityEngine.Color(.018f,.012f,.009f));UnityEditor.AssetDatabase.CreateAsset(mat,matPath);}
foreach(var n in new[]{"Orange","Blue","Pink","Red","Creepy"}) {
 var path="Assets/_Can Em All/Prefabs/Can Em All/"+n+"Creature.prefab";
 var p=UnityEditor.PrefabUtility.LoadPrefabContents(path);
 try {var r=p.GetComponent<CanEmAll.FactoryCreatureRagdoll>();if(!r)r=p.AddComponent<CanEmAll.FactoryCreatureRagdoll>();r.eyeMaterial=mat;UnityEditor.PrefabUtility.SaveAsPrefabAsset(p,path);}finally{UnityEditor.PrefabUtility.UnloadPrefabContents(p);}
}
var player=UnityEngine.Object.FindFirstObjectByType<CanEmAll.FactoryPlayer>();
var sights=player.GetComponent<RFPSFull.Ironsights>();
sights.sprintFov=70;sights.sprintStrafeRoll=.65f;sights.walkStrafeRoll=.35f;
sights.walkAngleBob=new UnityEngine.Vector3(-.005f,-.04f,.02f);sights.sprintAngleBob=new UnityEngine.Vector3(-.03f,-.16f,.16f);
player.hands.runCycleSeconds=.6f;
UnityEditor.EditorUtility.SetDirty(sights);UnityEditor.EditorUtility.SetDirty(player.hands);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();UnityEditor.AssetDatabase.SaveAssets();
return "Five creature ragdolls configured; subtle RFPS camera roll saved.";
