using UnityEngine;
using TMPro;
namespace CanEmAll
{
    /// <summary>One pooled floating number: pops in, drifts up and sideways while slowing down, then fades.</summary>
    public sealed class FactoryPopup : MonoBehaviour
    {
        public FactoryFeedback owner;
        public TextMeshPro text;
        float age, lifetime, baseScale;
        Vector3 velocity;
        Color color;
        bool emphasis;
        public void Play(Vector3 position, string value, Color tint, float scale, bool strong, Vector3 launch, float duration)
        {
            transform.position = position;
            text.text = value; color = tint; text.color = tint;
            baseScale = scale * (strong ? owner.emphasisScale : 1);
            emphasis = strong; velocity = launch; age = 0; lifetime = duration;
            text.fontSize = strong ? owner.fontSize * 1.15f : owner.fontSize;
            transform.localScale = Vector3.zero;
            Face();
        }
        void Update()
        {
            age += Time.deltaTime;
            if (age >= lifetime) { owner.Recycle(this); return; }
            float t = age / lifetime;
            // Exponential drag: fast initial burst that settles, instead of a constant crawl upwards.
            velocity *= Mathf.Exp(-owner.drag * Time.deltaTime);
            transform.position += velocity * Time.deltaTime;
            float pop = owner.popCurve.Evaluate(Mathf.Clamp01(age / owner.popSeconds));
            float shake = emphasis && age < .2f ? Mathf.Sin(age * 90) * .08f * (1 - age / .2f) : 0;
            transform.localScale = Vector3.one * baseScale * pop;
            Face(shake * 30);
            var c = color; c.a = owner.fadeCurve.Evaluate(t) * color.a; text.color = c;
        }
        void Face(float roll = 0)
        {
            if (owner.view) transform.rotation = owner.view.transform.rotation * Quaternion.Euler(0, 0, roll);
        }
    }
}
