var colors=new[]{new UnityEngine.Color(1,.68f,.015f),new UnityEngine.Color(.14f,.65f,.85f),new UnityEngine.Color(.72f,.4f,.62f),new UnityEngine.Color(.94f,.2f,.2f),new UnityEngine.Color(.18f,.67f,.7f)};
var names=new[]{"Orange","Blue","Pink","Red","Creepy"};
for(int i=0;i<names.Length;i++){
 var path="Assets/_Can Em All/Art/"+names[i]+"_ClosedEyes.mat";var mat=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
 if(!mat){mat=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));UnityEditor.AssetDatabase.CreateAsset(mat,path);}mat.SetColor("_BaseColor",colors[i]);mat.SetFloat("_Smoothness",.05f);UnityEditor.EditorUtility.SetDirty(mat);
 var prefabPath="Assets/_Can Em All/Prefabs/Can Em All/"+names[i]+"Creature.prefab";var p=UnityEditor.PrefabUtility.LoadPrefabContents(prefabPath);try{p.GetComponent<CanEmAll.FactoryCreatureRagdoll>().eyelidMaterial=mat;UnityEditor.PrefabUtility.SaveAsPrefabAsset(p,prefabPath);}finally{UnityEditor.PrefabUtility.UnloadPrefabContents(p);}
}UnityEditor.AssetDatabase.SaveAssets();return "Closed eye surfaces configured";


