// Run with Unity Pipeline script eval --file Tools/ApplyFactoryUI.cs (editor only).
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using TMPro;
var art = "Assets/_Can Em All/Art/UI/";
AssetDatabase.Refresh();
var sheet = art + "SpriteSheets/FactoryUI.png";
var importer = (TextureImporter)AssetImporter.GetAtPath(sheet);
importer.textureType = TextureImporterType.Sprite;
importer.spriteImportMode = SpriteImportMode.Multiple;
importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
importer.textureCompression = TextureImporterCompression.Uncompressed;
importer.maxTextureSize = 2048;
var slices = Newtonsoft.Json.Linq.JArray.Parse(System.IO.File.ReadAllText(art+"SpriteSheets/FactoryUI.slices.json"));
importer.spritesheet = slices.Select(j => new SpriteMetaData { name=(string)j["name"], rect=new Rect((float)j["x"],2048-(float)j["y"]-(float)j["height"],(float)j["width"],(float)j["height"]), pivot=new Vector2(.5f,.5f), alignment=0, border=Vector4.one*(float)j["border"] }).ToArray();
importer.SaveAndReimport();
var sprites=AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().ToDictionary(s=>s.name);
var bgPath=art+"Backgrounds/FactoryMenu.png";
var bi=(TextureImporter)AssetImporter.GetAtPath(bgPath); bi.textureType=TextureImporterType.Sprite; bi.spriteImportMode=SpriteImportMode.Single; bi.mipmapEnabled=false; bi.maxTextureSize=2048; bi.SaveAndReimport();
var bgSprite=AssetDatabase.LoadAssetAtPath<Sprite>(bgPath);
Color navy=new Color32(17,45,48,255), cream=new Color32(245,230,190,255), gold=new Color32(246,175,56,255);
void Place(Transform tr, float ax,float ay,float x,float y,float w,float h) { var r=(RectTransform)tr; r.anchorMin=r.anchorMax=new Vector2(ax,ay); r.pivot=new Vector2(ax,ay); r.anchoredPosition=new Vector2(x,y); r.sizeDelta=new Vector2(w,h); r.localScale=Vector3.one; }
void Fill(Transform tr) { var r=(RectTransform)tr; r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one; r.offsetMin=r.offsetMax=Vector2.zero; r.localScale=Vector3.one; }
UnityEngine.UI.Image Skin(Transform tr,string key,bool raycast=false) { var im=tr.GetComponent<UnityEngine.UI.Image>(); if(!im) im=tr.gameObject.AddComponent<UnityEngine.UI.Image>(); im.sprite=sprites[key]; im.color=Color.white; im.type=im.sprite.border.sqrMagnitude>0?UnityEngine.UI.Image.Type.Sliced:UnityEngine.UI.Image.Type.Simple; im.raycastTarget=raycast; return im; }
Transform New(string name,Transform parent) {var found=parent.Find(name); if(found)return found; var g=new GameObject(name,typeof(RectTransform)); g.transform.SetParent(parent,false);return g.transform;}
void Icon(Transform parent,string key,float ax,float ay,float x,float y,float size,Color color) {var t=New("Factory "+key,parent);Place(t,ax,ay,x,y,size,size);Skin(t,key).color=color;}
TextMeshProUGUI Label(Transform parent,string name,string text,int size,Color color,float ax,float ay,float x,float y,float w,float h) {var t=New(name,parent);Place(t,ax,ay,x,y,w,h);var txt=t.GetComponent<TextMeshProUGUI>();if(!txt)txt=t.gameObject.AddComponent<TextMeshProUGUI>();txt.text=text;txt.fontSize=size;txt.fontStyle=FontStyles.Bold;txt.color=color;txt.alignment=TextAlignmentOptions.MidlineLeft;txt.raycastTarget=false;return txt;}
void Button(Transform t,string key){if(!t.GetComponent<UnityEngine.UI.Graphic>() || t.GetComponent<UnityEngine.UI.Image>())Skin(t,key,true);var b=t.GetComponent<UnityEngine.UI.Button>();if(b){b.transition=UnityEngine.UI.Selectable.Transition.ColorTint;var c=b.colors;c.normalColor=Color.white;c.highlightedColor=new Color(1,.93f,.74f);c.pressedColor=new Color(.65f,.8f,.7f);c.disabledColor=new Color(.5f,.55f,.5f,.65f);b.colors=c;}foreach(var txt in t.GetComponentsInChildren<UnityEngine.UI.Text>(true)){txt.color=navy;txt.fontStyle=FontStyle.Bold;}foreach(var txt in t.GetComponentsInChildren<TextMeshProUGUI>(true))txt.color=navy;}
var mainScene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/_Can Em All/Scenes/MainMenu.unity");
var menu=mainScene.GetRootGameObjects().First(g=>g.name=="Main Menu").transform;
var main=menu.Find("BG/Main Panel");
Fill(menu.Find("BG"));Fill(main);
var bg=menu.Find("BG").GetComponent<UnityEngine.UI.Image>();bg.sprite=bgSprite;bg.raycastTarget=false;
// Restyle existing controls without replacing components or persistent click events.
foreach(var r in mainScene.GetRootGameObjects()) {
 foreach(var t in r.GetComponentsInChildren<UnityEngine.UI.Text>(true)) {t.color=cream;t.raycastTarget=false;}
 foreach(var b in r.GetComponentsInChildren<UnityEngine.UI.Button>(true)) Button(b.transform,"ButtonCream");
 foreach(var i in r.GetComponentsInChildren<UnityEngine.UI.Image>(true)) {
  if(i.name=="Container"||i.name=="Container UI"||i.name=="Window"||i.name=="UI") Skin(i.transform,"CardDark");
  if(i.name=="Title Banner") Skin(i.transform,"ButtonGold");
 }
}
var m=menu.GetComponent<MainMenu>();if(!m)m=menu.GetComponentInChildren<MainMenu>(true);
foreach(var o in new[]{m.areaLeft,m.playButton,m.rvButton,m.cashContainer}){var a=o.GetComponent<Animator>();if(a)a.runtimeAnimatorController=null;}
var side=main.Find("ButtonBG");Place(side,0,0,0,0,480,720);Skin(side,"MenuSidebar");
var title=Label(side,"Factory Title","CAN 'EM\nALL",60,cream,0,1,46,-78,350,165);title.textWrappingMode=TextWrappingModes.NoWrap;title.fontStyle=FontStyles.Bold|FontStyles.Italic;title.outlineWidth=.16f;title.outlineColor=navy;
Label(side,"Factory Subtitle","THE FACTORY SHIFT",15,gold,0,1,52,-252,280,25);
var play=main.Find("PLAY");Place(play,0,1,52,-330,280,70);Button(play,"ButtonGold");
var pt=play.GetComponentInChildren<UnityEngine.UI.Text>(true);pt.text="PLAY";pt.resizeTextForBestFit=false;pt.fontSize=30;Fill(pt.transform);pt.alignment=TextAnchor.MiddleCenter;
foreach(var i in play.GetComponentsInChildren<UnityEngine.UI.Image>(true))if(i.transform!=play)i.gameObject.SetActive(false);
Icon(play,"IconPlay",0,.5f,20,0,28,navy);
var settings=side.Find("Setting");Place(settings,0,1,52,-416,280,58);Button(settings,"ButtonCream");foreach(var i in settings.GetComponentsInChildren<UnityEngine.UI.Image>(true))if(i.transform!=settings)i.gameObject.SetActive(false);
Icon(settings,"IconGear",0,.5f,17,0,30,navy);Label(settings,"Factory Label","SETTINGS",22,navy,.5f,.5f,25,0,175,45);
var rv=main.Find("RV Button");Place(rv,0,1,52,-490,280,58);Button(rv,"ButtonCream");foreach(var i in rv.GetComponentsInChildren<UnityEngine.UI.Image>(true))if(i.transform!=rv)i.gameObject.SetActive(false);
var rt=rv.GetComponentInChildren<UnityEngine.UI.Text>(true);rt.text="FREE CASH";rt.resizeTextForBestFit=false;rt.fontSize=21;Fill(rt.transform);rt.alignment=TextAnchor.MiddleCenter;Icon(rv,"IconGift",0,.5f,17,0,30,navy);
var discord=side.Find("Discord Btn");Place(discord,0,0,52,72,190,40);Button(discord,"ButtonDark");Label(discord,"Factory Label","COMMUNITY",14,cream,.5f,.5f,0,0,155,34);
Label(side,"Footer","CLOCK IN. CAN OUT.",13,cream,0,0,52,30,260,24);
var cash=main.Find("Cash");Place(cash,1,1,-36,-30,210,64);Skin(cash,"HudFrame");var ct=m.CashText;Place(ct.transform,.5f,.5f,15,0,140,40);ct.color=gold;ct.fontSize=25;ct.alignment=TextAnchor.MiddleCenter;
foreach(var i in cash.GetComponentsInChildren<UnityEngine.UI.Image>(true))if(i.transform!=cash)i.gameObject.SetActive(false);Icon(cash,"IconCan",0,.5f,-13,0,66,Color.white);
// Keep quality/settings/localization controls and their existing behavior.
var manager=mainScene.GetRootGameObjects().First(g=>g.name=="(GM)(Loading Screen)(Player Data)").transform;
var settingBg=manager.Find("Setting Panel/BG");Skin(settingBg,"CardDark");
foreach(var im in settingBg.GetComponentsInChildren<UnityEngine.UI.Image>(true)){
 if(im.name=="Icon") {var n=im.transform.parent.name;var key=n=="SoundBG"?"IconSound":n=="MusicBG"?"IconMusic":"IconGear";Skin(im.transform,key);}
 if(im.name=="Divider")Skin(im.transform,"White").color=new Color(.6f,.7f,.55f,.2f);
}
var loading=manager.Find("Loading BG Image");loading.GetComponent<UnityEngine.UI.Image>().sprite=bgSprite;
foreach(var n in new[]{"Cash Stack Right","Cash Stack Left","LOGO"}){var t=loading.Find(n);if(t)t.gameObject.SetActive(false);}
var loadingTitle=Label(loading,"Factory Loading Title","CAN 'EM ALL",64,cream,.5f,.5f,0,95,650,100);loadingTitle.alignment=TextAlignmentOptions.Center;
var lb=loading.Find("Loading Bar");if(lb){Skin(lb,"BarFrame");Place(lb,.5f,0,0,100,440,40);var f=lb.Find("Filler");if(f){var im=Skin(f,"BarFill");im.type=UnityEngine.UI.Image.Type.Filled;im.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;Fill(f);((RectTransform)f).offsetMin=new Vector2(12,9);((RectTransform)f).offsetMax=new Vector2(-12,-9);}}
var gameScene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/_Can Em All/Scenes/Can_Em_All.unity");
var hud=gameScene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<CanEmAll.FactoryHUD>(true)).First();
var controls=hud.controls.transform;
var top=controls.Find("Top Bar");Skin(top,"White").color=Color.clear;
Place(hud.money.transform,0,1,66,-28,180,50);hud.money.fontSize=27;hud.money.color=gold;hud.money.alignment=TextAlignmentOptions.Center;
var moneyFrame=New("Money Frame",top);Place(moneyFrame,0,1,35,-24,230,58);Skin(moneyFrame,"HudFrame");moneyFrame.SetAsFirstSibling();Icon(moneyFrame,"IconCan",0,.5f,-16,0,66,Color.white);
Place(hud.timer.transform,1,1,-38,-30,245,43);hud.timer.fontSize=19;hud.timer.alignment=TextAlignmentOptions.Center;
var timerFrame=New("Timer Frame",top);Place(timerFrame,1,1,-26,-24,280,58);Skin(timerFrame,"HudFrame");timerFrame.SetAsFirstSibling();Icon(timerFrame,"IconSun",1,.5f,16,0,62,Color.white);
var ft=top.Find("Factory Title");if(ft)ft.gameObject.SetActive(false);
Place(hud.objective.transform,.5f,1,0,-91,800,24);hud.objective.fontSize=16;hud.objective.color=cream;
Place(hud.stats.transform,.5f,1,0,-119,620,22);hud.stats.fontSize=13;hud.stats.color=new Color(.85f,.89f,.8f,.85f);
var sb=controls.Find("Stamina Back");Place(sb,0,0,35,24,230,34);Skin(sb,"BarFrame");Skin(hud.stamina.transform,"BarFill");hud.stamina.type=UnityEngine.UI.Image.Type.Filled;hud.stamina.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;Fill(hud.stamina.transform);hud.stamina.rectTransform.offsetMin=new Vector2(18,9);hud.stamina.rectTransform.offsetMax=new Vector2(-16,-9);Icon(sb,"IconBolt",0,.5f,-13,0,38,cream);
var sl=controls.Find("Stamina Label");if(sl)sl.gameObject.SetActive(false);
foreach(var b in controls.GetComponentsInChildren<UnityEngine.UI.Button>(true)){Skin(b.transform,"ActionRing",true);foreach(var txt in b.GetComponentsInChildren<TextMeshProUGUI>(true)){txt.color=cream;txt.fontSize=14;txt.fontStyle=FontStyles.Bold;}}
var joy=controls.Find("Move Joystick");if(joy){Skin(joy,"JoystickBase",true).color=new Color(1,1,1,.5f);Skin(joy.Find("Knob"),"JoystickKnob").color=new Color(1,1,1,.8f);}
Skin(hud.upgradePanel.transform,"White").color=new Color(.025f,.14f,.11f,.97f);
foreach(var b in hud.upgradePanel.GetComponentsInChildren<UnityEngine.UI.Button>(true)){Button(b.transform,b.name=="Next Shift"?"ButtonGold":"PanelCream");foreach(var txt in b.GetComponentsInChildren<TextMeshProUGUI>(true)){txt.color=navy;txt.fontSize=18;}}
foreach(var sc in new[]{mainScene,gameScene}){EditorSceneManager.MarkSceneDirty(sc);EditorSceneManager.SaveScene(sc);}
return "Imported 31 slices; styled main menu, settings, loading, factory HUD and upgrade screen; saved both scenes.";


