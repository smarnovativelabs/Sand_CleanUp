using UnityEngine;

namespace CanEmAll
{
    // Original RFPS Katana arms/idle/ready, with a vertical bat strike on a separate pivot.
    [DefaultExecutionOrder(200)]
    public sealed class FactoryKatanaBat : MonoBehaviour
    {
        public FactoryBat bat;
        public Animator animator;
        public Transform strikePivot, handleAnchor;
        public Renderer[] arms;
        public Renderer blade;
        public float sourceReadyLength=1.958333f;
        float blend, start=-10, duration, equipStart=-10;
        bool shown;
        Vector3 restPosition;
        Quaternion restRotation;
        Vector3 sway;
        float gait, moveBlend;
        public bool Visible {get;private set;}
        public float GripError=>Vector3.Distance(bat.visual.position,handleAnchor.position);
        void Awake(){restPosition=strikePivot.localPosition;restRotation=strikePivot.localRotation;}
        public void Present(float amount)
        {
            blend=amount;
            if(amount>0&&!shown)
            {
                equipStart=Time.time;
                animator.speed=sourceReadyLength/Mathf.Max(.1f,bat.equipSeconds);
                animator.Play("Equip",0,0);
            }
            shown=amount>0;
            if(!shown)
            {
                start=-10;duration=0;
                strikePivot.localPosition=restPosition;strikePivot.localRotation=restRotation;
            }
            Visible=shown;
            foreach(var r in arms)if(r)r.enabled=shown;
            if(blade)blade.enabled=false;
        }
        public void Attack(float seconds)
        {
            start=Time.time;duration=seconds;
            animator.speed=1;animator.Play("Idle",0,0);
        }
        void LateUpdate()
        {
            if(!shown)return;
            if(Time.time>=equipStart+bat.equipSeconds){animator.speed=1;if(!animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"))animator.CrossFadeInFixedTime("Idle",.05f);}
            float t=Mathf.Clamp01((Time.time-start)/Mathf.Max(.01f,duration));
            float pitch=0,lift=0,reach=0;
            if(t<1)
            {
                if(t<.14f){float u=Mathf.SmoothStep(0,1,t/.14f);pitch=Mathf.Lerp(0,-42,u);lift=.12f*u;}
                else if(t<.32f){float u=Mathf.SmoothStep(0,1,(t-.14f)/.18f);pitch=Mathf.Lerp(-42,68,u);lift=Mathf.Lerp(.12f,-.06f,u);reach=.16f*u;}
                else if(t<.46f){float u=Mathf.SmoothStep(0,1,(t-.32f)/.14f);pitch=Mathf.Lerp(68,78,u);lift=-.06f;reach=.16f;}
                else{float u=Mathf.SmoothStep(0,1,(t-.46f)/.54f);pitch=Mathf.Lerp(78,0,u);lift=Mathf.Lerp(-.06f,0,u);reach=Mathf.Lerp(.16f,0,u);}
            }
            float stow=1-Mathf.SmoothStep(0,1,blend);
            var input=bat.player.input;
            float moving=new Vector2(input.moveX,input.moveY).magnitude;
            moveBlend=Mathf.Lerp(moveBlend,moving,1-Mathf.Exp(-12*Time.deltaTime));
            gait+=Time.deltaTime*Mathf.PI*2/(input.Sprint?.6f:.82f);
            var desired=new Vector3(Mathf.Clamp(-input.lookX*.007f,-.018f,.018f),Mathf.Clamp(-input.lookY*.006f,-.014f,.014f),0);
            sway=Vector3.Lerp(sway,desired,1-Mathf.Exp(-16*Time.deltaTime));
            float tremor=(Mathf.PerlinNoise(Time.time*7.5f,1.7f)-.5f)*2;
            float settle=t<1?Mathf.Sin(t*Mathf.PI)*.45f:1;
            var bob=new Vector3(Mathf.Sin(gait)*.009f,Mathf.Cos(gait*2)*.008f,0)*moveBlend;
            strikePivot.localPosition=restPosition+new Vector3(0,lift-stow*.65f,reach)+(sway+bob+Vector3.up*tremor*.0015f)*settle;
            strikePivot.localRotation=restRotation*Quaternion.Euler(pitch+tremor*.3f*settle,-sway.x*25,Mathf.Sin(gait)*.65f*moveBlend*settle);
            // The anchor is a child of the original animated sword transform.
            bat.visual.position=handleAnchor.position;
            bat.visual.rotation=handleAnchor.rotation;
        }
        void OnDisable(){Present(0);}
    }
}
