using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CanEmAll
{
    /// <summary>End-of-shift directions once the last collectible can has been cleared.</summary>
    public sealed class FactoryLiftGuide : MonoBehaviour
    {
        public FactorySession session;
        public Material footprintMaterial;
        public Color guideColor = new Color(1f, .85f, .12f);
        public float stepSpacing = .65f;
        [Min(.05f), Tooltip("Seconds the white highlight spends on each footprint before moving toward the lift.")]
        public float highlightStepSeconds = .4f;
        [Tooltip("Player-passable energy-barrier crossings. Navigation is split here for creatures.")]
        public Vector3[] barrierCrossings = { new Vector3(-18, 0, 9), new Vector3(-11, 0, 9), new Vector3(-2, 0, 9), new Vector3(4, 0, 9) };
        public bool GuideVisible => session && session.player && session.liftExitThreshold
            && session.Phase == ShiftPhase.Closing && session.ActiveCans == 0
            && !session.HasProcessingWork && !session.InLift;
        public int FootprintCount { get; private set; }
        public int HighlightedFootprint { get; private set; } = -1;

        NavMeshPath path;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> triangles = new List<int>();
        readonly List<int> footprintStarts = new List<int>();
        readonly List<int> baseTriangles = new List<int>();
        readonly List<int> highlightTriangles = new List<int>();
        readonly RaycastHit[] groundHits = new RaycastHit[32];
        Mesh mesh;
        Material highlightMaterial;
        GameObject prints;
        Canvas canvas;
        RectTransform pointer, caption;
        TMP_Text label;
        float nextRoute;
        float highlightElapsed;
        bool wasVisible;

        void Awake()
        {
            path = new NavMeshPath();
            if (!session) session = GetComponent<FactorySession>();
            prints = new GameObject("Lift Footsteps", typeof(MeshFilter), typeof(MeshRenderer));
            prints.transform.SetParent(transform, false);
            // Vertices are calculated in world space, independently of session transforms.
            prints.transform.SetParent(null, true);
            prints.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prints.transform.localScale = Vector3.one;
            mesh = new Mesh { name = "Lift Footsteps (runtime)" };
            mesh.MarkDynamic();
            prints.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = prints.GetComponent<MeshRenderer>();
            highlightMaterial = new Material(footprintMaterial) { name = "Lift Footstep Highlight (runtime)" };
            highlightMaterial.SetColor("_BaseColor", Color.white);
            renderer.sharedMaterials = new[] { footprintMaterial, highlightMaterial };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var ui = new GameObject("Lift Direction Guide", typeof(Canvas), typeof(CanvasScaler));
            ui.transform.SetParent(transform, false);
            canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;
            pointer = new GameObject("Lift Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(FactoryLiftPointer)).GetComponent<RectTransform>();
            pointer.SetParent(ui.transform, false);
            pointer.sizeDelta = new Vector2(62, 72);
            var graphic = pointer.GetComponent<FactoryLiftPointer>();
            graphic.color = guideColor; graphic.raycastTarget = false;
            caption = new GameObject("Lift Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<RectTransform>();
            caption.SetParent(ui.transform, false);
            caption.sizeDelta = new Vector2(180, 50);
            label = caption.GetComponent<TextMeshProUGUI>();
            label.text = "LIFT"; label.fontSize = 28;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = guideColor; label.raycastTarget = false;
            SetVisible(false);
        }

        void LateUpdate()
        {
            bool visible = GuideVisible;
            if (visible != wasVisible) { SetVisible(visible); nextRoute = 0; }
            if (!visible) return;
            highlightElapsed += Time.deltaTime;
            if (Time.unscaledTime >= nextRoute)
            {
                nextRoute = Time.unscaledTime + .4f;
                RebuildRoute();
            }
            UpdateHighlight();
            UpdatePointer();
        }

        void SetVisible(bool visible)
        {
            if (visible && !wasVisible) highlightElapsed = 0;
            if (!visible) HighlightedFootprint = -1;
            wasVisible = visible;
            if (prints) prints.SetActive(visible);
            if (canvas) canvas.gameObject.SetActive(visible);
        }

        void RebuildRoute()
        {
            vertices.Clear(); triangles.Clear(); footprintStarts.Clear(); FootprintCount = 0;
            // The closed lift door splits the baked NavMesh. Route to its accessible apron.
            Vector3 goal = session.liftExitThreshold.position + session.liftExitThreshold.forward * .5f;
            if (NavMesh.SamplePosition(session.player.transform.position, out var start, 2f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(goal, out var end, 1.5f, NavMesh.AllAreas)
                && CalculateRoute(start.position, end.position, out var corners))
            {
                float nextStep = .55f;
                for (int i = 1; i < corners.Length; i++)
                {
                    Vector3 delta = corners[i] - corners[i - 1];
                    float length = delta.magnitude;
                    if (length < .001f) continue;
                    Vector3 forward = delta / length;
                    while (nextStep < length && FootprintCount < 200)
                    {
                        Vector3 point = corners[i - 1] + forward * nextStep;
                        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
                        point += side * (FootprintCount % 2 == 0 ? -.13f : .13f);
                        if (TryGround(point, out var ground))
                        {
                            Vector3 along = Vector3.ProjectOnPlane(forward, ground.normal).normalized;
                            Vector3 across = Vector3.Cross(ground.normal, along);
                            Vector3 origin = ground.point + ground.normal * .025f;
                            footprintStarts.Add(triangles.Count);
                            AddOval(origin + along * .065f, across * .09f, along * .12f);
                            AddOval(origin - along * .125f, across * .065f, along * .06f);
                            FootprintCount++;
                        }
                        nextStep += Mathf.Max(.3f, stepSpacing);
                    }
                    nextStep -= length;
                }
            }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.subMeshCount = 2;
            UpdateHighlight(true);
            mesh.RecalculateBounds();
        }

        void UpdateHighlight(bool force = false)
        {
            int active = FootprintCount > 0
                ? Mathf.FloorToInt(highlightElapsed / Mathf.Max(.05f, highlightStepSeconds)) % FootprintCount : -1;
            if (!force && active == HighlightedFootprint) return;
            HighlightedFootprint = active;
            baseTriangles.Clear(); highlightTriangles.Clear();
            int first = active >= 0 ? footprintStarts[active] : -1;
            int end = active >= 0 && active + 1 < footprintStarts.Count ? footprintStarts[active + 1] : triangles.Count;
            for (int i = 0; i < triangles.Count; i++)
            {
                if (active >= 0 && i >= first && i < end) highlightTriangles.Add(triangles[i]);
                else baseTriangles.Add(triangles[i]);
            }
            mesh.SetTriangles(baseTriangles, 0, false);
            mesh.SetTriangles(highlightTriangles, 1, false);
        }

        bool CalculateRoute(Vector3 start, Vector3 end, out Vector3[] corners)
        {
            corners = null;
            if (NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
            { corners = path.corners; return true; }
            // Do not add global NavMesh links: creatures must still respect their barrier.
            float shortest = float.MaxValue;
            foreach (var crossing in barrierCrossings)
            {
                if (!NavMesh.SamplePosition(crossing + Vector3.forward, out var back, 1, NavMesh.AllAreas)
                    || !NavMesh.SamplePosition(crossing - Vector3.forward, out var front, 1, NavMesh.AllAreas)) continue;
                Vector3 gap = front.position - back.position;
                if (Physics.CapsuleCast(back.position + Vector3.up * .5f, back.position + Vector3.up * 1.3f,
                    .2f, gap.normalized, gap.magnitude, FactoryBarrierLayer.QueryMask & ~LayerMask.GetMask("Player", "Player Clip", "LeanCollider"), QueryTriggerInteraction.Ignore)) continue;
                if (!NavMesh.CalculatePath(start, back.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                var first = path.corners;
                if (!NavMesh.CalculatePath(front.position, end, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                var second = path.corners;
                float length = gap.magnitude;
                for (int i = 1; i < first.Length; i++) length += Vector3.Distance(first[i - 1], first[i]);
                for (int i = 1; i < second.Length; i++) length += Vector3.Distance(second[i - 1], second[i]);
                if (length >= shortest) continue;
                shortest = length;
                corners = new Vector3[first.Length + second.Length];
                first.CopyTo(corners, 0); second.CopyTo(corners, first.Length);
            }
            return corners != null;
        }

        bool TryGround(Vector3 point, out RaycastHit ground)
        {
            ground = default;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .65f, Vector3.down, groundHits, 1.5f,
                FactoryBarrierLayer.QueryMask & ~LayerMask.GetMask("Player", "Player Clip", "LeanCollider"), QueryTriggerInteraction.Ignore);
            float distance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.normal.y < .45f || hit.collider.GetComponentInParent<FactoryItem>() || hit.distance >= distance) continue;
                ground = hit; distance = hit.distance;
            }
            return distance < float.MaxValue;
        }

        void AddOval(Vector3 center, Vector3 across, Vector3 along)
        {
            int first = vertices.Count;
            vertices.Add(center);
            const int sides = 12;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                vertices.Add(center + across * Mathf.Cos(angle) + along * Mathf.Sin(angle));
            }
            for (int i = 0; i < sides; i++)
            {
                triangles.Add(first); triangles.Add(first + 1 + (i + 1) % sides); triangles.Add(first + 1 + i);
            }
        }

        void UpdatePointer()
        {
            var camera = session.player.view;
            if (!camera) return;
            Vector3 screen = camera.WorldToScreenPoint(session.liftExitThreshold.position);
            Vector2 center = new Vector2(Screen.width, Screen.height) * .5f;
            Vector2 direction = (Vector2)screen - center;
            if (screen.z < 0) direction = -direction;
            if (direction.sqrMagnitude < 1) direction = Vector2.up;
            float margin = Mathf.Min(Screen.width, Screen.height) * .13f;
            bool onScreen = screen.z > 0 && screen.x > margin && screen.x < Screen.width - margin
                && screen.y > margin && screen.y < Screen.height - margin;
            Vector2 location;
            if (onScreen) { location = (Vector2)screen + Vector2.up * (80 * canvas.scaleFactor); direction = Vector2.down; }
            else
            {
                Vector2 extent = center - Vector2.one * margin;
                float scale = Mathf.Min(extent.x / Mathf.Max(.001f, Mathf.Abs(direction.x)), extent.y / Mathf.Max(.001f, Mathf.Abs(direction.y)));
                location = center + direction * scale;
            }
            location.x = Mathf.Clamp(location.x, margin, Screen.width - margin);
            location.y = Mathf.Clamp(location.y, margin, Screen.height - margin);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, location, null, out var local);
            pointer.anchoredPosition = local;
            pointer.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90);
            caption.anchoredPosition = local + Vector2.down * 62;
            label.text = "LIFT  " + Mathf.CeilToInt(Vector3.Distance(session.player.transform.position, session.liftExitThreshold.position)) + "m";
        }

        void OnDisable() => SetVisible(false);
        void OnDestroy()
        {
            if (prints) Destroy(prints);
            if (mesh) Destroy(mesh);
            if (highlightMaterial) Destroy(highlightMaterial);
            if (canvas) Destroy(canvas.gameObject);
        }
    }
}
