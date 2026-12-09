using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
var art="Assets/_Can Em All/Art/UI/";
var sprites=AssetDatabase.LoadAllAssetsAtPath(art+"SpriteSheets/FactoryUI.png").OfType<Sprite>().ToDictionary(s=>s.name);
var cream=new Color32(245,230,190,255);var navy=new Color32(17,45,48,255);
var gm=Object.FindFirstObjectByType<GameManager>();
gm.loadingImages=new[]{AssetDatabase.LoadAssetAtPath<Sprite>(art+"Backgrounds/FactoryMenu.png")};
var settings=gm.transform.Find("Setting Panel");
settings.GetComponent<UnityEngine.UI.Image>().sprite=sprites["White"];settings.GetComponent<UnityEngine.UI.Image>().color=new Color(.015f,.065f,.05f,.9f);
var bg=settings.Find("BG");
foreach(var t in bg.GetComponentsInChildren<UnityEngine.UI.Text>(true)){
 var parent=t.transform.parent;
 bool onButton=parent.GetComponent<UnityEngine.UI.Button>() || parent.GetComponent<UnityEngine.UI.Dropdown>() || parent.name=="Title Banner";
 t.color=onButton?navy:cream;
 foreach(var sh in t.GetComponents<UnityEngine.UI.Shadow>())sh.enabled=false;
}
foreach(var d in bg.GetComponentsInChildren<UnityEngine.UI.Dropdown>(true)){
 var im=d.GetComponent<UnityEngine.UI.Image>();im.sprite=sprites["ButtonCream"];im.type=UnityEngine.UI.Image.Type.Sliced;im.color=Color.white;
 if(d.captionText)d.captionText.color=navy;
}
var close=bg.Find("Close Button");close.GetComponent<UnityEngine.UI.Image>().sprite=sprites["ButtonDark"];
var ci=close.Find("Image").GetComponent<UnityEngine.UI.Image>();ci.sprite=sprites["IconClose"];ci.color=cream;
var menu=Object.FindFirstObjectByType<MainMenu>();
foreach(var n in new[]{"PLAY","RV Button"}){
 var tr=menu.transform.Find("BG/Main Panel/"+n);var t=tr.GetComponentInChildren<UnityEngine.UI.Text>(true);
 t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontStyle=FontStyle.Bold;t.resizeTextForBestFit=false;t.fontSize=n=="PLAY"?26:20;
 foreach(var sh in t.GetComponents<UnityEngine.UI.Shadow>())sh.enabled=false;
}
// Re-enable decorative icons after the generic child-image pass.
foreach(var im in menu.GetComponentsInChildren<UnityEngine.UI.Image>(true))if(im.name.StartsWith("Factory Icon"))im.gameObject.SetActive(true);
EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);EditorSceneManager.SaveScene(menu.gameObject.scene);AssetDatabase.SaveAssets();
return "Readable settings, consistent labels and separate loading background assigned.";
