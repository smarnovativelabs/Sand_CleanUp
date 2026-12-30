using UnityEngine;
using UnityEngine.Pool;
using TMPro;

namespace CanEmAll
{
    /// <summary>Pooled world-space popups for damage numbers and sale cash.</summary>
    public sealed class FactoryFeedback : MonoBehaviour
    {
        public Camera view;
        [Header("Look")]
        public float fontSize = 5;
        [Tooltip("TMP outline thickness (0 = none). Keeps numbers readable over blood and bright floors.")]
        [Range(0, .5f)] public float outlineWidth = .22f;
        public Color outlineColor = new Color(0, 0, 0, .9f);
        [Tooltip("Size multiplier for emphasised popups (knockouts, bat hits).")]
        public float emphasisScale = 1.6f;
        [Header("Motion")]
        public float lifetime = .85f, emphasisLifetime = 1.1f;
        [Tooltip("Initial upward speed and random sideways spread, in m/s.")]
        public float riseSpeed = 1.6f, scatter = .7f;
        [Tooltip("How quickly the launch speed dies off.")]
        public float drag = 4.5f;
        [Tooltip("Pop-in duration and its scale curve (overshoots past 1 for the punch).")]
        public float popSeconds = .22f;
        public AnimationCurve popCurve = new AnimationCurve(
            new Keyframe(0, 0, 0, 9), new Keyframe(.45f, 1.35f, 0, 0), new Keyframe(1, 1, 0, 0));
        [Tooltip("Alpha over the popup's life (0..1).")]
        public AnimationCurve fadeCurve = new AnimationCurve(
            new Keyframe(0, 1), new Keyframe(.6f, 1), new Keyframe(1, 0, -3, 0));
        ObjectPool<FactoryPopup> pool;
        void Awake()
        {
            pool = new ObjectPool<FactoryPopup>(() =>
            {
                var g = new GameObject("Pooled damage / sale popup");
                g.transform.SetParent(transform);
                var text = g.AddComponent<TextMeshPro>();
                text.fontSize = fontSize; text.alignment = TextAlignmentOptions.Center;
                text.fontStyle = FontStyles.Bold;
                text.rectTransform.sizeDelta = new Vector2(3, 1);
                if (outlineWidth > 0)
                {
                    // fontMaterial makes one instance per pooled popup (max 32), so the outline never touches the shared font asset.
                    text.outlineWidth = outlineWidth; text.outlineColor = outlineColor;
                }
                var p = g.AddComponent<FactoryPopup>(); p.text = text; p.owner = this;
                return p;
            }, p => p.gameObject.SetActive(true), p => p.gameObject.SetActive(false), p => Destroy(p.gameObject), false, 16, 32);
        }
        /// <param name="emphasis">Bigger, longer, with a short shake: use for knockouts and heavy hits.</param>
        public void Show(Vector3 position, string text, Color color, float scale = 1, bool emphasis = false)
        {
            if (pool.CountActive >= 32) return;
            var popup = pool.Get();
            // Random sideways kick (in the camera's plane) so rapid hits fan out instead of stacking on one spot.
            Vector3 side = view ? view.transform.right : Vector3.right;
            Vector3 launch = Vector3.up * riseSpeed * Random.Range(.85f, 1.15f) * (emphasis ? 1.2f : 1)
                             + side * Random.Range(-scatter, scatter);
            popup.Play(position, text, color, scale, emphasis, launch, emphasis ? emphasisLifetime : lifetime);
        }
        public void Recycle(FactoryPopup p) => pool.Release(p);
    }
}
