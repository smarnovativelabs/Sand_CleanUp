using UnityEngine;
using UnityEngine.EventSystems;

namespace CanEmAll
{
    // Keep this MonoBehaviour in its own file so Unity can serialize scene references.
    public sealed class FactoryVacuumHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public FactoryVacuumGun gun;

        public void OnPointerDown(PointerEventData e)
        {
            if (!gun || !gun.Ready) return;
            gun.TouchFire = true;
            gun.TriggerShot();
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) => Release();
        void OnDisable() => Release();
        void Release() { if (gun) gun.TouchFire = false; }
    }
}
