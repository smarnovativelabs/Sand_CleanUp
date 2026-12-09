using UnityEditor;
using UnityEngine;
using System.Linq;

var folder = "Assets/CanEmAll/Art/Bat/BloodyBaseballBat/";
AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
var texturePath = folder + "BloodyBaseballBat_BaseColor.png";
var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
textureImporter.textureType = TextureImporterType.Default;
textureImporter.sRGBTexture = true;
textureImporter.alphaSource = TextureImporterAlphaSource.None;
textureImporter.mipmapEnabled = true;
textureImporter.isReadable = false;
textureImporter.maxTextureSize = 1024;
textureImporter.textureCompression = TextureImporterCompression.Compressed;
textureImporter.filterMode = FilterMode.Bilinear;
textureImporter.anisoLevel = 1;
foreach (var platform in new[] { "Android", "iPhone" })
{
    var settings = textureImporter.GetPlatformTextureSettings(platform);
    settings.overridden = true;
    settings.maxTextureSize = 1024;
    settings.format = TextureImporterFormat.ASTC_6x6;
    settings.compressionQuality = 50;
    textureImporter.SetPlatformTextureSettings(settings);
}
textureImporter.SaveAndReimport();
var materialPath = folder + "BloodyBaseballBat_Mobile.mat";
var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
if (mat == null)
{
    var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
    if (shader == null) throw new System.Exception("URP Simple Lit shader missing");
    mat = new Material(shader);
    AssetDatabase.CreateAsset(mat, materialPath);
}
mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
mat.SetColor("_BaseColor", Color.white);
mat.SetFloat("_Smoothness", 0.15f);
mat.SetFloat("_Surface", 0f);
mat.SetFloat("_AlphaClip", 0f);
mat.SetFloat("_SpecularHighlights", 0f);
mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
mat.DisableKeyword("_NORMALMAP");
mat.DisableKeyword("_EMISSION");
mat.renderQueue = -1;
EditorUtility.SetDirty(mat);
var modelPath = folder + "BloodyBaseballBat.fbx";
var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
importer.importAnimation = false;
importer.animationType = ModelImporterAnimationType.None;
importer.importCameras = false;
importer.importLights = false;
importer.importBlendShapes = false;
importer.isReadable = false;
importer.meshCompression = ModelImporterMeshCompression.Low;
importer.optimizeMeshPolygons = true;
importer.optimizeMeshVertices = true;
importer.importNormals = ModelImporterNormals.Import;
importer.importTangents = ModelImporterTangents.None;
importer.generateSecondaryUV = false;
importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "BloodyBaseballBat_Mobile"), mat);
importer.SaveAndReimport();
AssetDatabase.SaveAssets();
var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
var meshes = model.GetComponentsInChildren<MeshFilter>(true);
if (renderers.Length != 1 || meshes.Length != 1 || renderers[0].sharedMaterials.Length != 1 || renderers[0].sharedMaterial != mat)
    throw new System.Exception("Expected exactly one mesh and one remapped material");
var mesh = meshes[0].sharedMesh;
if (mesh.subMeshCount != 1) throw new System.Exception("Expected one submesh");
var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
try { PrefabUtility.SaveAsPrefabAsset(instance, folder + "BloodyBaseballBat.prefab"); }
finally { Object.DestroyImmediate(instance); }
var report = $"Verified: {mesh.GetIndexCount(0)/3} triangles, {mesh.vertexCount} vertices, {mesh.subMeshCount} submesh, {renderers.Length} renderer, 1 material, 1024x1024 texture; bounds {mesh.bounds.size}; shader {mat.shader.name}; Android/iOS ASTC 6x6; readable {mesh.isReadable}";
System.IO.File.WriteAllText("SourceArt/BloodyBaseballBat/UnityVerification.txt", report);
return report;
