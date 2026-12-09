// Packs every remaining scene UI Sprite reference (including button/toggle states) into a secondary sheet.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Collections.Generic;
var art="Assets/_Can Em All/Art/UI/";
var main=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var game=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/_Can Em All/Scenes/Can_Em_All.unity");
if(!game.isLoaded)game=EditorSceneManager.OpenScene("Assets/_Can Em All/Scenes/Can_Em_All.unity",OpenSceneMode.Additive);
var scenes=new[]{main,game};
var white=AssetDatabase.LoadAllAssetsAtPath(art+"SpriteSheets/FactoryUI.png").OfType<Sprite>().First(s=>s.name=="White");
var bg=AssetDatabase.LoadAssetAtPath<Sprite>(art+"Backgrounds/FactoryMenu.png");
var components=scenes.SelectMany(s=>s.GetRootGameObjects()).SelectMany(g=>g.GetComponentsInChildren<Component>(true)).Where(c=>c).ToList();
var prefabPaths=components.OfType<LevelSelectScreen>().Where(l=>l.cardPrefab).Select(l=>AssetDatabase.GetAssetPath(l.cardPrefab)).Distinct().ToArray();
var prefabRoots=prefabPaths.Select(p=>PrefabUtility.LoadPrefabContents(p)).ToArray();
components.AddRange(prefabRoots.SelectMany(g=>g.GetComponentsInChildren<Component>(true)).Where(c=>c));
foreach(var im in components.OfType<UnityEngine.UI.Image>()){
 if(!im.sprite)im.sprite=white;
 if(im.sprite.name=="Level Select BG")im.sprite=bg;
}
var originals=new List<Sprite>();
foreach(var c in components){var so=new SerializedObject(c);var p=so.GetIterator();while(p.Next(true)){if(p.propertyType!=SerializedPropertyType.ObjectReference)continue;var sp=p.objectReferenceValue as Sprite;if(!sp)continue;var path=AssetDatabase.GetAssetPath(sp);if(path.Contains("/SpriteSheets/")||path.Contains("/Backgrounds/"))continue;if(!originals.Contains(sp))originals.Add(sp);}}
var textures=new List<Texture2D>();
foreach(var s in originals){
 var rt=RenderTexture.GetTemporary(s.texture.width,s.texture.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);Graphics.Blit(s.texture,rt);var old=RenderTexture.active;RenderTexture.active=rt;
 var t=new Texture2D((int)s.rect.width,(int)s.rect.height,TextureFormat.RGBA32,false);t.ReadPixels(s.rect,0,0);t.Apply();RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);textures.Add(t);
}
if(originals.Count>0){
 var atlas=new Texture2D(4096,4096,TextureFormat.RGBA32,false);var rects=atlas.PackTextures(textures.ToArray(),8,4096,false);
 var path=art+"SpriteSheets/FactoryUI_Support.png";System.IO.File.WriteAllBytes(path,atlas.EncodeToPNG());AssetDatabase.ImportAsset(path);
 var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Multiple;ti.mipmapEnabled=false;ti.alphaIsTransparency=true;ti.maxTextureSize=4096;ti.textureCompression=TextureImporterCompression.Uncompressed;
 ti.spritesheet=originals.Select((s,i)=>new SpriteMetaData{name="Support_"+i.ToString("000")+"_"+s.name,rect=new Rect(Mathf.Round(rects[i].x*atlas.width),Mathf.Round(rects[i].y*atlas.height),Mathf.Round(rects[i].width*atlas.width),Mathf.Round(rects[i].height*atlas.height)),pivot=s.pivot/s.rect.size,alignment=9,border=s.border*(rects[i].width*atlas.width/s.rect.width)}).ToArray();ti.SaveAndReimport();
 var packed=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s=>s.name);
 foreach(var c in components){var so=new SerializedObject(c);var p=so.GetIterator();bool dirty=false;while(p.Next(true)){if(p.propertyType!=SerializedPropertyType.ObjectReference)continue;var sp=p.objectReferenceValue as Sprite;if(!sp)continue;int i=originals.IndexOf(sp);if(i<0)continue;p.objectReferenceValue=packed["Support_"+i.ToString("000")+"_"+sp.name];dirty=true;}if(dirty)so.ApplyModifiedPropertiesWithoutUndo();}
 System.IO.File.WriteAllLines("Documentation/UIDesign/support-sprites.txt",originals.Select((s,i)=>"Support_"+i.ToString("000")+"_"+s.name+" <- "+AssetDatabase.GetAssetPath(s)));
 foreach(var t in textures)Object.DestroyImmediate(t);Object.DestroyImmediate(atlas);
}
for(int i=0;i<prefabRoots.Length;i++){PrefabUtility.SaveAsPrefabAsset(prefabRoots[i],prefabPaths[i]);PrefabUtility.UnloadPrefabContents(prefabRoots[i]);}
foreach(var s in scenes){EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);}EditorSceneManager.CloseScene(game,true);
return new{packed=originals.Count,prefabs=prefabPaths};


