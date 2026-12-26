using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CartoonSurvivor
{
    public class TouchControlButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.92f;
        public event Action<bool> OnHoldChanged;
        public event Action OnPressed;
        public bool IsHeld { get; private set; }

        private Vector3 _baseScale = Vector3.one;
        private bool _scaleCaptured;

        private void Awake() => CaptureScale();
        private void OnDisable() => ForceRelease();

        public void OnPointerDown(PointerEventData eventData)
        {
            CaptureScale();
            if (!IsHeld)
            {
                IsHeld = true;
                transform.localScale = _baseScale * pressedScale;
                OnHoldChanged?.Invoke(true);
            }
            OnPressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => ForceRelease();
        public void OnPointerExit(PointerEventData eventData) => ForceRelease();

        public void ForceRelease()
        {
            if (!IsHeld) return;
            IsHeld = false;
            if (_scaleCaptured) transform.localScale = _baseScale;
            OnHoldChanged?.Invoke(false);
        }

        private void CaptureScale() { if (!_scaleCaptured) { _baseScale = transform.localScale; _scaleCaptured = true; } }
    }
}
