using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CanEmAll.EditorTools
{
    /// <summary>
    /// Bakes the per-vertex region data used by the CanEmAll/Creature Wounds overlay into a copy of each creature mesh
    /// and wires the copies + wound material into the creature prefabs. Re-run after a creature FBX changes.
    /// Regions come from the rig's skin weights (Head / Spine), so they follow each model exactly.
    /// </summary>
    public static class FactoryCreatureWoundBake
    {
        const string PrefabFolder = "Assets/_Can Em All/Prefabs/Can Em All/";
        const string FbxFolder = "Assets/_Can Em All/Art/Creatures/";
        const string OutputFolder = "Assets/_Can Em All/Art/Creatures/Wounds";
        const string MaterialPath = "Assets/_Can Em All/Art/Materials/Creature Wounds.mat";
        static readonly string[] Creatures = { "Orange", "Blue", "Pink", "Red", "Creepy" };

        [MenuItem("Can Em All/Bake Creature Wound Masks")]
        public static void BakeAll()
        {
            var material = WoundMaterial();
            if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/_Can Em All/Art/Creatures", "Wounds");
            foreach (var name in Creatures) BakeCreature(name, material);
            AssetDatabase.SaveAssets();
        }

        static Material WoundMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material) return material;
            material = new Material(Shader.Find("CanEmAll/Creature Wounds")) { name = "Creature Wounds", enableInstancing = true };
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        static void BakeCreature(string name, Material material)
        {
            string prefabPath = PrefabFolder + name + "Creature.prefab";
            var source = AssetDatabase.LoadAllAssetsAtPath(FbxFolder + name + "_Creature.fbx").OfType<Mesh>().FirstOrDefault();
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!source || !skin) { Debug.LogWarning("Wound bake skipped " + name); return; }
                string outPath = OutputFolder + "/" + name + " Creature Wounds Mesh.asset";
                var baked = AssetDatabase.LoadAssetAtPath<Mesh>(outPath);
                if (!baked)
                {
                    baked = Object.Instantiate(source);
                    AssetDatabase.CreateAsset(baked, outPath);
                }
                else EditorUtility.CopySerialized(source, baked);
                baked.name = name + " Creature Wounds Mesh"; // must match the asset file name
                var anchors = WriteRegions(baked, skin);
                EditorUtility.SetDirty(baked);

                skin.sharedMesh = baked;
                var creature = root.GetComponent<FactoryCreature>();
                if (creature) { creature.woundMaterial = material; creature.woundAnchors = anchors; }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log("Baked creature wounds: " + name);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Writes per-vertex wound data and returns the wound anchors (rest space / mesh height).</summary>
        static Vector3[] WriteRegions(Mesh mesh, SkinnedMeshRenderer skin)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var weights = mesh.boneWeights;
            var bind = mesh.bindposes;
            var boneNames = skin.bones.Select(b => b ? b.name : "").ToArray();
            int Bone(string n) => System.Array.IndexOf(boneNames, n);
            Vector3 BonePos(string n) { int i = Bone(n); return i >= 0 ? (Vector3)bind[i].inverse.GetColumn(3) : Vector3.zero; }

            int head = Bone("Head"), spine = Bone("Spine");
            var eyeBones = new HashSet<int>(boneNames.Select((n, i) => (n, i)).Where(x => x.n.StartsWith("Eye") || x.n.StartsWith("Blink")).Select(x => x.i));
            float Weight(BoneWeight w, System.Func<int, bool> match) =>
                (match(w.boneIndex0) ? w.weight0 : 0) + (match(w.boneIndex1) ? w.weight1 : 0) + (match(w.boneIndex2) ? w.weight2 : 0) + (match(w.boneIndex3) ? w.weight3 : 0);

            Vector3 up = (BonePos("Head") - BonePos("Pelvis")).normalized;
            Vector3 eyes = (BonePos("Eye.L") + BonePos("Eye.R")) * .5f;
            Vector3 forward = Vector3.ProjectOnPlane(eyes - BonePos("Head"), up).normalized;
            if (forward.sqrMagnitude < .5f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(up, forward);

            var isHead = new bool[vertices.Length];
            var isSpine = new bool[vertices.Length];
            // Cross-eye geometry can be weighted to Head rather than the eye bones.
            // Keep all geometry affected by Dead_Eyes free of the wound overlay.
            var deadEyeVertices = new bool[vertices.Length];
            int deadEyes = mesh.GetBlendShapeIndex("Dead_Eyes");
            if (deadEyes >= 0)
            {
                var deltas = new Vector3[vertices.Length];
                for (int frame = 0; frame < mesh.GetBlendShapeFrameCount(deadEyes); frame++)
                {
                    mesh.GetBlendShapeFrameVertices(deadEyes, frame, deltas, null, null);
                    for (int i = 0; i < deltas.Length; i++)
                        deadEyeVertices[i] |= deltas[i].sqrMagnitude > 1e-12f;
                }
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                if (deadEyeVertices[i]) continue;
                var w = weights[i];
                float eye = Weight(w, eyeBones.Contains);
                isHead[i] = Weight(w, b => b == head) + eye > .5f && eye < .5f; // eyeballs never turn to bone
                isSpine[i] = Weight(w, b => b == spine) > .5f;
            }

            var headPoints = Enumerable.Range(0, vertices.Length).Where(i => isHead[i]).Select(i => vertices[i]).ToList();
            var spinePoints = Enumerable.Range(0, vertices.Length).Where(i => isSpine[i]).Select(i => vertices[i]).ToList();
            Vector3 headCentre = Centroid(headPoints), spineCentre = Centroid(spinePoints);
            float headRadius = Percentile(headPoints.Select(p => (p - headCentre).magnitude), .85f);
            float chestRadius = Percentile(spinePoints.Select(p => (p - spineCentre).magnitude), .85f);
            float height = Mathf.Max(.001f, mesh.bounds.size.y);

            // Surface points where a new wound can start (one per hit, never the same one twice).
            var skullPoints = headPoints.Where(p => (p - headCentre).magnitude < 1.08f * headRadius).ToList();
            Vector3 Extreme(List<Vector3> points, Vector3 centre, System.Func<Vector3, float> score) =>
                points.Count == 0 ? centre : points.OrderByDescending(p => score(p - centre)).First();
            float Off(Vector3 d, Vector3 axis) => Mathf.Abs(Vector3.Dot(d, axis));
            var anchors = new[]
            {
                Extreme(skullPoints, headCentre, d => -Vector3.Dot(d, forward) - .5f * Off(d, up)),                       // head back
                Extreme(skullPoints, headCentre, d => -Vector3.Dot(d, right) - .5f * Off(d, up) - .3f * Off(d, forward)), // head left
                Extreme(skullPoints, headCentre, d => Vector3.Dot(d, right) - .5f * Off(d, up) - .3f * Off(d, forward)),  // head right
                Extreme(skullPoints, headCentre, d => Vector3.Dot(d, up) - .4f * Off(d, forward) - .4f * Off(d, right)),  // head top
                Extreme(spinePoints, spineCentre, d => -Vector3.Dot(d, forward) - .4f * Off(d, up)),                      // torso back
                Extreme(spinePoints, spineCentre, d => -Vector3.Dot(d, right) - .4f * Off(d, up)),                        // torso left
                Extreme(spinePoints, spineCentre, d => Vector3.Dot(d, right) - .4f * Off(d, up)),                         // torso right
                Extreme(skullPoints, headCentre, d => Vector3.Dot(d, forward) + .3f * Vector3.Dot(d, up)),                // forehead
            }.Select(p => p / height).ToArray();

            // Skull detail: dark sockets around each eyeball and a nasal hole below them (reference skull).
            var eyeCentres = new[] { BonePos("Eye.L"), BonePos("Eye.R") };
            int eyeL = Bone("Eye.L"), eyeR = Bone("Eye.R");
            float eyeRadius = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                var w = weights[i];
                if (Weight(w, b => b == eyeL) > .5f) eyeRadius = Mathf.Max(eyeRadius, (vertices[i] - eyeCentres[0]).magnitude);
                if (Weight(w, b => b == eyeR) > .5f) eyeRadius = Mathf.Max(eyeRadius, (vertices[i] - eyeCentres[1]).magnitude);
            }
            if (eyeRadius < .001f) eyeRadius = .15f * headRadius;
            Vector3 nose = eyes - up * (1.45f * eyeRadius);

            var region = new List<Vector4>(vertices.Length);
            var rest = new List<Vector4>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i];
                // Spikes, horns and ears stick out past the skull and keep their skin.
                bool skull = isHead[i] && (p - headCentre).magnitude < 1.08f * headRadius;
                // x: 1 = skull, 2 = torso (ribs / sternum in front, ribs / vertebrae behind), 0 = keeps its skin.
                var offset = p - spineCentre;
                region.Add(new Vector4(skull ? 1 : isSpine[i] ? 2 : 0,
                    Vector3.Dot(offset, up) / Mathf.Max(.001f, chestRadius),
                    Vector3.Dot(offset, right) / Mathf.Max(.001f, chestRadius), 0));
                // < 1 inside a socket (eyes measured in 3D from the eyeball centre, nose on the face plane).
                float socket = 9;
                if (skull)
                {
                    foreach (var e in eyeCentres) socket = Mathf.Min(socket, (p - e).magnitude / (1.4f * eyeRadius));
                    if (Vector3.Dot(normals[i], forward) > .4f)
                    {
                        var flat = Vector3.ProjectOnPlane(p - nose, forward);
                        // Inverted-teardrop nose: wider at the bottom.
                        float across = Vector3.Dot(flat, right), along = Vector3.Dot(flat, up);
                        float width = .42f * eyeRadius * Mathf.Lerp(1.15f, .55f, Mathf.InverseLerp(-.5f * eyeRadius, .5f * eyeRadius, along));
                        socket = Mathf.Min(socket, Mathf.Sqrt(across * across / (width * width) + along * along / (.55f * eyeRadius * .55f * eyeRadius)));
                    }
                }
                rest.Add(new Vector4(p.x / height, p.y / height, p.z / height, socket));
            }
            mesh.SetUVs(2, region);
            mesh.SetUVs(3, rest);
            return anchors;
        }

        static Vector3 Centroid(List<Vector3> points)
        {
            if (points.Count == 0) return Vector3.zero;
            var sum = Vector3.zero; foreach (var p in points) sum += p; return sum / points.Count;
        }

        static float Percentile(IEnumerable<float> values, float q)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return sorted.Count == 0 ? 1 : Mathf.Max(.001f, sorted[Mathf.Clamp(Mathf.RoundToInt(q * (sorted.Count - 1)), 0, sorted.Count - 1)]);
        }
    }
}
