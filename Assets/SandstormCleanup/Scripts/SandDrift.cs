using UnityEngine;
namespace SandstormCleanup
{
    [RequireComponent(typeof(SandSurface))]
    public sealed class SandDrift : MonoBehaviour
    {
        SandSurface surface;
        Vector3 originalScale;
        Renderer visual;
        Collider shape;
        void Awake(){surface=GetComponent<SandSurface>();originalScale=transform.localScale;visual=GetComponent<Renderer>();shape=GetComponent<Collider>();}
        void LateUpdate(){
            float remaining=Mathf.Clamp01(1-surface.Cleared);
            transform.localScale=new Vector3(originalScale.x,originalScale.y*Mathf.Max(.001f,remaining),originalScale.z);
            visual.enabled=remaining>.0001f;if(shape)shape.enabled=remaining>.001f;
        }
    }
}
