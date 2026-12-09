using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEditor.Rendering.Universal;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Editor-only migration and repeatable audit. Does not execute automatically.
public static class URPMigration
{
    const string ReportDir = "Imports/URPBackup/20260910-162237";
    static IEnumerable<Material> Materials() => AssetDatabase.FindAssets("t:Material", new[] { "Assets" })
        .Select(AssetDatabase.GUIDToAssetPath).Distinct().SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Material>();
    static void Write(string name, object data)
    {
        Directory.CreateDirectory(ReportDir);
        File.WriteAllText(Path.Combine(ReportDir, name + ".json"), JsonConvert.SerializeObject(data, Formatting.Indented));
    }

    [MenuItem("Tools/Crime World/Rendering/Convert Remaining Materials to URP")]
    public static void ConvertMaterials()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
        var changes = new List<object>();
        foreach (var m in Materials())
        {
            var path = AssetDatabase.GetAssetPath(m);
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
            var old = m.shader ? m.shader.name : "Missing";
            bool standard = old == "Standard" || old == "Standard (Specular setup)";
            bool particle = old.Contains("Particles/");
            bool car = path.EndsWith("/Skyline_Body.mat") && old != "RCC Car Body Shader URP";
            if (!standard && !particle && !car) continue;
            if (old.StartsWith("Universal Render Pipeline/")) continue;
            var before = EditorJsonUtility.ToJson(m);
            var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            var scale = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
            var offset = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;
            var color = m.HasProperty("_TintColor") ? m.GetColor("_TintColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            if (car)
            {
                m.shader = Shader.Find("RCC Car Body Shader URP") ?? throw new InvalidOperationException("Import RCC URP shader package first.");
            }
            else if (standard)
            {
                new StandardUpgrader(old).Upgrade(m, MaterialUpgrader.UpgradeFlags.None);
                m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset); m.SetColor("_BaseColor", color);
                ValidateShaderGUI(m, "LitShader");
            }
            else
            {
                // Legacy particles use texture and vertex colour. Keep their transparent/additive blend.
                m.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                m.shaderKeywords = Array.Empty<string>();
                m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset); m.SetColor("_BaseColor", color);
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", old.Contains("Additive") ? 2 : 0);
                m.SetFloat("_Cull", 0); m.SetFloat("_ZWrite", 0);
                m.SetFloat("_ColorMode", 0);
                ValidateShaderGUI(m, "ParticlesUnlitShader");
            }
            EditorUtility.SetDirty(m);
            changes.Add(new { path, oldShader = old, newShader = m.shader.name, source = before,
                baseMapPreserved = car || m.GetTexture("_BaseMap") == tex,
                tintPreserved = car || m.GetColor("_BaseColor") == color,
                uvPreserved = car || (m.GetTextureScale("_BaseMap") == scale && m.GetTextureOffset("_BaseMap") == offset) });
        }
        AssetDatabase.SaveAssets();
        if (changes.Count > 0)
            Write(File.Exists(Path.Combine(ReportDir, "MaterialConversion.json"))
                ? "MaterialConversion-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") : "MaterialConversion", changes);
        Debug.Log("URP material conversion: " + changes.Count + " materials converted.");
    }

    static void ValidateShaderGUI(Material material, string name)
    {
        var type = typeof(StandardUpgrader).Assembly.GetType("UnityEditor.Rendering.Universal.ShaderGUI." + name, true);
        ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(material);
    }

    public static void RestoreShadowMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/RealisticCarControllerV4/Materials/Neons/Shadow.mat");
        if (m.shader && m.shader.name != "Hidden/InternalErrorShader") return;
        Write("ShadowMaterialSource", new { source = EditorJsonUtility.ToJson(m) });
        // RCC ships the blob texture under a new GUID; the old material points to a missing one.
        m.shader = Shader.Find("Universal Render Pipeline/Unlit");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RealisticCarControllerV4/Textures/VehicleShadow.png"));
        m.SetColor("_BaseColor", new Color(0, 0, 0, 0.5019608f));
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
        ValidateShaderGUI(m, "UnlitShader");
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Crime World/Rendering/Enable RCC URP Support")]
    public static void ConfigureRCC()
    {
        foreach (var target in new[] { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS })
        {
            var symbols = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            foreach (var symbol in new[] { "RCC_URP", "RCC_RP" }) if (!symbols.Contains(symbol)) symbols.Add(symbol);
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
        }
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }))
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
            if (renderer.rendererFeatures.OfType<DecalRendererFeature>().Any()) continue;
            var feature = ScriptableObject.CreateInstance<DecalRendererFeature>();
            feature.name = "RCC Decals";
            AssetDatabase.AddObjectToAsset(feature, renderer);
            var so = new SerializedObject(feature);
            // Screen-space decals avoid the depth-normal prepass on mobile tile-based GPUs.
            so.FindProperty("m_Settings.technique").intValue = 2;
            so.FindProperty("m_Settings.maxDrawDistance").floatValue = 50;
            so.ApplyModifiedPropertiesWithoutUndo();
            renderer.rendererFeatures.Add(feature);
            renderer.SetDirty(); EditorUtility.SetDirty(renderer);
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Crime World/Rendering/Audit URP Project")]
    public static void Audit()
    {
        var materials = Materials().Where(m => !AssetDatabase.GetAssetPath(m).EndsWith(".shadergraph"))
            .Select(m => new { path = AssetDatabase.GetAssetPath(m), name = m.name, shader = m.shader ? m.shader.name : "MISSING",
                supported = m.shader && m.shader.isSupported, errors = m.shader ? ShaderUtil.GetShaderMessages(m.shader).Where(x => x.severity.ToString() == "Error").Select(x => x.message).ToArray() : new[] { "Missing shader" } }).ToArray();
        var qualities = Enumerable.Range(0, QualitySettings.names.Length).Select(i => new { name = QualitySettings.names[i], pipeline = AssetDatabase.GetAssetPath(QualitySettings.GetRenderPipelineAssetAt(i)) }).ToArray();
        var renderers = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }).Select(g => {
            var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(g));
            var so = new SerializedObject(a); var list = so.FindProperty("m_RendererDataList");
            return new { path = AssetDatabase.GetAssetPath(a), defaultRenderer = so.FindProperty("m_DefaultRendererIndex").intValue,
                renderers = Enumerable.Range(0, list.arraySize).Select(i => AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(i).objectReferenceValue)).ToArray(),
                a.renderScale, a.msaaSampleCount, a.shadowDistance, a.supportsHDR, a.useSRPBatcher };
        }).ToArray();
        Write("URPVerification", new { graphics = AssetDatabase.GetAssetPath(GraphicsSettings.defaultRenderPipeline), qualities, renderers, materials });
        Debug.Log("URP audit written: " + materials.Length + " materials.");
    }

    public static void AuditScenes()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        if (Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Save scene changes before the scene audit.");
        var rows = new List<object>();
        try
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path);
                var components = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Component>(true)).Where(c => c).ToArray();
                rows.Add(new { path, lightmapCount = LightmapSettings.lightmaps.Length, lightingData = AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset),
                    lights = components.OfType<Light>().Select(l => new { l.name, mode = l.lightmapBakeType.ToString(), l.intensity }).ToArray(),
                    probes = components.OfType<ReflectionProbe>().Select(p => new { p.name, mode = p.mode.ToString(), texture = AssetDatabase.GetAssetPath(p.bakedTexture) }).ToArray(),
                    postProcessing = components.Where(c => c is Volume || c.GetType().Name.Contains("PostProcess")).Select(c => c.GetType().FullName).ToArray(),
                    missingMaterials = components.OfType<Renderer>().SelectMany(r => r.sharedMaterials).Count(m => !m || !m.shader || m.shader.name == "Hidden/InternalErrorShader") });
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        Write("SceneAudit", rows);
    }
}
