using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CanEmAll
{
    [RequireComponent(typeof(Button))]
    public sealed class FactoryTutorialReplayButton : MonoBehaviour
    {
        [SerializeField] string readyCaption = "REPLAY TUTORIAL NEXT SHIFT";
        [SerializeField] string queuedCaption = "QUEUED FOR NEXT SHIFT";
        void OnEnable()
        {
            if (GetComponent<Button>().onClick.GetPersistentEventCount() == 0)
                GetComponent<Button>().onClick.AddListener(QueueReplay);
            RefreshCaption();
        }
        void OnDisable() { GetComponent<Button>().onClick.RemoveListener(QueueReplay); }
        public void QueueReplay()
        {
            PlayerPrefs.SetInt(FactoryTutorial.ReplayKey, 1);
            PlayerPrefs.Save();
            RefreshCaption();
        }
        void RefreshCaption()
        {
            var label = GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = PlayerPrefs.GetInt(FactoryTutorial.ReplayKey, 0) == 1 ? queuedCaption : readyCaption;
        }
    }
}
