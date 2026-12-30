using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    // Two batched UI layers. The smoke uses the original four-frame cloud sheet.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuWeather : MaskableGraphic
    {
        public enum Layer { Smoke, Wind }
        public Layer effect;
        public Texture2D clouds;
        [SerializeField, Range(0f, 5f), Tooltip("Animation speed. 0 pauses, 1 is normal, 2 is double speed.")]
        float speed = 1f;
        float clock;
        float elapsed;

        public override Texture mainTexture => effect == Layer.Smoke && clouds ? clouds : Texture2D.whiteTexture;

        void Update()
        {
            if (speed <= 0f) return;
            const float interval = 1f / 30f;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < interval) return;
            float step = Mathf.Floor(elapsed / interval) * interval;
            elapsed -= step;
            clock += step * speed;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 0 || r.height <= 0) return;
            bool smoke = effect == Layer.Smoke;
            int count = smoke ? 14 : 9;
            for (int i = 0; i < count; i++)
            {
                float seed = Mathf.Repeat(i * .618034f, 1);
                float cycle = clock / ((smoke ? 2.45f : 1.65f) + seed) + i * .381966f;
                float t = Mathf.Repeat(cycle, 1);
                float y = Mathf.Repeat(i * .72361f + Mathf.Floor(cycle) * .4142f, 1);
                Vector2 center = new Vector2(r.xMin + (1.48f * t - .24f) * r.width,
                    r.yMin + (.03f + .92f * y) * r.height);
                Color tint = color;
                tint.a *= Mathf.Clamp01(Mathf.Min(t, 1 - t) * 5);
                if (smoke)
                {
                    center.y += r.height * .055f * Mathf.Sin(t * 5 + i);
                    float radius = r.height * (.19f + seed * .085f);
                    float angle = i + t * .6f;
                    Vector2 x = radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 up = new Vector2(-x.y, x.x);
                    Vector2 uv = new Vector2(i % 2, (i / 2) % 2) * .5f + Vector2.one * .006f;
                    int n = mesh.currentVertCount;
                    mesh.AddVert(center - x - up, tint, uv);
                    mesh.AddVert(center - x + up, tint, uv + Vector2.up * .488f);
                    mesh.AddVert(center + x + up, tint, uv + Vector2.one * .488f);
                    mesh.AddVert(center + x - up, tint, uv + Vector2.right * .488f);
                    Quad(mesh, n);
                }
                else
                {
                    // Taper each ribbon to zero at both ends.
                    float length = r.width * (.14f + .14f * seed);
                    for (int j = 0; j <= 16; j++)
                    {
                        float u = j / 16f;
                        float phase = t * 9 + i + u * 3;
                        Vector2 p = center + new Vector2((u - .5f) * length,
                            r.height * (.032f * Mathf.Sin(phase) + .012f * Mathf.Cos(phase * 2)));
                        float fade = 4 * u * (1 - u);
                        Vector2 edge = Vector2.up * (r.height * .0028f * fade);
                        Color c = tint;
                        c.a *= fade;
                        mesh.AddVert(p - edge, c, Vector2.zero);
                        mesh.AddVert(p + edge, c, Vector2.zero);
                        if (j > 0) Quad(mesh, mesh.currentVertCount - 4, true);
                    }
                }
            }
        }

        static void Quad(VertexHelper mesh, int n, bool strip = false)
        {
            int top = n + (strip ? 3 : 2);
            int bottom = n + (strip ? 2 : 3);
            mesh.AddTriangle(n, n + 1, top);
            mesh.AddTriangle(n, top, bottom);
        }
    }
}
