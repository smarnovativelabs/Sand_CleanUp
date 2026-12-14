using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
namespace SandstormCleanup.Editor
{
    public static class ClimbingForearmsBaker
    {
        [MenuItem("Sandstorm/Bake Climbing Forearms")]
        public static void Bake()
        {
            var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Can Em All/Art/Hands/TailoredSleeves.asset");
            var mesh=Object.Instantiate(source);mesh.name="ClimbingForearms";
            var weights=source.boneWeights;var sourceTriangles=source.triangles;var triangles=new List<int>();
            float Weight(int v){var w=weights[v];return ((w.boneIndex0==1||w.boneIndex0==3)?w.weight0:0)+((w.boneIndex1==1||w.boneIndex1==3)?w.weight1:0)+((w.boneIndex2==1||w.boneIndex2==3)?w.weight2:0)+((w.boneIndex3==1||w.boneIndex3==3)?w.weight3:0);}
            for(int i=0;i<sourceTriangles.Length;i+=3)
                if(Weight(sourceTriangles[i])>=.5f && Weight(sourceTriangles[i+1])>=.5f && Weight(sourceTriangles[i+2])>=.5f)
                {triangles.Add(sourceTriangles[i]);triangles.Add(sourceTriangles[i+1]);triangles.Add(sourceTriangles[i+2]);}
            mesh.triangles=triangles.ToArray();mesh.RecalculateBounds();
            const string path="Assets/SandstormCleanup/Resources/Ladder/ClimbingForearms.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);}else AssetDatabase.CreateAsset(mesh,path);
            AssetDatabase.SaveAssets();
            System.IO.File.WriteAllText("Documentation/ForearmBake.txt",$"Forearm triangles {triangles.Count/3} of {sourceTriangles.Length/3}; retained original four-bone bindposes.");
        }
    }
}
