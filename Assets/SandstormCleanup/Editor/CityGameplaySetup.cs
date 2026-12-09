using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CanEmAll;
namespace SandstormCleanup.Editor
{
    public static class CityGameplaySetup
    {
        const string Root="Assets/SandstormCleanup";
        [MenuItem("Sandstorm/Install City Gameplay")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Edit mode required.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=Root+"/Scenes/City Environment.unity")throw new System.InvalidOperationException("Open City Environment first.");
            if(Object.FindFirstObjectByType<VacuumGun>())throw new System.InvalidOperationException("City gameplay is already installed.");
            Directory.CreateDirectory(Root+"/Meshes/Cleanable");
            var originalScene=EditorSceneManager.OpenScene("Assets/_Can Em All/Scenes/Can_Em_All.unity",OpenSceneMode.Additive);
            var source=originalScene.GetRootGameObjects().First(x=>x.name=="RFPS Main Complete");
            var rig=Object.Instantiate(source);rig.name="City Player - Existing RFPS + Vacuum";
            SceneManager.MoveGameObjectToScene(rig,scene);
            // Clone remaps internal references. Remove all references back to the factory scene.
            foreach(var component in rig.GetComponentsInChildren<Component>(true))
            {
                if(!component)continue;var so=new SerializedObject(component);var p=so.GetIterator();bool changed=false;
                while(p.Next(true))if(p.propertyType==SerializedPropertyType.ObjectReference && p.objectReferenceValue)
                {
                    var c=p.objectReferenceValue as Component;var go=p.objectReferenceValue as GameObject;
                    var target=c?c.gameObject:go;
                    if(target&&target.scene==originalScene){p.objectReferenceValue=null;changed=true;}
                }
                if(changed)so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.CloseScene(originalScene,true);
            var player=rig.GetComponentInChildren<FactoryPlayer>(true);
            var gun=player.vacuum;
            foreach(var b in rig.GetComponentsInChildren<MonoBehaviour>(true))
                if(b&&b.GetType().Namespace=="CanEmAll" && !(b is FactoryInput) && !(b is FactoryRFPSInput) && !(b is FactoryVacuumGun))b.enabled=false;
            player.enabled=false;player.session=null;player.bat=null;player.knife=null;player.pistol=player.uzi=player.ak47=player.shotgun=player.flamethrower=null;
            if(player.hands)player.hands.gameObject.SetActive(false);
            foreach(var r in rig.GetComponentsInChildren<Renderer>(true))if(!r.transform.IsChildOf(gun.visual))r.enabled=false;
            var weapons=rig.GetComponentInChildren<RFPSFull.PlayerWeapons>(true);weapons.firstWeapon=0;
            foreach(var c in rig.GetComponentsInChildren<Camera>(true)){c.enabled=c==player.view;if(c!=player.view)c.tag="Untagged";}
            foreach(var a in rig.GetComponentsInChildren<AudioListener>(true))a.enabled=a.gameObject==player.view.gameObject;
            var oldCamera=scene.GetRootGameObjects().FirstOrDefault(x=>x.name=="Main Camera");
            if(oldCamera){oldCamera.name="City Overview Camera (disabled)";oldCamera.SetActive(false);oldCamera.tag="Untagged";}
            player.view.tag="MainCamera";player.view.farClipPlane=1000;player.view.nearClipPlane=.03f;
            var cameraData=player.view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if(cameraData){cameraData.renderPostProcessing=false;cameraData.renderType=UnityEngine.Rendering.Universal.CameraRenderType.Base;cameraData.cameraStack.Clear();}
            var recenter=player.GetComponent<RFPSFull.WorldRecenter>();if(recenter)recenter.enabled=false;
            player.GetComponent<RFPSFull.FPSPlayer>().removePrefabRoot=false;
            player.input.Blocked=false;gun.SandMode=true;gun.actions=null;gun.counter=null;
            Vector3 spawn=new Vector3(-94.64f,1.5f,-64);
            Vector3 delta=spawn-player.transform.position;rig.transform.position+=delta;
            player.transform.rotation=Quaternion.identity;
            player.view.transform.parent.rotation=Quaternion.Euler(25,0,0);
            var systems=new GameObject("City Cleaning Systems");
            var upgrades=systems.AddComponent<UpgradeManager>();
            var tool=ScriptableObject.CreateInstance<ToolData>();AssetDatabase.CreateAsset(tool,Root+"/Settings/Basic Vacuum.asset");upgrades.tool=tool;
            var controller=player.gameObject.AddComponent<PlayerController>();controller.player=player;controller.upgrades=upgrades;controller.spawn=spawn;
            var vacuum=player.gameObject.AddComponent<VacuumGun>();vacuum.original=gun;vacuum.upgrades=upgrades;
            var particles=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));particles.SetColor("_BaseColor",new Color(.9f,.68f,.35f));AssetDatabase.CreateAsset(particles,Root+"/Materials/Sand Grains.mat");vacuum.particleMaterial=particles;
            var materials=new Dictionary<Material,Material>();var meshes=new Dictionary<Mesh,Mesh>();var surfaces=new List<SandSurface>();
            var city=GameObject.Find("City Environment");
            var drifts=GameObject.Find("Decorative Sand Drifts - no cleaning logic");if(drifts)drifts.SetActive(false);
            int index=0;
            foreach(var renderer in city.GetComponentsInChildren<MeshRenderer>())
            {
                var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                var sourceMesh=filter.sharedMesh;
                if(!meshes.TryGetValue(sourceMesh,out var mesh))
                {
                    mesh=Object.Instantiate(sourceMesh);mesh.name=sourceMesh.name+" Sand Atlas";
                    UnwrapParam.SetDefaults(out var unwrap);unwrap.packMargin=.025f;
                    if(!Unwrapping.GenerateSecondaryUVSet(mesh,unwrap))throw new System.Exception("Could not unwrap "+mesh.name);
                    // Runtime scene loads enforce this flag; editor-opened meshes can mask it.
                    var meshSettings=new SerializedObject(mesh);
                    meshSettings.FindProperty("m_IsReadable").boolValue=true;
                    meshSettings.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.CreateAsset(mesh,Root+"/Meshes/Cleanable/Surface "+meshes.Count.ToString("D3")+".asset");meshes.Add(sourceMesh,mesh);
                }
                filter.sharedMesh=mesh;
                var collider=renderer.GetComponent<MeshCollider>();if(!collider)collider=renderer.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=mesh;
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++){
                    var clean=slots[i];if(!materials.TryGetValue(clean,out var coated)){
                        coated=new Material(Shader.Find("Sandstorm/City Sand"));coated.name=clean.name+" Sand Coating";
                        coated.SetColor("_BaseColor",clean.color);if(clean.mainTexture)coated.SetTexture("_BaseMap",clean.mainTexture);
                        coated.enableInstancing=true;AssetDatabase.CreateAsset(coated,Root+"/Materials/"+coated.name+".mat");materials.Add(clean,coated);
                    }slots[i]=coated;
                }
                renderer.sharedMaterials=slots;
                // Per-renderer masks deliberately exclude static batching, which remaps mesh data.
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,StaticEditorFlags.OccluderStatic|StaticEditorFlags.OccludeeStatic);
                var surface=renderer.gameObject.AddComponent<SandSurface>();surface.id="city-"+index.ToString("D3");
                surface.resolution=renderer.bounds.size.magnitude>120?256:128;
                var center=renderer.bounds.center;surface.district=(center.x<0?0:2)+(center.z<0?0:1);
                surfaces.Add(surface);index++;
            }
            var bins=new List<DumpsterZone>();
            var teal=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.04f,.35f,.35f)};
            AssetDatabase.CreateAsset(teal,Root+"/Materials/Dropoff Teal.mat");
            Vector3[] locations={new Vector3(-99,0,-61),new Vector3(-202,0,-51),new Vector3(-12,0,-20),new Vector3(126,0,-48),new Vector3(-89,0,100),new Vector3(-11,0,103),new Vector3(126,0,105),new Vector3(-202,0,115)};
            foreach(var pos in locations){
                var go=new GameObject("SAND DROP-OFF");go.transform.position=pos;
                var bin=go.AddComponent<DumpsterZone>();bins.Add(bin);
                Cube(go.transform,"Floor",new Vector3(0,.2f,0),new Vector3(2.8f,.3f,1.8f),teal);
                Cube(go.transform,"Back",new Vector3(0,.9f,.85f),new Vector3(2.8f,1.6f,.15f),teal);
                Cube(go.transform,"Front",new Vector3(0,.65f,-.85f),new Vector3(2.8f,1.1f,.15f),teal);
                Cube(go.transform,"Left",new Vector3(-1.35f,.9f,0),new Vector3(.15f,1.6f,1.8f),teal);
                Cube(go.transform,"Right",new Vector3(1.35f,.9f,0),new Vector3(.15f,1.6f,1.8f),teal);
                bin.outlet=new GameObject("Sand outlet").transform;bin.outlet.SetParent(go.transform,false);bin.outlet.localPosition=Vector3.up*1.1f;
                var sign=new GameObject("Drop-off marker",typeof(TMPro.TextMeshPro));sign.transform.SetParent(go.transform,false);sign.transform.localPosition=new Vector3(0,2.5f,0);
                var text=sign.GetComponent<TMPro.TextMeshPro>();text.text="SAND DROP-OFF\nAUTO UNLOAD";text.fontSize=3;text.alignment=TMPro.TextAlignmentOptions.Center;text.color=new Color(.4f,1,.85f);text.rectTransform.sizeDelta=new Vector2(6,2);
            }
            vacuum.bins=bins.ToArray();
            var save=systems.AddComponent<SaveSystem>();save.surfaces=surfaces.ToArray();save.upgrades=upgrades;save.vacuum=vacuum;save.player=controller;
            var hud=systems.AddComponent<CityHUD>();hud.vacuum=vacuum;hud.save=save;
            PrefabUtility.SaveAsPrefabAsset(rig,Root+"/Prefabs/City First Person Player.prefab");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("City gameplay installed: "+surfaces.Count+" cleanable surfaces, "+meshes.Count+" unique atlases, "+bins.Count+" bins.");
        }
        static void Cube(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
        {var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;}
    }
}
