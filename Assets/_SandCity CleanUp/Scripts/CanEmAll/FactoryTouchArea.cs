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
        
        Vector2 pressPosition;
        RectTransform floatingBase;
        Vector2 home, dragOrigin;
        float pressTime;
        bool dragged;
        FactoryItem heldAtPress;
        public int ActivePointer => pointer;
        public System.Func<Vector2,bool> TryWorldTap { get; set; }
        bool InputBlocked => isJoystick ? (input.Blocked && !input.LadderMounted) : !input.CanLook;
        public void BeginFloatingDrag(PointerEventData e)
        {
            if (!isJoystick || pointer != int.MinValue || InputBlocked) return;
            var stick = (RectTransform)transform;
            var parent = (RectTransform)stick.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out var point)) return;
            floatingBase = stick;
            home = stick.anchoredPosition;
            var half = stick.rect.size * .5f;
            var bounds = parent.rect;
            stick.localPosition = new Vector3(
                Mathf.Clamp(point.x, bounds.xMin + half.x, bounds.xMax - half.x),
                Mathf.Clamp(point.y, bounds.yMin + half.y, bounds.yMax - half.y), stick.localPosition.z);
            // Keep input relative to the finger even when the artwork is clamped at an edge.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stick, e.position, e.pressEventCamera, out dragOrigin);
            OnPointerDown(e);
        }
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
                var raw = Vector2.ClampMagnitude((point - dragOrigin) / Mathf.Max(1,radius), 1);
                if (knob) knob.anchoredPosition = raw * 55;
                float magnitude = Mathf.InverseLerp(deadZone, 1, raw.magnitude);
                input.TouchMove = raw.sqrMagnitude > .0001f ? raw.normalized * magnitude : Vector2.zero;
                input.TouchSprint = input.TouchSprint
                    ? raw.y > .80f && Mathf.Abs(raw.x) < .5f
                    : raw.y > .92f && Mathf.Abs(raw.x) < .3f;
            }
            else input.AddLook(e.delta * (1080f / Mathf.Max(1, Screen.height)));
        }
        void Update()
        {
            if (pointer != int.MinValue && InputBlocked) ResetArea();
            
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
            else if (!pressedItem && !player.Held && TryWorldTap?.Invoke(e.position)!=true)
                player.TryPickItemAtScreenPoint(e.position);
        }
        void OnDisable() => ResetArea();
        void OnApplicationFocus(bool focus) { if (!focus) ResetArea(); }
        void OnApplicationPause(bool paused) { if (paused) ResetArea(); }
        void ResetArea()
        {
            if (floatingBase) floatingBase.anchoredPosition = home;
            floatingBase = null;
            dragOrigin = Vector2.zero;
            pointer = int.MinValue;
            dragged = false;
            heldAtPress = null;
            if (isJoystick && input) { input.TouchMove = Vector2.zero; input.TouchSprint = false; }
            if (knob) knob.anchoredPosition = Vector2.zero;
        }
    }
}
