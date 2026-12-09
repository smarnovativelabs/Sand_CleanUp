// Palette-only update: preserve layouts, callbacks, sprite IDs and background assets.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
var path="Assets/_Can Em All/Art/UI/SpriteSheets/FactoryUI.png";
AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
var imp=(TextureImporter)AssetImporter.GetAtPath(path);
var iso=new SerializedObject(imp);var arr=iso.FindProperty("m_SpriteSheet.m_Sprites");
for(int n=0;n<2;n++){
 string name=n==0?"ToggleOn":"ToggleOff";bool exists=false;
 for(int j=0;j<arr.arraySize;j++)if(arr.GetArrayElementAtIndex(j).FindPropertyRelative("m_Name").stringValue==name)exists=true;
 if(exists)continue;
 int index=arr.arraySize;arr.InsertArrayElementAtIndex(index);var e=arr.GetArrayElementAtIndex(index);
 e.FindPropertyRelative("m_Name").stringValue=name;
 e.FindPropertyRelative("m_Rect").rectValue=new Rect(n==0?16:240,884,180,64);
 e.FindPropertyRelative("m_Border").vector4Value=Vector4.zero;
 e.FindPropertyRelative("m_Pivot").vector2Value=new Vector2(.5f,.5f);
 e.FindPropertyRelative("m_InternalID").longValue=213100001+n;
 e.FindPropertyRelative("m_SpriteID").stringValue=GUID.Generate().ToString();
}
iso.ApplyModifiedPropertiesWithoutUndo();imp.SaveAndReimport();
var sprites=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s=>s.name);
var cream=new Color32(240,241,238,255);var ink=new Color32(36,32,55,255);var teal=new Color32(22,195,190,255);
Color Remap(Color c){
 var old=new[]{new Color32(245,230,190,255),new Color32(17,45,48,255),new Color32(246,175,56,255)};
 var next=new Color[]{cream,ink,teal};
 for(int i=0;i<old.Length;i++){Color o=old[i];if(Mathf.Abs(c.r-o.r)+Mathf.Abs(c.g-o.g)+Mathf.Abs(c.b-o.b)<.035f){var result=next[i];result.a=c.a;return result;}}
 return c;
}
var original=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var main=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/_Can Em All/Scenes/MainMenu.unity");
bool addedMain=!main.isLoaded;if(addedMain)main=EditorSceneManager.OpenScene("Assets/_Can Em All/Scenes/MainMenu.unity",OpenSceneMode.Additive);
var game=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/_Can Em All/Scenes/Can_Em_All.unity");
bool addedGame=!game.isLoaded;if(addedGame)game=EditorSceneManager.OpenScene("Assets/_Can Em All/Scenes/Can_Em_All.unity",OpenSceneMode.Additive);
foreach(var scene in new[]{main,game})foreach(var root in scene.GetRootGameObjects()){
 foreach(var g in root.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))g.color=Remap(g.color);
 foreach(var b in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)){var c=b.colors;c.highlightedColor=new Color(.85f,1,1,1);c.pressedColor=new Color(.65f,.8f,.93f,1);c.disabledColor=new Color(.72f,.7f,.8f,.85f);b.colors=c;}
 foreach(var t in root.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))t.outlineColor=Remap(t.outlineColor);
}
var manager=main.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<GameManager>(true)).First();
// Existing arrays use index zero for off and index one for on (see GameManager counters).
manager.soundBtnSprites=new[]{sprites["ToggleOff"],sprites["ToggleOn"]};
manager.musicBtnSprites=new[]{sprites["ToggleOff"],sprites["ToggleOn"]};
manager.soundBtn.sprite=sprites["ToggleOn"];manager.musicBtn.sprite=sprites["ToggleOn"];
var settings=manager.transform.Find("Setting Panel");settings.GetComponent<UnityEngine.UI.Image>().color=new Color(.045f,.025f,.09f,.9f);
var slider=settings.GetComponentInChildren<UnityEngine.UI.Slider>(true);
if(slider){var bg=slider.transform.Find("Background");if(bg){var i=bg.GetComponent<UnityEngine.UI.Image>();i.sprite=sprites["BarFrame"];i.type=UnityEngine.UI.Image.Type.Sliced;i.color=Color.white;}if(slider.fillRect){var i=slider.fillRect.GetComponent<UnityEngine.UI.Image>();i.sprite=sprites["BarFill"];i.color=Color.white;}}
foreach(var arrow in settings.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(i=>i.name=="Arrow")){arrow.sprite=sprites["IconPlay"];arrow.color=ink;arrow.rectTransform.localEulerAngles=new Vector3(0,0,-90);}
var hud=game.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<CanEmAll.FactoryHUD>(true)).First();
hud.upgradePanel.GetComponent<UnityEngine.UI.Image>().color=new Color32(43,30,63,255);
hud.objective.color=cream;hud.stats.color=new Color(.82f,.8f,.9f,.85f);
foreach(var scene in new[]{main,game}){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
if(addedMain)EditorSceneManager.CloseScene(main,true);if(addedGame)EditorSceneManager.CloseScene(game,true);
return new{sprites=sprites.Count,palette="purple #804BC2 / turquoise #16C3BE / off-white #F0F1EE / ink #242037"};


