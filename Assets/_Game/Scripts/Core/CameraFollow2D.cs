using UnityEngine;

namespace CartoonSurvivor
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        public const float StandeeTiltX = -26f;
        public const float BgHalfWidth = 14.4f;
        public const float BgHalfHeight = 8.1f;

        public float fieldOfView = 34f;
        public float yOffset = -7.65f;
        public float zDist = 14.8f;
        public float smoothTime = 0.16f;
        public float driftFactor = 0.22f;
        public float maxDriftX = 1.8f;
        public float maxDriftY = 1.1f;

        private Camera _cam;
        private Transform _target;
        private Vector2 _basePos;
        private Vector2 _vel;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeIntensity;
        private float _fovPunchTimer;
        private float _fovPunchDuration;
        private float _fovPunchDelta;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _basePos = Vector2.zero;
            ConfigurePerspectiveCamera();
            ApplyTransform(Vector3.zero);
        }

        private void Start()
        {
            // Re-assert perspective after GameBootstrap Awake() in case script execution order differed
            ConfigurePerspectiveCamera();
            ApplyTransform(Vector3.zero);
        }

        public void SetTarget(Transform t)
        {
            _target = t;
            ConfigurePerspectiveCamera();
            _basePos = ComputeTargetOffset();
            _vel = Vector2.zero;
            ApplyTransform(Vector3.zero);
        }

        public void Shake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(_shakeDuration, duration);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        public void PunchFov(float deltaFov = -1.6f, float duration = 0.14f)
        {
            float clamped = Mathf.Clamp(deltaFov, -3.0f, 0f);
            if (duration <= 0f || clamped >= 0f) return;

            if (_fovPunchTimer <= 0f || clamped < _fovPunchDelta)
            {
                _fovPunchDelta = clamped;
                _fovPunchDuration = duration;
                _fovPunchTimer = duration;
            }
            else
            {
                _fovPunchTimer = Mathf.Max(_fovPunchTimer, duration);
                _fovPunchDuration = Mathf.Max(_fovPunchDuration, duration);
            }
        }

        private void ConfigurePerspectiveCamera()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam != null)
            {
                _cam.orthographic = false;
                _cam.fieldOfView = fieldOfView;
                _cam.nearClipPlane = 0.5f;
                _cam.farClipPlane = 60f;
            }
            transform.rotation = Quaternion.Euler(StandeeTiltX, 0f, 0f);
        }

        private void LateUpdate()
        {
            if (_cam != null && _cam.orthographic)
            {
                ConfigurePerspectiveCamera();
            }

            Vector2 desired = ComputeTargetOffset();
            _basePos.x = Mathf.SmoothDamp(_basePos.x, desired.x, ref _vel.x, smoothTime);
            _basePos.y = Mathf.SmoothDamp(_basePos.y, desired.y, ref _vel.y, smoothTime);

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                float norm = _shakeDuration > 0.001f ? Mathf.Clamp01(_shakeTimer / _shakeDuration) : 0f;
                float mag = _shakeIntensity * norm * norm;
                shakeOffset = new Vector3(
                    Random.Range(-mag, mag),
                    Random.Range(-mag, mag),
                    0f);

                if (_shakeTimer <= 0f)
                {
                    _shakeIntensity = 0f;
                    _shakeDuration = 0f;
                }
            }

            ApplyTransform(shakeOffset);

            if (_cam != null)
            {
                if (_fovPunchTimer > 0f)
                {
                    _fovPunchTimer -= Time.unscaledDeltaTime;
                    float norm = _fovPunchDuration > 0.001f ? Mathf.Clamp01(_fovPunchTimer / _fovPunchDuration) : 0f;
                    _cam.fieldOfView = fieldOfView + _fovPunchDelta * (norm * norm);
                    if (_fovPunchTimer <= 0f)
                    {
                        _fovPunchDelta = 0f;
                        _fovPunchDuration = 0f;
                        _cam.fieldOfView = fieldOfView;
                    }
                }
                else if (!Mathf.Approximately(_cam.fieldOfView, fieldOfView))
                {
                    _cam.fieldOfView = fieldOfView;
                }
            }

            if (GameManager.Instance != null && GameManager.Instance.ParallaxBg != null)
            {
                GameManager.Instance.ParallaxBg.UpdateParallax(_basePos.x);
            }
        }

        private void ApplyTransform(Vector3 shakeOffset)
        {
            transform.position = new Vector3(_basePos.x, _basePos.y + yOffset, -zDist) + shakeOffset;
            transform.rotation = Quaternion.Euler(StandeeTiltX, 0f, 0f);
        }

        private Vector2 ComputeTargetOffset()
        {
            if (_target == null) return Vector2.zero;

            // Clamp camera center inside the perspective frustum intersection with the Z=0 plaza backdrop
            float aspect = _cam != null ? _cam.aspect : (16f / 9f);
            float halfVRad = fieldOfView * 0.5f * Mathf.Deg2Rad;
            float tiltRad = Mathf.Abs(StandeeTiltX) * Mathf.Deg2Rad;
            float tanV = Mathf.Tan(halfVRad);
            float tanH = tanV * aspect;

            float topDz = Mathf.Max(0.2f, Mathf.Cos(tiltRad) - tanV * Mathf.Sin(tiltRad));
            float topHalfW = (zDist / topDz) * tanH;
            float safeMaxX = Mathf.Max(0f, Mathf.Min(maxDriftX, BgHalfWidth - topHalfW));

            float topYAtZero = yOffset + zDist * Mathf.Tan(tiltRad + halfVRad);
            float bottomYAtZero = yOffset + zDist * Mathf.Tan(tiltRad - halfVRad);
            float safeMaxY = Mathf.Max(0f, Mathf.Min(maxDriftY, BgHalfHeight - topYAtZero));
            float safeMinY = Mathf.Min(0f, Mathf.Max(-maxDriftY, -BgHalfHeight - bottomYAtZero));

            return new Vector2(
                Mathf.Clamp(_target.position.x * driftFactor, -safeMaxX, safeMaxX),
                Mathf.Clamp(_target.position.y * driftFactor, safeMinY, safeMaxY));
        }
    }
}
