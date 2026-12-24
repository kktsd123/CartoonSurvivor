using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CartoonSurvivor
{
    /// <summary>
    /// Responsive press/hold button for both mobile multi-touch and PC mouse clicks.
    /// </summary>
    public class TouchControlButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.92f;

        public event Action<bool> OnHoldChanged;
        public event Action OnPressed;

        public bool IsHeld { get; private set; }

        private Vector3 _baseScale = Vector3.one;
        private bool _scaleCaptured;

        private void Awake()
        {
            CaptureBaseScale();
        }

        private void OnDisable()
        {
            ReleaseIfHeld();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            CaptureBaseScale();
            if (!IsHeld)
            {
                IsHeld = true;
                transform.localScale = _baseScale * pressedScale;
                OnHoldChanged?.Invoke(true);
            }
            OnPressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ReleaseIfHeld();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ReleaseIfHeld();
        }

        public void ForceRelease()
        {
            ReleaseIfHeld();
        }

        private void ReleaseIfHeld()
        {
            if (!IsHeld)
            {
                return;
            }

            IsHeld = false;
            if (_scaleCaptured)
            {
                transform.localScale = _baseScale;
            }
            OnHoldChanged?.Invoke(false);
        }

        private void CaptureBaseScale()
        {
            if (!_scaleCaptured)
            {
                _baseScale = transform.localScale;
                _scaleCaptured = true;
            }
        }
    }
}
