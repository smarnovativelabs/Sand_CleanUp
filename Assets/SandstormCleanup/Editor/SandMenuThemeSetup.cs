using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace SandstormCleanup.Editor
{
    public static class SandMenuThemeSetup
    {
        const string Folder = "Assets/SandstormCleanup/Art/UI/";
        static Sprite[] sprites;
        static void Set(Image image, int index, bool preserve = true)
        {
            Undo.RecordObject(image, "Sand menu theme");
            image.sprite = sprites[index]; image.overrideSprite = sprites[index];
            image.type = Image.Type.Simple; image.color = Color.white;
            image.preserveAspect = preserve;
            EditorUtility.SetDirty(image);
        }
        static void Hide(Transform root, string name)
        {
            var t = root.Find(name);
            if (t) { Undo.RecordObject(t.gameObject, "Hide old icon"); t.gameObject.SetActive(false); }
        }
        public static void Apply()
        {
            if (EditorApplication.isPlaying || !GameObject.Find("Main Menu"))
                throw new System.InvalidOperationException("Open MainMenu in edit mode before applying its theme.");
            string path = Folder + "Sand Menu Controls.png";
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true; importer.isReadable = true;
            importer.mipmapEnabled = false; importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var pixels = texture.GetPixels32();
            string[] names = { "Sand Play", "Sand Secondary", "Sand Counter", "Sand Settings", "Sand Exit", "Sand Add", "Sand Coin", "Sand Discord", "Sand Ad" };
            sprites = new Sprite[9];
            for (int index = 0; index < 9; index++)
            {
                int x0 = (index % 3) * texture.width / 3, x1 = (index % 3 + 1) * texture.width / 3;
                int y0 = (2 - index / 3) * texture.height / 3, y1 = (3 - index / 3) * texture.height / 3;
                int minX=x1, minY=y1, maxX=x0, maxY=y0;
                for(int y=y0; y<y1; y++) for(int x=x0; x<x1; x++)
                    if(pixels[y*texture.width+x].a>100) { minX=Mathf.Min(minX,x); minY=Mathf.Min(minY,y); maxX=Mathf.Max(maxX,x); maxY=Mathf.Max(maxY,y); }
                string assetPath = Folder + names[index] + ".asset";
                sprites[index] = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (!sprites[index])
                {
                    sprites[index] = Sprite.Create(texture, new Rect(minX,minY,maxX-minX+1,maxY-minY+1), new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                    sprites[index].name=names[index]; AssetDatabase.CreateAsset(sprites[index],assetPath);
                }
            }
            var menu=GameObject.Find("Main Menu");
            foreach(var i in menu.GetComponentsInChildren<Image>(true))
            {
                string n=i.name;
                if(n=="PLAY") { Set(i,0); Hide(i.transform,"Play Icon"); }
                else if(n=="Setting") { Set(i,3); Hide(i.transform,"Settings Icon"); i.rectTransform.sizeDelta=new Vector2(102,102); i.rectTransform.anchoredPosition=new Vector2(-70,-70); }
                else if(n=="Quit Button") { Set(i,4); Hide(i.transform,"Exit Icon"); i.rectTransform.sizeDelta=new Vector2(102,102); i.rectTransform.anchoredPosition=new Vector2(70,-70); }
                else if(n=="Discord Btn") { Set(i,1); i.rectTransform.sizeDelta=new Vector2(378,140); }
                else if(n=="Discord Icon") Set(i,7,true);
                else if(n=="Cash") { Set(i,2); i.rectTransform.sizeDelta=new Vector2(266.63f,78); }
                else if(n=="Coin Icon") Set(i,6,true);
                else if(n=="RV Button" && i.transform.parent.name=="Cash")
                {
                    Set(i,5);
                    i.rectTransform.sizeDelta=new Vector2(48,48);
                    i.rectTransform.anchoredPosition=new Vector2(-12,10);
                }
                else if(n=="Ad Tag")
                {
                    Set(i,8);
                    var roundAd=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"Round AD Badge.png");
                    if(roundAd){i.sprite=roundAd;i.overrideSprite=roundAd;}
                    i.rectTransform.anchorMin=i.rectTransform.anchorMax=new Vector2(.5f,0);
                    i.rectTransform.pivot=new Vector2(.5f,1);
                    i.rectTransform.anchoredPosition=new Vector2(0,-3);
                    i.rectTransform.sizeDelta=new Vector2(30,30);
                    i.raycastTarget=false;
                    foreach(var t in i.GetComponentsInChildren<TMP_Text>(true))t.gameObject.SetActive(false);
                }
            }
            foreach(var text in menu.GetComponentsInChildren<TMP_Text>(true))
                if(text.name=="Factory Label" && text.transform.parent.name=="Discord Btn") text.color=new Color32(255,239,199,255);
            foreach(var i in Resources.FindObjectsOfTypeAll<Image>())
            {
                if(!i.gameObject.scene.IsValid())continue;
                var root=i.transform;
                bool loading=false;
                while(root){if(root.name=="Loading BG Image")loading=true;root=root.parent;}
                if(!loading)continue;
                if(i.name=="Loading Bar")
                {
                    Set(i,2); i.rectTransform.sizeDelta=new Vector2(710,207);
                    var fill=i.transform.Find("Filler").GetComponent<Image>();
                    Undo.RecordObject(fill,"Sand loading fill");
                    fill.sprite=CreateFill(); fill.overrideSprite=fill.sprite;
                    fill.color=Color.white; fill.type=Image.Type.Filled;
                    fill.fillMethod=Image.FillMethod.Horizontal; fill.fillOrigin=0;
                    fill.rectTransform.anchorMin=Vector2.zero; fill.rectTransform.anchorMax=Vector2.one;
                    fill.rectTransform.offsetMin=new Vector2(52,58); fill.rectTransform.offsetMax=new Vector2(-52,-47);
                }
                else if(i.name=="Loading") { Set(i,1); i.rectTransform.sizeDelta=new Vector2(265,103); }
                else if(i.name=="Discord Button") Set(i,1);
                else if(i.name=="Game Tips") i.color=new Color(.04f,.17f,.17f,.8f);
            }
            foreach(var t in Resources.FindObjectsOfTypeAll<Text>())
                if(t.gameObject.scene.IsValid()&&t.transform.parent.name=="Loading") t.color=new Color32(255,239,199,255);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(menu.scene);
            EditorSceneManager.SaveOpenScenes();
            SlimLoadingSetup.Apply();
        }
        static Sprite CreateFill()
        {
            string path=Folder+"Sand Loading Fill.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Sprite>(path); if(existing)return existing;
            var texture=new Texture2D(256,32,TextureFormat.RGBA32,false);
            texture.name="Golden sand progress";
            for(int y=0;y<32;y++)for(int x=0;x<256;x++)
            {
                float highlight=Mathf.Sin(y/31f*Mathf.PI);
                var color=Color.Lerp(new Color32(191,113,36,255),new Color32(255,215,116,255),highlight);
                if((x+y)%23==0)color=Color.Lerp(color,Color.white,.14f);
                texture.SetPixel(x,y,color);
            }
            texture.Apply(); AssetDatabase.CreateAsset(texture,Folder+"Sand Loading Texture.asset");
            var sprite=Sprite.Create(texture,new Rect(0,0,256,32),new Vector2(.5f,.5f),100);
            AssetDatabase.CreateAsset(sprite,path);return sprite;
        }
    }
}
