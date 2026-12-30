using System.Collections.Generic;
using UnityEngine;

namespace CanEmAll
{
    /// <summary>Reusable visual-only cans circulating inside an environment pipe.</summary>
    public sealed class FactoryPipeCanFlow : MonoBehaviour
    {
        public FactorySession session;
        public Vector3[] route;
        [Min(.05f)] public float speed = .8f;
        [Min(.3f)] public float spacing = .85f;
        public float spinSpeed = 42f;
        [Min(.1f)] public float canSizeMultiplier = 1.3f;
        public bool reverseFlow = true;
        readonly List<Vector3> samples = new List<Vector3>();
        readonly List<float> distances = new List<float>();
        readonly List<Transform> cans = new List<Transform>();
        readonly List<float> progress = new List<float>();
        readonly System.Random random = new System.Random(System.Guid.NewGuid().GetHashCode());
        int remainingInRun;
        bool clusteredRun;
        float untilNextCan;
        float MinimumGap => Mathf.Max(.5f, .22f * session.canPrefab.normalScale * canSizeMultiplier * 1.4f);
        float length, travel;
        public int VisualCount => cans.Count;
        public float Travel => travel;

        void Start()
        {
            if (!session || !session.canPrefab || route == null || route.Length < 2) return;
            AddSample(route[0]);
            for (int i = 1; i < route.Length - 1; i++)
            {
                var p = route[i];
                float trim = Mathf.Min(.18f, Vector3.Distance(route[i - 1], p) * .35f,
                    Vector3.Distance(route[i + 1], p) * .35f);
                var a = p + (route[i - 1] - p).normalized * trim;
                var b = p + (route[i + 1] - p).normalized * trim;
                AddSample(a);
                for (int j = 1; j <= 8; j++)
                {
                    float t = j / 8f;
                    AddSample(Vector3.Lerp(Vector3.Lerp(a, p, t), Vector3.Lerp(p, b, t), t));
                }
            }
            AddSample(route[route.Length - 1]);
            if (length < .01f) return;
            // Enough reusable visuals for the densest run; long gaps leave some inactive.
            int count = Mathf.CeilToInt(length / MinimumGap) + 2;
            for (int i = 0; i < count; i++)
            {
                // Copy only the prefab's renderers: no pickup scripts, physics or sale inventory.
                var root = new GameObject("Floating Can " + (i + 1)).transform;
                root.SetParent(transform, false);
                root.localScale = Vector3.one * session.canPrefab.normalScale * canSizeMultiplier;
                foreach (var source in session.canPrefab.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer = source.GetComponent<MeshRenderer>();
                    if (!renderer) continue;
                    var visual = new GameObject(source.name).transform;
                    visual.SetParent(root, false);
                    visual.localPosition = session.canPrefab.transform.InverseTransformPoint(source.transform.position);
                    visual.localRotation = Quaternion.Inverse(session.canPrefab.transform.rotation) * source.transform.rotation;
                    visual.localScale = source.transform.localScale;
                    visual.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                    visual.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                }
                if (session.canMeshes != null && session.canMeshes.Length > 0)
                    root.gameObject.AddComponent<FactoryCanSkin>().Apply(i % session.canMeshes.Length,
                        session.canMeshes[i % session.canMeshes.Length], session.canMaterial,
                        session.canMeshScale, session.canBottomY);
                cans.Add(root);
                progress.Add(-1);
                root.gameObject.SetActive(false);
            }
            // Start with a populated pipe, with an independent pattern for each route.
            for (float offset = RandomRange(0, spacing); offset < length; offset += NextGap())
                EmitCan(offset);
            untilNextCan = NextGap();
            UpdateVisuals();
        }

        float RandomRange(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        float NextGap()
        {
            if (remainingInRun == 0)
            {
                clusteredRun = random.NextDouble() < .6;
                remainingInRun = clusteredRun ? random.Next(2, 6) : random.Next(4, 10);
                return Mathf.Max(MinimumGap, spacing * RandomRange(2.4f, 4f));
            }
            remainingInRun--;
            return Mathf.Max(MinimumGap, spacing * (clusteredRun
                ? RandomRange(.65f, .9f) : RandomRange(.95f, 1.05f)));
        }

        void EmitCan(float offset)
        {
            if (offset >= length) return;
            for (int i = 0; i < cans.Count; i++)
            {
                if (progress[i] >= 0) continue;
                progress[i] = offset;
                cans[i].gameObject.SetActive(true);
                return;
            }
        }

        void AddSample(Vector3 point)
        {
            if (samples.Count > 0) length += Vector3.Distance(samples[samples.Count - 1], point);
            samples.Add(point);
            distances.Add(length);
        }

        void Update()
        {
            if (cans.Count == 0) return;
            travel = Mathf.Repeat(travel + (reverseFlow ? -speed : speed) * Time.deltaTime, length);
            float step = Mathf.Max(0, speed) * Time.deltaTime;
            for (int i = 0; i < cans.Count; i++)
            {
                if (progress[i] < 0) continue;
                progress[i] += step;
                if (progress[i] >= length)
                {
                    progress[i] = -1;
                    cans[i].gameObject.SetActive(false);
                }
            }
            untilNextCan -= step;
            while (untilNextCan <= 0)
            {
                EmitCan(-untilNextCan);
                untilNextCan += NextGap();
            }
            UpdateVisuals();
        }

        void UpdateVisuals()
        {
            for (int i = 0; i < cans.Count; i++)
            {
                if (progress[i] < 0) continue;
                float distance = reverseFlow ? length - progress[i] : progress[i];
                int segment = distances.BinarySearch(distance);
                if (segment < 0) segment = ~segment;
                segment = Mathf.Clamp(segment, 1, samples.Count - 1);
                float t = Mathf.InverseLerp(distances[segment - 1], distances[segment], distance);
                var direction = (samples[segment] - samples[segment - 1]).normalized;
                if (reverseFlow) direction = -direction;
                var can = cans[i];
                can.localPosition = Vector3.Lerp(samples[segment - 1], samples[segment], t);
                can.localRotation = Quaternion.FromToRotation(Vector3.up, direction)
                    * Quaternion.Euler(12f * Mathf.Sin(Time.time * 1.3f + i), Time.time * spinSpeed + i * 73f, 15f);
                // Fade scale at pipe mouths so recycling never visibly teleports a can.
                float fade = Mathf.SmoothStep(0, 1, Mathf.Min(distance, length - distance) / .25f);
                can.localScale = Vector3.one * (session.canPrefab.normalScale * canSizeMultiplier * fade);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (route == null) return;
            Gizmos.color = Color.cyan;
            for (int i = 1; i < route.Length; i++)
                Gizmos.DrawLine(transform.TransformPoint(route[i - 1]), transform.TransformPoint(route[i]));
        }
    }
}
