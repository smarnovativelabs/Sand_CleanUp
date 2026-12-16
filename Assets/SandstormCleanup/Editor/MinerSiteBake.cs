using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SandstormCleanup.Editor
{
    // This runs only when the environment geometry or drop-off locations change.
    public static class MinerSiteBake
    {
        [MenuItem("Sandstorm/Bake Sand Miner ground and survey")]
        public static void Bake()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.name!="Sand_Miner")
                throw new InvalidOperationException("Open Sand_Miner in Edit Mode.");
            var city=scene.GetRootGameObjects().Single(x=>x.name=="Sand_City");
            var colliders=city.GetComponentsInChildren<MeshCollider>();
            var save=scene.GetRootGameObjects().Single(x=>x.GetComponent<SaveSystem>()).GetComponent<SaveSystem>();
            var sand=save.burial;
            var data=sand.GetComponent<Terrain>().terrainData;
            var origin=sand.transform.position;
            var size=data.size;
            int n=data.heightmapResolution;
            var ground=new byte[n*n];
            const int map=256;
            var survey=new byte[map*map];
            Physics.SyncTransforms();
            var roads=colliders.Where(c=>c.name.StartsWith("Roads.")||c.name=="Railway_Tracks").ToArray();
            var baseMeshes=colliders.Where(c=>c.name=="Terrain"||c.name=="Start_Point"||c.name=="Floor_Patches"||c.name.StartsWith("Roads.")).ToArray();
            var buildings=colliders.Where(c=>c.GetComponent<SandSurface>()&&c.bounds.size.y>4&&!c.name.StartsWith("Roads.")).ToArray();
            float Top(MeshCollider[] meshes,float x,float z)
            {
                float y=sand.excavationFloor;
                var ray=new Ray(new Vector3(x,origin.y+size.y+64,z),Vector3.down);
                foreach(var mesh in meshes)
                    if(mesh.Raycast(ray,out var hit,size.y+64))y=Mathf.Max(y,hit.point.y);
                return y;
            }
            // Stop slightly under solid roads to reveal their texture without z-fighting.
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                float y=Top(baseMeshes,origin.x+size.x*x/(n-1),origin.z+size.z*z/(n-1));
                ground[z*n+x]=(byte)Mathf.Clamp(Mathf.FloorToInt((y-sand.excavationFloor-.12f)*10),0,255);
            }
            for(int z=0;z<map;z++)for(int x=0;x<map;x++)
            {
                float px=origin.x+size.x*x/(map-1),pz=origin.z+size.z*z/(map-1);
                if(Top(buildings,px,pz)>2.5f)survey[z*map+x]=2;
                else if(Top(roads,px,pz)>sand.excavationFloor)survey[z*map+x]=1;
            }
            Undo.RecordObject(sand,"Bake Sand Miner ground");
            sand.groundOffsets=ground;
            sand.surveyFeatures=survey;
            var machine=save.vacuum.truck.machine;
            if(machine.TryGetComponent<SandCampAnchor>(out var anchor))
            {
                Undo.RecordObject(anchor,"Bake machine support");
                var p=machine.transform.position;
                anchor.supportHeight=Top(colliders,p.x,p.z);
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
