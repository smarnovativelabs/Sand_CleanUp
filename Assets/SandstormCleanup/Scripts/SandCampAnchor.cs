using UnityEngine;
namespace SandstormCleanup
{
    // Mobile recovery camps stay on the current sand surface as excavation progresses.
    public sealed class SandCampAnchor : MonoBehaviour
    {
        public DeepSandBurial burial;
        public float supportHeight=-100;
        float nextCheck;
        Transform label;
        void Start(){var text=GetComponentInChildren<TMPro.TMP_Text>();if(text)label=text.transform;}
        void LateUpdate()
        {
            if(!burial||Time.time<nextCheck)return;
            nextCheck=Time.time+.2f;
            var p=transform.position;p.y=Mathf.Max(supportHeight,burial.SurfaceHeight(p))+.06f;transform.position=p;
            if(label&&Camera.main)label.rotation=Quaternion.LookRotation(label.position-Camera.main.transform.position);
        }
    }
}
