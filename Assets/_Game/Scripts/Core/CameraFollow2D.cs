using UnityEngine;

namespace CartoonSurvivor
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        public const float StandeeTiltX = -26f, BgHalfWidth = 14.4f, BgHalfHeight = 8.1f;

        public float fieldOfView = 34f, yOffset = -7.65f, zDist = 14.8f;
        public float smoothTime = 0.16f, driftFactor = 0.22f, maxDriftX = 1.8f, maxDriftY = 1.1f;

        private Camera _cam;
        private Transform _target;
        private Vector2 _basePos, _vel;
        private float _shakeTimer, _shakeDuration, _shakeIntensity;
        private float _fovPunchTimer, _fovPunchDuration, _fovPunchDelta;

        private void Awake() { _cam = GetComponent<Camera>(); ConfigurePerspective(); ApplyTransform(Vector3.zero); }
        private void Start() { ConfigurePerspective(); ApplyTransform(Vector3.zero); }

        public void SetTarget(Transform t)
        {
            _target = t;
            ConfigurePerspective();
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
            if (_fovPunchTimer <= 0f || clamped < _fovPunchDelta) { _fovPunchDelta = clamped; _fovPunchDuration = _fovPunchTimer = duration; }
            else _fovPunchTimer = _fovPunchDuration = Mathf.Max(_fovPunchTimer, duration);
        }

        private void ConfigurePerspective()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam != null) { _cam.orthographic = false; _cam.fieldOfView = fieldOfView; _cam.nearClipPlane = 0.5f; _cam.farClipPlane = 60f; }
            transform.rotation = Quaternion.Euler(StandeeTiltX, 0f, 0f);
        }

        private void LateUpdate()
        {
            if (_cam != null && _cam.orthographic) ConfigurePerspective();
            Vector2 desired = ComputeTargetOffset();
            _basePos.x = Mathf.SmoothDamp(_basePos.x, desired.x, ref _vel.x, smoothTime);
            _basePos.y = Mathf.SmoothDamp(_basePos.y, desired.y, ref _vel.y, smoothTime);

            Vector3 shake = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                float n = _shakeDuration > 0.001f ? Mathf.Clamp01(_shakeTimer / _shakeDuration) : 0f, m = _shakeIntensity * n * n;
                shake = new Vector3(Random.Range(-m, m), Random.Range(-m, m), 0f);
                if (_shakeTimer <= 0f) _shakeIntensity = _shakeDuration = 0f;
            }
            ApplyTransform(shake);

            if (_cam != null)
            {
                if (_fovPunchTimer > 0f)
                {
                    _fovPunchTimer -= Time.unscaledDeltaTime;
                    float n = _fovPunchDuration > 0.001f ? Mathf.Clamp01(_fovPunchTimer / _fovPunchDuration) : 0f;
                    _cam.fieldOfView = fieldOfView + _fovPunchDelta * n * n;
                    if (_fovPunchTimer <= 0f) { _fovPunchDelta = _fovPunchDuration = 0f; _cam.fieldOfView = fieldOfView; }
                }
                else if (!Mathf.Approximately(_cam.fieldOfView, fieldOfView)) _cam.fieldOfView = fieldOfView;
            }
            GameManager.Instance?.ParallaxBg?.UpdateParallax(_basePos.x);
        }

        private void ApplyTransform(Vector3 shakeOffset) =>
            transform.SetPositionAndRotation(new Vector3(_basePos.x, _basePos.y + yOffset, -zDist) + shakeOffset, Quaternion.Euler(StandeeTiltX, 0f, 0f));

        private Vector2 ComputeTargetOffset()
        {
            if (_target == null) return Vector2.zero;
            float aspect = _cam != null ? _cam.aspect : (16f / 9f), halfV = fieldOfView * 0.5f * Mathf.Deg2Rad, tilt = Mathf.Abs(StandeeTiltX) * Mathf.Deg2Rad;
            float tanV = Mathf.Tan(halfV), topHalfW = (zDist / Mathf.Max(0.2f, Mathf.Cos(tilt) - tanV * Mathf.Sin(tilt))) * tanV * aspect;
            float safeX = Mathf.Max(0f, Mathf.Min(maxDriftX, BgHalfWidth - topHalfW));
            float safeMaxY = Mathf.Max(0f, Mathf.Min(maxDriftY, BgHalfHeight - (yOffset + zDist * Mathf.Tan(tilt + halfV))));
            float safeMinY = Mathf.Min(0f, Mathf.Max(-maxDriftY, -BgHalfHeight - (yOffset + zDist * Mathf.Tan(tilt - halfV))));
            return new Vector2(Mathf.Clamp(_target.position.x * driftFactor, -safeX, safeX), Mathf.Clamp(_target.position.y * driftFactor, safeMinY, safeMaxY));
        }
    }
}
