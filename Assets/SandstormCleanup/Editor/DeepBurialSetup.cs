using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace SandstormCleanup.Editor
{
    public static class DeepBurialSetup
    {
        const string Root="Assets/SandstormCleanup";
        public static float Height(float x,float z)=>46+6*Mathf.Sin((x+z*.4f)/77)+4*Mathf.Sin((z-x*.2f)/63)+6*(Mathf.PerlinNoise(x*.007f+19,z*.007f+31)-.5f);
        [MenuItem("Sandstorm/Bury City Under Deep Dunes")]
        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.path!=Root+"/Scenes/City Environment.unity")throw new System.InvalidOperationException("Open City Environment in Edit mode.");
            if(Object.FindFirstObjectByType<DeepSandBurial>())throw new System.InvalidOperationException("Deep burial is already installed.");
            string backup=Root+"/Scenes/City Environment - Surface Cleanup.unity";
            if(!File.Exists(backup))AssetDatabase.CopyAsset(scene.path,backup);
            Directory.CreateDirectory(Root+"/Terrain");AssetDatabase.Refresh();
            const int resolution=1025;const float size=1280;
            var data=new TerrainData{heightmapResolution=resolution,size=new Vector3(size,128,size),alphamapResolution=32,baseMapResolution=512};
            var heights=new float[resolution,resolution];
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)heights[z,x]=(Height(-640+x*size/(resolution-1),-640+z*size/(resolution-1))+2)/128;
            data.SetHeights(0,0,heights);
            var texture=new Texture2D(128,128,TextureFormat.RGBA32,true){name="Dune fine ripples",wrapMode=TextureWrapMode.Repeat};
            for(int y=0;y<128;y++)for(int x=0;x<128;x++){
                float u=x/128f,v=y/128f;
                float ripple=Mathf.Sin((u*8+Mathf.Sin(v*6.283185f)*.24f)*6.283185f);
                float grain=Mathf.Sin(x*41.23f+y*17.17f)*.018f;
                float shade=1+ripple*.035f+grain;
                // URP terrain treats diffuse alpha as smoothness. Dry sand needs zero.
                texture.SetPixel(x,y,new Color(.72f*shade,.54f*shade,.32f*shade,0));
            }
            texture.Apply(true);AssetDatabase.CreateAsset(texture,Root+"/Terrain/Dune Ripples.asset");
            var layer=new TerrainLayer{diffuseTexture=texture,tileSize=new Vector2(10,10),smoothness=0,metallic=0};
            AssetDatabase.CreateAsset(layer,Root+"/Terrain/Deep Sand.terrainlayer");data.terrainLayers=new[]{layer};
            AssetDatabase.CreateAsset(data,Root+"/Terrain/Buried City Dunes.asset");
            var go=Terrain.CreateTerrainGameObject(data);go.name="Deep Sand - Buried City";go.transform.position=new Vector3(-640,-2,-640);
            var terrain=go.GetComponent<Terrain>();terrain.drawInstanced=true;terrain.heightmapPixelError=3;terrain.basemapDistance=250;terrain.allowAutoConnect=false;
            var material=new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
            AssetDatabase.CreateAsset(material,Root+"/Terrain/Deep Sand Terrain.mat");terrain.materialTemplate=material;
            var burial=go.AddComponent<DeepSandBurial>();
            var save=Object.FindFirstObjectByType<SaveSystem>();save.burial=burial;save.saveSlot="SandstormCity-DeepBurial-v1";save.persistence=true;
            var player=save.player;player.burial=burial;player.vacuum=save.vacuum;
            var drifts=scene.GetRootGameObjects().FirstOrDefault(x=>x.name=="Cleanable Sand Drifts");if(drifts)drifts.SetActive(false);
            save.surfaces=GameObject.Find("City Environment").GetComponentsInChildren<SandSurface>();
            foreach(var bin in save.vacuum.bins){
                var p=bin.transform.position;p.y=Height(p.x,p.z)+.06f;bin.transform.position=p;
                var anchor=bin.gameObject.AddComponent<SandCampAnchor>();anchor.burial=burial;
            }
            var spawn=new Vector3(-94.64f,0,-50);spawn.y=Height(spawn.x,spawn.z)+1.5f;player.spawn=spawn;
            var root=player.transform.root;root.position+=spawn-player.player.transform.position;
            player.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>().rotationY=-12;
            player.player.view.farClipPlane=1300;
            var wind=Object.FindFirstObjectByType<DustyWind>();wind.intensity=.48f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.0023f;RenderSettings.fogColor=new Color(.68f,.65f,.56f);
            var overview=scene.GetRootGameObjects().First(x=>x.name=="City Overview Camera (disabled)").GetComponent<Camera>();
            overview.transform.position=new Vector3(370,270,-430);overview.transform.LookAt(new Vector3(0,75,0));overview.farClipPlane=1800;overview.fieldOfView=55;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAt(new Vector3(0,75,0),overview.transform.rotation,420);
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("Burial complete. Dunes cover 1280m square. Player starts at "+spawn);
        }
    }
}
