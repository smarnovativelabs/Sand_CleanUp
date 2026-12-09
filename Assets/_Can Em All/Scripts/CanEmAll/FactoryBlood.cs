using UnityEngine;

namespace CanEmAll
{
    /// <summary>
    /// Reference-style hit gore: a dark splatter decal on the floor where a creature is struck, a short spray of
    /// droplets, and a pool that spreads under a knocked-out creature where it lands. Splat textures are generated
    /// once at runtime, decals are pooled (oldest is reused) and everything is self-created on first use.
    /// </summary>
    public sealed class FactoryBlood : MonoBehaviour
    {
        const int MaxDecals = 96, TextureSize = 256, Variants = 4;
        static FactoryBlood instance;
        // Purple creature blood (age rating: no red). Unlit, so kept darker than it looks in the picker.
        static readonly Color Blood = new Color(.24f, .04f, .36f, 1), Goo = new Color(.2f, .75f, .45f, 1);
        Texture2D[] splats;
        Material[] bloodMaterials, gooMaterials;
        Decal[] decals;
        int next;
        ParticleSystem spray;
        Mesh quad;
        readonly RaycastHit[] hits = new RaycastHit[8];
        MaterialPropertyBlock fadeBlock;

        sealed class Decal
        {
            public Transform transform;
            public MeshRenderer renderer;
            public float start, duration, size;
            public float fadeStart = -1, fadeSeconds;
        }

        static FactoryBlood Instance
        {
            get
            {
                if (!instance) instance = new GameObject("Factory Blood (runtime)").AddComponent<FactoryBlood>();
                return instance;
            }
        }

        /// <summary>Splat on the surface below <paramref name="point"/>, sprayed along <paramref name="direction"/>.</summary>
        public static void Splat(Vector3 point, Vector3 direction, float size, float growTime, bool lowGore) =>
            Instance.PlaceDecal(point, direction, size, growTime, lowGore);

        /// <summary>Burst of droplets flying out from a hit.</summary>
        public static void Spray(Vector3 point, Vector3 direction, int count, bool lowGore) =>
            Instance.EmitSpray(point, direction, count, lowGore);

        public static void ClearAll()
        {
            // Do not create a blood system just to clean an already-clean hall.
            if(!instance)return;
            foreach(var decal in instance.decals)if(decal!=null)decal.renderer.enabled=false;
            if(instance.spray)instance.spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            instance.next=0;
        }

        /// <summary>Fade only stains inside this machine; other floor stains remain untouched.</summary>
        public static void FadeInBounds(Bounds bounds, float seconds)
        {
            if (!instance) return;
            foreach (var d in instance.decals)
            {
                if (d == null || !d.renderer.enabled || d.fadeStart >= 0 || !bounds.Contains(d.transform.position)) continue;
                d.fadeStart = Time.time;
                d.fadeSeconds = Mathf.Max(.01f, seconds);
            }
        }

        void Awake()
        {
            fadeBlock = new MaterialPropertyBlock();
            var shader = Shader.Find("Sprites/Default");
            splats = new Texture2D[Variants];
            bloodMaterials = new Material[Variants];
            gooMaterials = new Material[Variants];
            for (int i = 0; i < Variants; i++)
            {
                splats[i] = BuildSplat(1234 + i * 977);
                bloodMaterials[i] = new Material(shader) { mainTexture = splats[i], color = Blood, renderQueue = 2990, enableInstancing = true };
                gooMaterials[i] = new Material(shader) { mainTexture = splats[i], color = Goo, renderQueue = 2990, enableInstancing = true };
            }
            quad = BuildQuad();
            decals = new Decal[MaxDecals];
            BuildSpray(shader);
        }

        void Update()
        {
            float now = Time.time;
            foreach (var d in decals)
            {
                if (d == null || !d.renderer.enabled) continue;
                if (now - d.start <= d.duration)
                {
                    float t = Mathf.Clamp01((now - d.start) / d.duration);
                    float eased = 1 - (1 - t) * (1 - t) * (1 - t);
                    d.transform.localScale = Vector3.one * d.size * Mathf.Lerp(.35f, 1, eased);
                }
                if (d.fadeStart < 0) continue;
                float fade = Mathf.Clamp01((now - d.fadeStart) / d.fadeSeconds);
                Color color = d.renderer.sharedMaterial.color;
                color.a *= 1 - Mathf.SmoothStep(0, 1, fade);
                fadeBlock.SetColor("_Color", color);
                d.renderer.SetPropertyBlock(fadeBlock);
                if (fade >= 1) d.renderer.enabled = false;
            }
        }

        void PlaceDecal(Vector3 point, Vector3 direction, float size, float growTime, bool lowGore)
        {
            if (!FindGround(point, out var ground, out var normal)) return;
            var d = decals[next];
            if (d == null)
            {
                var go = new GameObject("Blood splat");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                d = decals[next] = new Decal { transform = go.transform, renderer = r };
            }
            int variant = Random.Range(0, Variants);
            d.renderer.sharedMaterial = lowGore ? gooMaterials[variant] : bloodMaterials[variant];
            d.renderer.enabled = true;
            d.fadeStart = -1;
            d.renderer.SetPropertyBlock(null); // Recycled stains start fully opaque again.
            Vector3 flat = Vector3.ProjectOnPlane(direction, normal);
            if (flat.sqrMagnitude < .001f) flat = Random.onUnitSphere;
            float yaw = Vector3.SignedAngle(Vector3.right, Vector3.ProjectOnPlane(flat, Vector3.up), Vector3.up) + Random.Range(-20f, 20f);
            // Small, cycling height offsets keep overlapping splats from z-fighting with the floor and each other.
            d.transform.position = ground + normal * (.006f + (next % 8) * .0007f);
            d.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, yaw, 0);
            d.size = size * Random.Range(.9f, 1.1f);
            d.start = Time.time;
            d.duration = Mathf.Max(.01f, growTime);
            d.transform.localScale = Vector3.one * d.size * (growTime > 0 ? .35f : 1);
            next = (next + 1) % MaxDecals;
        }

