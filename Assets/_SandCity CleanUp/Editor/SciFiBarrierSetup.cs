using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CanEmAll.Editor
{
    /// <summary>
    /// Builds the waist-high sci-fi energy barrier along the hazard-stripe edge between the dark
    /// machine floor and the white floor where the three intake pads sit (Can_Em_All scene).
    /// Menu:  Can Em All/Build Sci-Fi Barrier
    /// CLI:   Unity.exe -batchmode -quit -projectPath "D:\GitProjects\Can_Em_All"
    ///          -executeMethod CanEmAll.Editor.SciFiBarrierSetup.BuildFromCLI -logFile -
    /// Re-running replaces the previous barrier.
    /// </summary>
    public static class SciFiBarrierSetup
    {
        const string Root = "Assets/_Can Em All/";
        const string ScenePath = Root + "Scenes/Can_Em_All.unity";
        const string ShaderName = "Can Em All/SciFi Barrier";
        const string BarrierName = "SciFi Barrier";

        // Hazard-stripe trim strip of the dark floor runs Z 8.29 .. 9.23 at Y 0.06 (from Can_Em_All_Env.fbx).
        const float LineZ = 8.76f;
        const float FloorY = 0.06f;
        const float Height = 1.05f;      // top of the field
        const float BaseHeight = 0.16f;
        const float MaxPostSpacing = 2.4f;

        // One continuous barrier along the whole hazard strip, wall to wall (walkable floor on this line spans X -20.8 .. 8.55).
        // The player walks through it (blocker layer ignores the Player layers); creatures and items are stopped
        // by the collider, and walking creatures by a carving NavMeshObstacle.
        static readonly Vector2[] Segments =
        {
            new Vector2(-21.00f, 8.62f), // full span, no gaps
        };

        static readonly string[] PassThroughLayers = { "Player", "Player Clip", "LeanCollider" };

        static Material fieldMat, frameMat, glowMat, stripMat;
        static int barrierLayer;

        [MenuItem("Can Em All/Build Sci-Fi Barrier")]
        public static void BuildMenu()
        {
            string result = Build();
            Debug.Log("[SciFiBarrier] " + result);
        }

        // For: Unity.exe -batchmode -quit -projectPath <path> -executeMethod CanEmAll.Editor.SciFiBarrierSetup.BuildFromCLI
        public static void BuildFromCLI()
        {
            string result = Build();
            Debug.Log("[SciFiBarrier] " + result);
        }

        public static string Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return "Cancelled.";
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            CreateMaterials();
            barrierLayer = EnsureBarrierLayer();

            Transform parent = null;
            foreach (var r in scene.GetRootGameObjects())
                if (r.name == "Game_Env") { parent = r.transform; break; }

            // Remove an old build
            foreach (var r in scene.GetRootGameObjects())
            {
                var old = r.name == BarrierName ? r.transform : r.transform.Find(BarrierName);
                if (old) Object.DestroyImmediate(old.gameObject);
            }

            var root = new GameObject(BarrierName);
            if (parent) root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(0, FloorY, LineZ);

            for (int i = 0; i < Segments.Length; i++)
                BuildSegment(root.transform, i, Segments[i].x, Segments[i].y);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return $"Built {Segments.Length} barrier segment(s) at Z {LineZ} under {(parent ? "Game_Env" : "scene root")}.";
        }

        static void BuildSegment(Transform root, int index, float x0, float x1)
        {
            float length = x1 - x0;
            float cx = (x0 + x1) * 0.5f;
            var seg = new GameObject("Segment " + (index + 1)).transform;
            seg.SetParent(root, false);
            seg.localPosition = new Vector3(cx, 0, 0);

            // Base rail + blue/white checker strip
            Box("Base", seg, new Vector3(0, BaseHeight * 0.5f, 0), new Vector3(length, BaseHeight, 0.22f), frameMat, true);
            var strip = Box("Base Light Strip", seg, new Vector3(0, BaseHeight - 0.045f, 0), new Vector3(length - 0.02f, 0.05f, 0.232f), stripMat, false);
            var mpb = new MaterialPropertyBlock();
            var st = new Vector4(Mathf.Max(1, Mathf.Round(length / 0.1f)), 1, 0, 0);
            mpb.SetVector("_BaseMap_ST", st);
            strip.GetComponent<Renderer>().SetPropertyBlock(mpb);

            // Energy field
            float fieldH = Height - BaseHeight;
            var field = GameObject.CreatePrimitive(PrimitiveType.Quad);
            field.name = "Energy Field";
            Object.DestroyImmediate(field.GetComponent<Collider>());
            field.transform.SetParent(seg, false);
            field.transform.localPosition = new Vector3(0, BaseHeight + fieldH * 0.5f, 0);
            field.transform.localScale = new Vector3(length - 0.06f, fieldH, 1);
            var fr = field.GetComponent<MeshRenderer>();
            fr.sharedMaterial = fieldMat;
            fr.shadowCastingMode = ShadowCastingMode.Off;
            fr.receiveShadows = false;
            fr.lightProbeUsage = LightProbeUsage.Off;
            fr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // Thin glowing top rail
            Box("Top Glow", seg, new Vector3(0, Height + 0.012f, 0), new Vector3(length, 0.025f, 0.04f), glowMat, false);

            // Posts
            int spans = Mathf.Max(1, Mathf.CeilToInt(length / MaxPostSpacing));
            for (int p = 0; p <= spans; p++)
            {
                float x = -length * 0.5f + length * p / spans;
                var post = new GameObject("Post " + (p + 1)).transform;
                post.SetParent(seg, false);
                post.localPosition = new Vector3(x, 0, 0);
                float ph = Height + 0.1f;
                Box("Body", post, new Vector3(0, ph * 0.5f, 0), new Vector3(0.11f, ph, 0.17f), frameMat, true);
                Box("Cap", post, new Vector3(0, ph + 0.012f, 0), new Vector3(0.13f, 0.025f, 0.19f), frameMat, true);
                Box("Light Front", post, new Vector3(0, ph * 0.55f, -0.087f), new Vector3(0.025f, ph * 0.55f, 0.006f), glowMat, false);
                Box("Light Back", post, new Vector3(0, ph * 0.55f, 0.087f), new Vector3(0.025f, ph * 0.55f, 0.006f), glowMat, false);
            }

            // Blocker: collides with creatures/items, not with the player
            var blocker = new GameObject("Creature Blocker");
            blocker.transform.SetParent(seg, false);
            blocker.layer = barrierLayer;
            var col = blocker.AddComponent<BoxCollider>();
            col.center = new Vector3(0, (Height + 0.6f) * 0.5f, 0);
            col.size = new Vector3(length, Height + 0.6f, 0.3f);
            var obstacle = blocker.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center = col.center;
            obstacle.size = new Vector3(length, Height + 0.6f, 0.4f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool shadows)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            return g;
        }

        // ---------- Layer ----------
        static int EnsureBarrierLayer()
        {
            int layer = LayerMask.NameToLayer(CanEmAll.FactoryBarrierLayer.Name);
            if (layer < 0)
            {
                var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
                var layers = tagManager.FindProperty("layers");
                for (int i = 22; i < 32 && layer < 0; i++)
                {
                    var p = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(p.stringValue)) { p.stringValue = CanEmAll.FactoryBarrierLayer.Name; layer = i; }
                }
                if (layer < 0) throw new System.Exception("No free user layer for " + CanEmAll.FactoryBarrierLayer.Name);
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            foreach (var name in PassThroughLayers)
            {
                int other = LayerMask.NameToLayer(name);
                if (other >= 0) Physics.IgnoreLayerCollision(layer, other, true);
            }
            var dynamics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset");
            if (dynamics.Length > 0) EditorUtility.SetDirty(dynamics[0]);
            AssetDatabase.SaveAssets();
            return layer;
        }

        // ---------- Assets ----------
        static void CreateMaterials()
        {
            string matDir = Root + "Art/Materials/";
            EnsureFolder(Root + "Art", "Materials");

            var shader = Shader.Find(ShaderName);
            if (!shader) throw new System.Exception("Shader '" + ShaderName + "' not found. Put SciFiBarrier.shader in Assets/_Can Em All/Shaders/.");
            fieldMat = LoadOrCreate(matDir + "SciFiBarrier_Field.mat", shader);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            frameMat = LoadOrCreate(matDir + "SciFiBarrier_Frame.mat", lit);
            frameMat.SetColor("_BaseColor", new Color(0.11f, 0.13f, 0.18f));
            frameMat.SetFloat("_Metallic", 0.75f);
            frameMat.SetFloat("_Smoothness", 0.55f);

            glowMat = LoadOrCreate(matDir + "SciFiBarrier_Glow.mat", lit);
            glowMat.SetColor("_BaseColor", new Color(0.75f, 0.92f, 1f));
            Emissive(glowMat, new Color(0.45f, 0.85f, 1f) * 3.5f, null);

            var checker = CheckerTexture(Root + "Art/Textures/SciFiBarrier_Checker.png");
            stripMat = LoadOrCreate(matDir + "SciFiBarrier_BaseStrip.mat", lit);
            stripMat.SetTexture("_BaseMap", checker);
            stripMat.SetColor("_BaseColor", Color.white);
            stripMat.SetFloat("_Smoothness", 0.6f);
            Emissive(stripMat, Color.white * 1.6f, checker);

            foreach (var m in new[] { fieldMat, frameMat, glowMat, stripMat }) EditorUtility.SetDirty(m);
        }

        static void Emissive(Material m, Color c, Texture tex)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
            if (tex) m.SetTexture("_EmissionMap", tex);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        static Material LoadOrCreate(string path, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            return m;
        }

        static Texture2D CheckerTexture(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            EnsureFolder(Root + "Art", "Textures");
            var blue = new Color32(40, 110, 255, 255);
            var white = new Color32(235, 245, 255, 255);
            var t = new Texture2D(32, 16, TextureFormat.RGBA32, false);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 32; x++)
                    t.SetPixel(x, y, x < 16 ? blue : white);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
        }
    }
}
