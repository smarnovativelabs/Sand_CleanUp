using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace CanEmAll.Editor
{
    public static class FactoryBatSetup
    {
        const string Folder="Assets/CanEmAll/Art/Bat";
        const string SuppliedModel=Folder+"/BloodyBaseballBat/BloodyBaseballBat.prefab";
        [MenuItem("Can Em All/Polish/Use supplied bat model")]
        public static string UseSuppliedModel()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit Mode");
            var bat=UnityEngine.Object.FindFirstObjectByType<FactoryBat>();
            if(!bat || bat.gameObject.scene.path!="Assets/Scenes/Can_Em_All.unity")throw new InvalidOperationException("Open Can_Em_All with bat installed");
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(SuppliedModel);
            if(!source)throw new InvalidOperationException("Supplied bat prefab not found");
            var bounds=source.GetComponentsInChildren<Renderer>().First().bounds;
            foreach(var renderer in source.GetComponentsInChildren<Renderer>())bounds.Encapsulate(renderer.bounds);
            var targetSize=new Vector3(.12f,1.105f,.12f);
            var scale=new Vector3(targetSize.x/bounds.size.x,targetSize.y/bounds.size.y,targetSize.z/bounds.size.z);
            for(int i=bat.visual.childCount-1;i>=0;i--)Undo.DestroyObjectImmediate(bat.visual.GetChild(i).gameObject);
            var model=(GameObject)PrefabUtility.InstantiatePrefab(source);model.name="Supplied Bloody Baseball Bat";model.transform.SetParent(bat.visual,false);
            model.transform.localScale=scale;model.transform.localPosition=new Vector3(0,.4125f,0)-Vector3.Scale(bounds.center,scale);
            foreach(var renderer in model.GetComponentsInChildren<Renderer>()){renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;}
            foreach(var collider in model.GetComponentsInChildren<Collider>())collider.enabled=false;
            bat.visual.name="Bloody Bat Viewmodel";
            PrefabUtility.SaveAsPrefabAsset(bat.visual.gameObject,"Assets/CanEmAll/Prefabs/WoodenBat.prefab");
            EditorSceneManager.MarkSceneDirty(bat.gameObject.scene);EditorSceneManager.SaveScene(bat.gameObject.scene);AssetDatabase.SaveAssets();
            return "Supplied bat fitted to previous dimensions: "+Vector3.Scale(targetSize,bat.visual.localScale);
        }
        static Mesh Lathe(string name,float[] y,float[] radius)
        {
            var mesh=new Mesh{name=name};var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();int sides=24;
            for(int ring=0;ring<y.Length;ring++)for(int side=0;side<=sides;side++){float a=side*Mathf.PI*2/sides;vertices.Add(new Vector3(Mathf.Cos(a)*radius[ring],y[ring],Mathf.Sin(a)*radius[ring]));uv.Add(new Vector2((float)side/sides,(y[ring]+.15f)/1.15f));}
            for(int ring=0;ring<y.Length-1;ring++)for(int side=0;side<sides;side++){int a=ring*(sides+1)+side,b=a+sides+1;triangles.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Material Mat(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.25f);return mat;
        }
        static void Part(Transform parent,Mesh mesh,Material material)
        {
            string path=Folder+"/"+mesh.name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing){UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;}else AssetDatabase.CreateAsset(mesh,path);
            var go=new GameObject(mesh.name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        }
        [MenuItem("Can Em All/Polish/Install Bat")]
        public static string Install()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(Application.isPlaying||scene.path!="Assets/Scenes/Can_Em_All.unity")throw new InvalidOperationException("Open Can_Em_All in Edit Mode");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/CanEmAll/Art","Bat");
            var player=UnityEngine.Object.FindFirstObjectByType<FactoryPlayer>();var hud=UnityEngine.Object.FindFirstObjectByType<FactoryHUD>();var bat=player.GetComponent<FactoryBat>()??player.gameObject.AddComponent<FactoryBat>();bat.player=player;player.bat=bat;
            bat.rightWrist=player.hands.GetComponentsInChildren<Transform>().First(t=>t.name=="RArmHand");
            if(!bat.visual)
            {
                var root=new GameObject("Wooden Bat Viewmodel");root.transform.SetParent(player.hands.transform,false);root.transform.localScale=new Vector3(.6f,.72f,.6f);bat.visual=root.transform;
                var wood=Mat("Warm Ash Wood",new Color(.64f,.4f,.18f));
                Part(root.transform,Lathe("Wooden Bat",new[]{-.14f,-.135f,-.12f,-.105f,.13f,.28f,.48f,.68f,.85f,.94f,.965f},new[]{0f,.035f,.035f,.022f,.022f,.029f,.043f,.057f,.06f,.052f,0f}),wood);
                var tape=Mat("Dark Grip Tape",new Color(.028f,.032f,.035f));
                Part(root.transform,Lathe("Grip Wrap",new[]{-.105f,-.1f,.125f,.13f},new[]{.023f,.024f,.024f,.023f}),tape);
                for(int i=0;i<9;i++)
                {
                    var ring=new GameObject("Grip seam "+i);ring.transform.SetParent(root.transform,false);ring.transform.localPosition=Vector3.up*(-.09f+i*.025f);
                    Part(ring.transform,Lathe("Tape Seam",new[]{-.0015f,.0015f},new[]{.0248f,.0248f}),Mat("Tape Edge",new Color(.065f,.069f,.07f)));
                }
                // Fine lengthwise grain, generated once as a small mobile-friendly texture.
                var texture=new Texture2D(128,256,TextureFormat.RGBA32,false);
                for(int y=0;y<256;y++)for(int x=0;x<128;x++){float grain=.85f+.15f*Mathf.PerlinNoise(x*.22f,y*.012f);texture.SetPixel(x,y,new Color(grain,grain,grain,1));}
                texture.Apply();string texturePath=Folder+"/AshGrain.png";System.IO.File.WriteAllBytes(texturePath,texture.EncodeToPNG());AssetDatabase.ImportAsset(texturePath);wood.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                PrefabUtility.SaveAsPrefabAsset(root,"Assets/CanEmAll/Prefabs/WoodenBat.prefab");
            }
            if(!bat.equipButton)
            {
                var button=UnityEngine.Object.Instantiate(hud.rotate,hud.controls.transform);button.name="Bat Toggle";button.gameObject.SetActive(true);button.onClick=new UnityEngine.UI.Button.ButtonClickedEvent();
                var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=Vector2.zero;rect.anchoredPosition=new Vector2(385,130);rect.sizeDelta=new Vector2(86,86);
                bat.equipButton=button;bat.equipLabel=button.GetComponentInChildren<TMPro.TextMeshProUGUI>();bat.equipLabel.text="BAT";
                UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,bat.Toggle);
            }
            EditorUtility.SetDirty(player);EditorUtility.SetDirty(bat);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            if(AssetDatabase.LoadAssetAtPath<GameObject>(SuppliedModel))return UseSuppliedModel();
            return "Wooden bat, grip and mobile equipment toggle installed";
        }
    }
}

