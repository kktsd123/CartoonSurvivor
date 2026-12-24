using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CartoonSurvivor
{
    /// <summary>
    /// Smooth 360-degree cartoon virtual joystick for both WebGL mouse drag and WeChat Mini Game touch.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform backgroundRect;
        [SerializeField] private RectTransform handleRect;
        [SerializeField] private float maxRadius = 78f;
        [SerializeField] private float deadZone = 0.08f;

        public Action<Vector2> OnDirectionChanged;

        public Vector2 Direction { get; private set; }
        public bool IsDragging { get; private set; }

        public void Configure(RectTransform background, RectTransform handle, float radius)
        {
            backgroundRect = background;
            handleRect = handle;
            maxRadius = Mathf.Max(16f, radius);
            ResetJoystick();
        }

        private void Awake()
        {
            if (backgroundRect == null)
            {
                backgroundRect = GetComponent<RectTransform>();
            }
        }

        private void OnDisable()
        {
            ResetJoystick();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            IsDragging = true;
            UpdateFromPointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging)
            {
                IsDragging = true;
            }
            UpdateFromPointer(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ResetJoystick();
        }

        public void ResetJoystick()
        {
            bool changed = IsDragging || Direction != Vector2.zero;
            IsDragging = false;
            Direction = Vector2.zero;

            if (handleRect != null)
            {
                handleRect.anchoredPosition = Vector2.zero;
            }

            if (changed)
            {
                OnDirectionChanged?.Invoke(Vector2.zero);
            }
        }

        private void UpdateFromPointer(PointerEventData eventData)
        {
            if (backgroundRect == null)
            {
                backgroundRect = GetComponent<RectTransform>();
            }

            if (backgroundRect == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    backgroundRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
            {
                return;
            }

            float radius = Mathf.Max(16f, maxRadius);
            Vector2 clamped = Vector2.ClampMagnitude(localPoint, radius);

            if (handleRect != null)
            {
                handleRect.anchoredPosition = clamped;
            }

            Vector2 normalizedRaw = clamped / radius;
            float mag = normalizedRaw.magnitude;
            if (mag < deadZone)
            {
                SetDirection(Vector2.zero);
                return;
            }

            // Smoothly ramp from deadzone up to full 360-degree unit vector for snappy mobile & mouse control.
            Vector2 output = mag >= 0.35f ? normalizedRaw.normalized : normalizedRaw / 0.35f;
            SetDirection(output);
        }

        private void SetDirection(Vector2 dir)
        {
            Direction = dir;
            OnDirectionChanged?.Invoke(dir);
        }
    }
}
