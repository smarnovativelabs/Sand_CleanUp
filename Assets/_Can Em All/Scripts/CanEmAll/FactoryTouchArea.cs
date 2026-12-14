using UnityEngine;
using UnityEngine.EventSystems;

namespace CanEmAll
{
    public sealed class FactoryTouchArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public FactoryInput input;
        public bool isJoystick;
        public RectTransform knob;
        [Range(0,.4f)] public float deadZone = .12f;
        public float radius = 70;
        int pointer = int.MinValue;
        Vector2 visualTarget;
        Vector2 pressPosition;
        float pressTime;
        bool dragged;
        FactoryItem heldAtPress;
        public int ActivePointer => pointer;
        bool InputBlocked => isJoystick ? (input.Blocked && !input.LadderMounted) : !input.CanLook;
        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != int.MinValue || InputBlocked) return;
            pointer = e.pointerId;
            pressPosition = e.position;
            pressTime = Time.unscaledTime;
            dragged = false;
            heldAtPress = !isJoystick ? input.GetComponent<FactoryPlayer>()?.Held : null;
            if (isJoystick) OnDrag(e);
        }
        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointer || InputBlocked) return;
            if (Vector2.Distance(e.position, pressPosition) > TapSlop) dragged = true;
            if (isJoystick)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var point);
                var raw = Vector2.ClampMagnitude(point / Mathf.Max(1,radius), 1);
                visualTarget = raw * 55;
                float magnitude = Mathf.InverseLerp(deadZone, 1, raw.magnitude);
                input.TouchMove = raw.sqrMagnitude > .0001f ? raw.normalized * magnitude : Vector2.zero;
                input.TouchSprint = raw.y > .92f && Mathf.Abs(raw.x) < .3f;
            }
            else input.AddLook(e.delta * (1080f / Mathf.Max(1, Screen.height)));
        }
        void Update()
        {
            if (InputBlocked) ResetArea();
            if (knob) knob.anchoredPosition = Vector2.Lerp(knob.anchoredPosition, visualTarget, 1-Mathf.Exp(-30*Time.unscaledDeltaTime));
        }
        float TapSlop => 20f * Screen.height / 1080f;
        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            bool tap = !isJoystick && !InputBlocked && !dragged
                && Time.unscaledTime - pressTime <= .3f
                && Vector2.Distance(e.position, pressPosition) <= TapSlop;
            var player = input.GetComponent<FactoryPlayer>();
            var pressedItem = heldAtPress;
            ResetArea();
            if (!tap || !player || input.Blocked) return;
            // The tap must start and end carrying the same item: another finger's
            // pickup must not turn an already-running touch into an accidental throw.
            if (pressedItem && player.Held == pressedItem) player.Throw();
            else if (!pressedItem && !player.Held) player.TryPickItemAtScreenPoint(e.position);
        }
        void OnDisable() => ResetArea();
        void OnApplicationFocus(bool focus) { if (!focus) ResetArea(); }
        void OnApplicationPause(bool paused) { if (paused) ResetArea(); }
        void ResetArea()
        {
            pointer = int.MinValue; visualTarget = Vector2.zero;
            dragged = false;
            heldAtPress = null;
            if (isJoystick && input) { input.TouchMove = Vector2.zero; input.TouchSprint = false; }
            if (knob) knob.anchoredPosition = Vector2.zero;
        }
    }
}
