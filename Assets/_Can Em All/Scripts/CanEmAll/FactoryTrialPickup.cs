using UnityEngine;

namespace CanEmAll
{
    /// <summary>
    /// World-space trial weapon pickup: rotates and bobs its weapon visual above the RFPS
    /// LootShortGold particle pad, bounces its overhead RV icon, and identifies which locked weapon it offers.
    /// </summary>
    public sealed class FactoryTrialPickup : MonoBehaviour
    {
        public UpgradeEffect weapon = UpgradeEffect.UnlockBat;
        public Transform visualPivot;
        public float rotateSpeed = 55f;
        public float bobAmplitude = 0.08f;
        public float bobFrequency = 2f;

        [Header("Icon Bounce")]
        public Transform iconTransform;
        public float iconBounceHeight = 0.22f;
        public float iconBounceSpeed = 3.2f;

        Vector3 baseLocalPos;
        bool initialized;
        Vector3 iconBaseLocalPos;
        bool iconInitialized;

        void Awake()
        {
            CacheBasePositions();
        }

        void CacheBasePositions()
        {
            if (visualPivot && !initialized)
            {
                baseLocalPos = visualPivot.localPosition;
                initialized = true;
            }
            if (!iconTransform)
                iconTransform = transform.Find("Canvas");
            if (iconTransform && !iconInitialized)
            {
                iconBaseLocalPos = iconTransform.localPosition;
                iconInitialized = true;
            }
        }

        void Update()
        {
            CacheBasePositions();

            if (visualPivot)
            {
                visualPivot.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
                float offset = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
                visualPivot.localPosition = baseLocalPos + Vector3.up * offset;
            }

            if (iconTransform)
            {
                // Crisp bouncing hop: sharp reversal at the bottom, smooth hang at the peak.
                float bounce = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * iconBounceSpeed)), 0.75f) * iconBounceHeight;
                iconTransform.localPosition = iconBaseLocalPos + Vector3.up * bounce;
            }
        }
    }
}
