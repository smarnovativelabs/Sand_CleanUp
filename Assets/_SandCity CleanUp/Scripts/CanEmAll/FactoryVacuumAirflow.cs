using UnityEngine;
using UnityEngine.Rendering;

namespace CanEmAll
{
    /// <summary>Short, broken wind crescents travelling into the nozzle.</summary>
    public sealed class FactoryVacuumAirflow : MonoBehaviour
    {
        const int StreakCount = 20, Samples = 36;
        readonly LineRenderer[] streaks = new LineRenderer[StreakCount];
        Transform nozzle, view;
        float clock, releaseAt = -10;
        public int VisibleStreaks { get; private set; }
        public Color Tint { get; set; } = Color.white;
        public void Initialize(Transform muzzle, Transform camera, Material material)
        {
            nozzle = muzzle; view = camera;
            for (int i = 0; i < StreakCount; i++)
            {
                var go = new GameObject("Air crescent " + i);
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = material; line.useWorldSpace = true;
                line.positionCount = Samples; line.textureMode = LineTextureMode.Stretch;
                line.alignment = LineAlignment.View; line.numCornerVertices = 2;
                line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
                line.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.25f, .65f), new Keyframe(.55f, 1), new Keyframe(.85f, .35f), new Keyframe(1, 0));
                line.enabled = false; streaks[i] = line;
            }
        }
        public void Eject() { releaseAt = Time.time; }
        public void Present(bool suction)
        {
            if (!nozzle || !view) return;
            clock += Time.deltaTime;
            float shotAge = Time.time - releaseAt;
            bool puff = !suction && shotAge < .23f;
            VisibleStreaks = 0;
            Vector3 axis = view.forward, right = view.right, up = view.up;
            // Fixed short air funnel: upgrades extend collection reach, not the visual beam.
            float length = .75f;
            if (Physics.Raycast(nozzle.position, axis, out var hit, length, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore))
                length = Mathf.Max(.03f, hit.distance - .03f);
            for (int i = 0; i < StreakCount; i++)
            {
                var line = streaks[i];
                bool active = suction || (puff && i < 5);
                line.enabled = active;
                if (!active) continue;
                VisibleStreaks++;
                // Eight paired ribbons: a broad white crescent and its fine trailing edge.
                // Their evenly staggered lifetimes keep the nozzle collar dense without a solid coil.
                bool ribbon = i < 16;
                int group = ribbon ? i / 2 : i;
                bool fine = ribbon && (i % 2 == 1);
                float seed = Mathf.Repeat(group * .6180339f, 1);
                float age = suction ? Mathf.Repeat(clock / .68f + (ribbon ? group / 8f : seed), 1) : Mathf.Clamp01(shotAge / .23f);
                float distance = suction ? length * (1 - age) : length * age * .65f;
                // The collar must stay outside the 7cm muzzle rim; previously it disappeared inside it.
                float radius = suction ? Mathf.Lerp(.19f, .095f, age) : Mathf.Lerp(.095f, .20f, age);
                if (fine) radius *= 1.07f;
                float angle = group * 2.39996f + clock * 5.5f + (fine ? .15f : 0);
                float arc = ribbon ? Mathf.Lerp(2.8f, 4.7f, seed) : 1.1f;
                float opacity = Mathf.SmoothStep(0, 1, age / .1f) * Mathf.SmoothStep(0, 1, (1 - age) / .08f);
                line.startColor = line.endColor = new Color(Tint.r, Tint.g, Tint.b, Tint.a * opacity * (ribbon ? .98f : .65f));
                line.widthMultiplier = ribbon ? Mathf.Lerp(.012f, .03f, age) * (fine ? .38f : 1) : .012f;
                for (int j = 0; j < Samples; j++)
                {
                    float t = j / (float)(Samples - 1);
                    float theta = angle + arc * (t - .5f);
                    float curlRadius = radius * Mathf.Lerp(.9f, 1, t);
                    // Each particle is only a crescent, with a small axial curl, never a continuous spring.
                    float along = Mathf.Clamp(distance + (t - .5f) * .17f, .025f, length);
                    line.SetPosition(j, nozzle.position + axis * along + (right * Mathf.Cos(theta) + up * Mathf.Sin(theta)) * curlRadius);
                }
            }
        }
        public void Clear()
        {
            releaseAt = -10; VisibleStreaks = 0;
            foreach (var line in streaks) if (line) line.enabled = false;
        }
        void OnDisable() => Clear();
    }
}
