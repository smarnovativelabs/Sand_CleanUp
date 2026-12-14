using UnityEditor;
using UnityEngine;
using System.IO;

namespace SandstormCleanup.Editor
{
    public static class MetalLadderBaker
    {
        const string Folder="Assets/SandstormCleanup/Resources/Ladder/";
        [InitializeOnLoadMethod] static void Schedule()=>EditorApplication.delayCall+=BakeIfNeeded;
        static void BakeIfNeeded()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Folder+"MetalModules.fbx") || File.Exists(Folder+"MetalModules-v3.txt"))return;
            Bake();
        }
        [MenuItem("Sandstorm/Bake Imported Metal Ladder")]
        static void Bake()
        {
            var importer=(ModelImporter)AssetImporter.GetAtPath(Folder+"MetalModules.fbx");
            if(!importer)return;
            if(!importer.isReadable){importer.isReadable=true;importer.SaveAndReimport();}
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"MetalModules.fbx");
            foreach(var filter in source.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=Object.Instantiate(filter.sharedMesh);
                var vertices=mesh.vertices;var matrix=source.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int i=0;i<vertices.Length;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);
                var unique=new System.Collections.Generic.List<Vector3>();var lookup=new System.Collections.Generic.Dictionary<Vector3Int,int>();
                var indices=new int[vertices.Length];
                for(int i=0;i<vertices.Length;i++)
                {
                    var v=vertices[i];var key=new Vector3Int(Mathf.RoundToInt(v.x*100000),Mathf.RoundToInt(v.y*100000),Mathf.RoundToInt(v.z*100000));
                    if(!lookup.TryGetValue(key,out int id)){id=unique.Count;unique.Add(v);lookup.Add(key,id);}indices[i]=id;
                }
                var triangles=mesh.triangles;for(int i=0;i<triangles.Length;i++)triangles[i]=indices[triangles[i]];
                mesh.Clear();mesh.SetVertices(unique);mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();
                string path=Folder+"Metal"+filter.name+".asset";
                var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);}else AssetDatabase.CreateAsset(mesh,path);
            }
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Dusty Yellow Painted Steel"};
            mat.color=new Color(.72f,.48f,.16f);mat.SetFloat("_Metallic",.18f);mat.SetFloat("_Smoothness",.19f);
            const string materialPath=Folder+"DustyYellow.mat";
            var existing=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(existing){EditorUtility.CopySerialized(mat,existing);Object.DestroyImmediate(mat);}else AssetDatabase.CreateAsset(mat,materialPath);
            File.WriteAllText(Folder+"MetalModules-v3.txt","Welded original FBX geometry; 0.38m fixed rung spacing.");
            AssetDatabase.SaveAssets();
            Debug.Log("Imported metal ladder modules baked: fixed rung pitch, one material, combined at placement.");
        }
    }
}
