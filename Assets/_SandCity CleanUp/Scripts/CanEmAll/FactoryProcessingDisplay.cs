using UnityEngine;
namespace CanEmAll
{
    public sealed class FactoryProcessingDisplay : MonoBehaviour
    {
        public FactorySession session;
        public CanvasGroup content;
        public UnityEngine.UI.Text status;
        public RectTransform canIcon, progressFill;
        [Min(0)] public float hideBeforeOutputSeconds = .2f;
        public float ShownProgress { get; private set; }
        void Awake(){ResetProcessing();}
        public void ResetProcessing()
        {
            ShownProgress=0; content.alpha=0; status.text="PROCESSING";
            canIcon.localRotation=Quaternion.identity; canIcon.anchoredPosition=new Vector2(0,-7);
            progressFill.localScale=new Vector3(0,1,1);
        }
        void LateUpdate()
        {
            if(!session || !session.MachinesRunning)return;
            bool hasWork=session.HasProcessingWork || session.HasMeatEntering;
            float hideAt=1-Mathf.Min(hideBeforeOutputSeconds,session.ProcessingSeconds*.1f)/session.ProcessingSeconds;
            content.alpha=hasWork && session.ProcessingProgress<hideAt?1:0;
            if(!hasWork)return;
            ShownProgress=session.ProcessingProgress;
            status.text="PROCESSING"+new string('.',Mathf.FloorToInt(ShownProgress*12)%4);
            canIcon.localRotation=Quaternion.Euler(0,0,Mathf.Sin(ShownProgress*Mathf.PI*8)*18);
            canIcon.anchoredPosition=new Vector2(0,-7+Mathf.Sin(ShownProgress*Mathf.PI*4)*5);
            progressFill.localScale=new Vector3(ShownProgress,1,1);
        }
    }
}
