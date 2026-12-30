using UnityEngine;

namespace CanEmAll
{
    // Animate the machine body independently of its stand and conveyor, using processing
    // vibration and compression stroke from the same normalized cycle that emits cans.
    public sealed class FactoryProcessingMotion : MonoBehaviour
    {
        public FactorySession session;
        [Min(0)] public float vibration = .012f;
        [Min(0)] public float stroke = .035f;
        Vector3 restPosition;
        public float ShownProgress { get; private set; }
        void Awake() { restPosition = transform.localPosition; }
        void LateUpdate()
        {
            // Freeze the exact current pose on expiry, including mid-stroke.
            if (!session || !session.MachinesRunning) return;
            ShownProgress = session.ProcessingProgress;
            if (!session.HasProcessingWork) { transform.localPosition = restPosition; return; }
            float p = ShownProgress;
            float envelope = Mathf.Sin(p * Mathf.PI);
            float press = Mathf.Sin(Mathf.Clamp01(p / .625f) * Mathf.PI);
            Vector3 offset = new Vector3(
                Mathf.Sin(p * Mathf.PI * 16) * vibration * envelope,
                -press * stroke,
                Mathf.Sin(p * Mathf.PI * 12) * vibration * envelope * .5f);
            transform.localPosition = restPosition + offset;
        }
        public void ResetProcessing() { ShownProgress = 0; transform.localPosition = restPosition; }
        void OnDisable() { transform.localPosition = restPosition; }
    }
}