        bool FindGround(Vector3 point, out Vector3 ground, out Vector3 normal)
        {
            ground = point; normal = Vector3.up;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .6f, Vector3.down, hits, 3, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                // Splats belong on the world, not on creatures, crates or the player.
                if (h.distance >= best || h.normal.y < .6f || h.collider.GetComponentInParent<FactoryItem>() || h.collider.attachedRigidbody && !h.collider.attachedRigidbody.isKinematic) continue;
                if (h.collider.GetComponentInParent<FactoryPlayer>()) continue;
                best = h.distance; ground = h.point; normal = h.normal;
            }
            return best < float.MaxValue;
        }

        void EmitSpray(Vector3 point, Vector3 direction, int count, bool lowGore)
        {
            if (!spray) return;
            Vector3 forward = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.up;
            var color = lowGore ? Goo : Blood;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 v = (forward * Random.Range(1.5f, 4.5f) + Vector3.up * Random.Range(1f, 3.5f) + Random.insideUnitSphere * 1.6f);
                p.position = point + Random.insideUnitSphere * .08f;
                p.velocity = v;
                p.startSize = Random.Range(.035f, .1f);
                p.startLifetime = Random.Range(.35f, .7f);
                p.startColor = color * Random.Range(.8f, 1.15f);
                spray.Emit(p, 1);
            }
        }

        void BuildSpray(Shader shader)
        {
            var go = new GameObject("Blood spray");
            go.transform.SetParent(transform, false);
            spray = go.AddComponent<ParticleSystem>();
            spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = spray.main;
            main.playOnAwake = false; main.loop = false; main.maxParticles = 256;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 2.2f;
            var emission = spray.emission; emission.enabled = false;
            var shape = spray.shape; shape.enabled = false;
            var size = spray.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .3f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(shader) { mainTexture = BuildDot() };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spray.Play();
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "Blood splat quad" };
            m.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.RecalculateBounds();
            return m;
        }

        static Texture2D BuildDot()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Blood droplet" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + .5f, y - n / 2f + .5f).magnitude / (n / 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((1 - d) * 6)));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        /// <summary>
        /// Irregular central pool with a wobbly rim, plus droplets and streaks thrown towards +X (the spray side),
        /// shaded slightly darker in the middle like the reference splats.
        /// </summary>
        static Texture2D BuildSplat(int seed)
        {
            var state = Random.state;
            Random.InitState(seed);
            int n = TextureSize;
            float centre = n * .5f, baseRadius = n * .26f;
            var harmonics = new Vector3[7];
            for (int i = 0; i < harmonics.Length; i++) harmonics[i] = new Vector3(Random.Range(3, 13), Random.Range(0f, 6.28f), Random.Range(.03f, .1f));
            var drops = new Vector4[34];
            for (int i = 0; i < drops.Length; i++)
            {
                bool streak = i < 10;
                float angle = (streak ? Random.Range(-.7f, .7f) : Random.Range(-2.6f, 2.6f));
                float dist = baseRadius * (streak ? Random.Range(1.05f, 1.6f) : Random.Range(1.12f, 1.7f));
                float radius = streak ? Random.Range(4f, 9f) : Random.Range(1.5f, 6.5f);
                drops[i] = new Vector4(centre + Mathf.Cos(angle) * dist, centre + Mathf.Sin(angle) * dist, radius, streak ? angle : 99);
            }
            Random.state = state;

            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Blood splat " + seed };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - centre, dy = y - centre, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float rim = 1;
                    foreach (var h in harmonics) rim += Mathf.Sin(a * h.x + h.y) * h.z;
                    // Pool stretches slightly towards the spray side.
                    rim *= 1 + .18f * Mathf.Max(0, Mathf.Cos(a));
                    float alpha = Mathf.Clamp01((baseRadius * rim - r) * .6f);
                    foreach (var d in drops)
                    {
                        float ex = x - d.x, ey = y - d.y;
                        if (d.w < 50)
                        {
                            // Streak: elongated along its throw direction.
                            float c = Mathf.Cos(d.w), s = Mathf.Sin(d.w);
                            float along = ex * c + ey * s, across = -ex * s + ey * c;
                            ex = along / 3.2f; ey = across;
                        }
                        float dd = Mathf.Sqrt(ex * ex + ey * ey);
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((d.z - dd) * .8f));
                    }
                    float shade = Mathf.Lerp(.72f, 1f, Mathf.Clamp01(r / (baseRadius * 1.1f)));
                    byte v = (byte)(255 * shade);
                    px[y * n + x] = new Color32(v, v, v, (byte)(255 * alpha));
                }
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }
    }
}
