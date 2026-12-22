using UnityEngine;
using UnityEngine.EventSystems;
namespace SandstormCleanup
{
    public sealed class RecoveryInspection : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Range(0,90)] public float spin=22;
        [Range(60,720)] public float dragDegrees=320;
        [Range(.15f,.5f)] public float screenHeight=.38f;
        float yaw,pitch,hold;
        public void ResetSite(){pointer=int.MinValue;yaw=pitch=hold=0;}
        internal float SiteTurn(float speed)
        {
            float turn=yaw;
            yaw=0;
            if(pointer==int.MinValue && Time.time>=hold)turn+=Time.deltaTime*speed;
            return turn;
        }
        int pointer=int.MinValue;
        public void OnPointerDown(PointerEventData e){pointer=e.pointerId;}
        public void OnPointerUp(PointerEventData e)
        {
            if(pointer==e.pointerId){pointer=int.MinValue;hold=Time.time+1;}
        }
        public void OnDrag(PointerEventData e)
        {
            if(pointer!=e.pointerId)return;
            float scale=dragDegrees/Mathf.Max(Screen.height,1);
            yaw-=e.delta.x*scale;
            pitch=Mathf.Clamp(pitch+e.delta.y*scale,-85,85);
        }
        public void ResetPose(){pointer=int.MinValue;pitch=10;yaw=-22;hold=0;}
        public Quaternion Turn(float reveal)
        {
            if(pointer==int.MinValue && Time.time>hold)yaw+=Time.deltaTime*spin;
            return Quaternion.Euler(pitch,yaw-65*(1-reveal),0);
        }
    }
}
