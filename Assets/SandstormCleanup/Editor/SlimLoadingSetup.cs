using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;

namespace SandstormCleanup.Editor
{
    public static class SlimLoadingSetup
    {
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Edit mode required");
            foreach(var image in Resources.FindObjectsOfTypeAll<Image>())
            {
                if(!image.gameObject.scene.IsValid()||image.name!="Loading Bar")continue;
                Undo.RecordObject(image,"Refine loading bar");
                var rt=image.rectTransform;
                rt.anchorMin=rt.anchorMax=new Vector2(.5f,0);
                rt.pivot=new Vector2(.5f,.5f);
                rt.anchoredPosition=new Vector2(0,145);
                rt.sizeDelta=new Vector2(600,36);
                image.sprite=Frame();image.overrideSprite=image.sprite;
                image.type=Image.Type.Sliced;image.preserveAspect=false;image.color=Color.white;
                image.raycastTarget=false;
                var fill=image.transform.Find("Filler").GetComponent<Image>();
                Undo.RecordObject(fill,"Round loading fill");
                fill.sprite=null;fill.overrideSprite=null;fill.color=Color.white;
                fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;
                fill.raycastTarget=false;
                fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;
                fill.rectTransform.offsetMin=new Vector2(5,5);fill.rectTransform.offsetMax=new Vector2(-5,-5);
                if(!fill.GetComponent<RoundedLoadingFill>())Undo.AddComponent<RoundedLoadingFill>(fill.gameObject);
                var label=image.transform.parent.Find("Loading");
                if(label)
                {
                    Undo.RecordObject(label.GetComponent<Image>(),"Remove loading badge");
                    label.GetComponent<Image>().enabled=false;
                    var lr=(RectTransform)label;
                    lr.anchorMin=lr.anchorMax=new Vector2(.5f,0);lr.pivot=new Vector2(.5f,.5f);
                    lr.sizeDelta=new Vector2(600,44);lr.anchoredPosition=new Vector2(0,101);
                    foreach(var text in label.GetComponentsInChildren<Text>(true))
                    {
                        text.alignment=TextAnchor.MiddleCenter;text.fontSize=24;text.resizeTextForBestFit=false;
                        text.color=new Color32(255,244,219,255);
                        text.rectTransform.anchorMin=Vector2.zero;text.rectTransform.anchorMax=Vector2.one;
                        text.rectTransform.offsetMin=Vector2.zero;text.rectTransform.offsetMax=Vector2.zero;
                        foreach(var outline in text.GetComponents<UnityEngine.UI.Outline>())outline.effectDistance=new Vector2(1,-1);
                    }
                }
                EditorSceneManager.MarkSceneDirty(image.gameObject.scene);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.SaveOpenScenes();
        }
        static Sprite Frame()
        {
            const string path="Assets/SandstormCleanup/Art/UI/Slim Loading Frame.asset";
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);if(sprite)return sprite;
            var texture=new Texture2D(96,96,TextureFormat.RGBA32,false);
            texture.name="Rounded brass and teal frame";texture.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<96;y++)for(int x=0;x<96;x++)
            {
                var p=new Vector2(x-47.5f,y-47.5f);
                var q=new Vector2(Mathf.Abs(p.x)-16,Mathf.Abs(p.y)-16);
                float distance=new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0)-30;
                Color color=distance>-.5f?new Color32(114,78,37,255):distance>-5?Color.Lerp(new Color32(187,130,55,255),new Color32(248,213,139,255),y/95f):new Color32(18,57,58,255);
                color.a=Mathf.Clamp01(.5f-distance);texture.SetPixel(x,y,color);
            }
            texture.Apply();AssetDatabase.CreateAsset(texture,"Assets/SandstormCleanup/Art/UI/Slim Loading Frame Texture.asset");
            sprite=Sprite.Create(texture,new Rect(0,0,96,96),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(46,46,46,46));
            AssetDatabase.CreateAsset(sprite,path);return sprite;
        }
    }
}
