using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace CanEmAll
{
    // Buttons cover both pointer and keyboard activation through onClick. Other selectables
    // use input events so programmatic settings refreshes do not produce spurious sounds.
    public sealed class FactoryUIFeedback : MonoBehaviour, IPointerClickHandler, ISubmitHandler, IPointerDownHandler, IPointerUpHandler
    {
        Selectable control;
        Button button;
        Slider slider;
        float sliderStart;
        void Awake()
        {
            control = GetComponent<Selectable>(); button = GetComponent<Button>(); slider = GetComponent<Slider>();
            if (button) button.onClick.AddListener(ButtonClick);
        }
        void ButtonClick()
        {
            // Upgrade purchases report their actual result from FactorySession.Buy().
            if (button && button.interactable && !GetComponent<FactoryUpgradeButton>()) FactoryUIAudio.Click();
        }
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && !button && !slider && control && control.IsInteractable()) FactoryUIAudio.Click();
        }
        public void OnSubmit(BaseEventData e)
        {
            if (!button && control && control.IsInteractable()) FactoryUIAudio.Click();
        }
        public void OnPointerDown(PointerEventData e) { if (slider) sliderStart = slider.value; }
        public void OnPointerUp(PointerEventData e)
        {
            if (slider && slider.IsInteractable() && !Mathf.Approximately(sliderStart, slider.value)) FactoryUIAudio.Click();
        }
        void OnDestroy() { if (button) button.onClick.RemoveListener(ButtonClick); }
    }
}
