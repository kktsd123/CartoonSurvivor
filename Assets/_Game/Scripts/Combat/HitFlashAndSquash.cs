using UnityEngine;

namespace CartoonSurvivor
{
    public enum MotionStyle { HeroRun = 0, ChaserHop = 1, ZoomLean = 2, HoverFloat = 3, HeavyStomp = 4 }

    public class HitFlashAndSquash : MonoBehaviour
    {
        private static Material _sharedFlashMat;
        private static bool _shaderSearched;
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        private SpriteRenderer _sr;
        private Transform _visualTarget;
        private MaterialPropertyBlock _mpb;
        private bool _usingFlashShader, _isAimingWeapon, _isWalking, _bound;
        private Color _baseColor = Color.white, _flashColor = new Color(1f, 0.48f, 0.36f, 1f);
        private Vector3 _baseScale = Vector3.one;
        private MotionStyle _motionStyle = MotionStyle.ChaserHop;
        private PrimaryWeaponType _aimWeaponType = PrimaryWeaponType.Pistol;
        private float _basePitchX, _flashTimer, _flashDuration = 0.09f, _hitJoltTimer, _kickTiltDeg;
        private float _walkPhase, _idlePhase, _moveLeanDeg, _targetAimLeanDeg, _aimLeanDeg, _walkSpeedScale = 1f;
        private Vector2 _squash = Vector2.one, _kickOffset, _targetAimStanceOffset, _aimStanceOffset;
        private Vector2 _targetAimStanceScale = Vector2.one, _aimStanceScale = Vector2.one;

        private static Material GetSharedFlashMaterial()
        {
            if (!_shaderSearched)
            {
                _shaderSearched = true;
                Shader s = Resources.Load<Shader>("Shaders/SpriteHitFlash") ?? Shader.Find("Custom/SpriteHitFlash");
                if (s != null && s.isSupported) _sharedFlashMat = new Material(s) { name = "SharedSpriteHitFlashMat" };
            }
            return _sharedFlashMat;
        }

        private static Vector3 SanitizeScale(Vector3 s) =>
            new Vector3(Mathf.Max(0.01f, Mathf.Abs(s.x)), Mathf.Max(0.01f, Mathf.Abs(s.y)), Mathf.Approximately(s.z, 0f) ? 1f : s.z);

        private void ConfigureBinding()
        {
            _flashColor = (_baseColor.r > 0.9f && _baseColor.g > 0.9f && _baseColor.b > 0.9f) ? new Color(1f, 0.30f, 0.28f, 1f) : Color.white;
            _bound = _sr != null && _visualTarget != null;
            Material mat = _sr != null ? GetSharedFlashMaterial() : null;
            _usingFlashShader = mat != null;
            if (mat != null) { _sr.sharedMaterial = mat; _mpb ??= new MaterialPropertyBlock(); }
        }

        private void ApplyFlashAmount(float amount)
        {
            if (!_usingFlashShader || _sr == null) return;
            _mpb ??= new MaterialPropertyBlock();
            _sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FlashAmountId, amount);
            _mpb.SetColor(FlashColorId, Color.white);
            _sr.SetPropertyBlock(_mpb);
        }

        private void Awake() { _idlePhase = Random.Range(0f, Mathf.PI * 2f); EnsureBound(); }

        public void Bind(SpriteRenderer sr, Color baseColor, Vector3 baseScale, Transform visualTarget = null, MotionStyle style = MotionStyle.ChaserHop, float basePitchX = 0f)
        {
            _sr = sr; _motionStyle = style; _basePitchX = basePitchX; _baseColor = baseColor;
            _visualTarget = visualTarget != null ? visualTarget : (sr != null ? sr.transform : transform);
            _baseScale = SanitizeScale(baseScale);
            ConfigureBinding();
            ResetVisual();
        }

        private void EnsureBound()
        {
            if (_bound && _sr != null && _visualTarget != null) return;
            _sr = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            if (_sr == null) return;
            _visualTarget = _sr.transform; _baseColor = _sr.color; _baseScale = SanitizeScale(_visualTarget.localScale);
            ConfigureBinding();
        }

        public void TriggerHitFlash(float duration = 0.09f)
        {
            EnsureBound();
            _flashDuration = Mathf.Max(0.02f, duration);
            _flashTimer = Mathf.Max(_flashTimer, _flashDuration);
            if (_usingFlashShader) ApplyFlashAmount(1f); else if (_sr != null) _sr.color = _flashColor;
        }

        public void TriggerSquash(float xScale, float yScale)
        {
            EnsureBound();
            _squash = new Vector2(Mathf.Clamp(xScale, 0.42f, 1.85f), Mathf.Clamp(yScale, 0.42f, 1.85f));
        }

        public void TriggerHitReact(Vector2 hitDir, bool isCrit)
        {
            TriggerHitFlash(isCrit ? 0.12f : 0.085f);
            TriggerSquash(isCrit ? 1.50f : 1.34f, isCrit ? 0.60f : 0.72f);
            Vector2 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector2.right;
            _kickOffset = dir * (isCrit ? 0.24f : 0.14f);
            _kickTiltDeg = (dir.x >= 0f ? -1f : 1f) * (isCrit ? 22f : 13f);
            _hitJoltTimer = isCrit ? 0.11f : 0.065f;
        }

        public void UpdateBaseScale(Vector3 baseScale) => _baseScale = SanitizeScale(baseScale);

        public void SetAimPosture(bool isAiming, Vector2 aimDir, PrimaryWeaponType weapon)
        {
            EnsureBound();
            _isAimingWeapon = isAiming; _aimWeaponType = weapon;
            if (!isAiming) { _targetAimLeanDeg = 0f; _targetAimStanceOffset = Vector2.zero; _targetAimStanceScale = Vector2.one; return; }
            Vector2 dir = aimDir.sqrMagnitude > 0.001f ? aimDir.normalized : Vector2.right;
            float xSign = dir.x >= 0f ? 1f : -1f, pitch = Mathf.Clamp(dir.y * 13f, -11f, 11f) * xSign;
            (float lean, float pm, float fwd, float oy, float sx, float sy) = weapon switch
            {
                PrimaryWeaponType.Pistol => (-7.5f, 0.55f, 0.06f, 0f, 1.05f, 0.96f),
                PrimaryWeaponType.Rifle => (-9.5f, 0.70f, 0.075f, -0.025f, 1.08f, 0.92f),
                PrimaryWeaponType.Minigun => (6.5f, 0.45f, -0.035f, -0.045f, 1.12f, 0.90f),
                _ => (-5.5f, 0.85f, 0.085f, -0.065f, 1.13f, 0.87f)
            };
            _targetAimLeanDeg = xSign * lean + pitch * pm;
            _targetAimStanceOffset = dir * fwd + new Vector2(0f, oy);
            _targetAimStanceScale = new Vector2(sx, sy);
        }

        public void TriggerShootRecoil(Vector2 fireDir, float strength = 1f)
        {
            EnsureBound();
            Vector2 dir = fireDir.sqrMagnitude > 0.001f ? fireDir.normalized : Vector2.right;
            float s = Mathf.Clamp(strength, 0.5f, 1.8f);
            _kickOffset = -dir * (0.13f * s);
            _kickTiltDeg = (dir.x >= 0f ? 1f : -1f) * (9.5f * s);
            _squash = new Vector2(1f + 0.18f * s, 1f - 0.14f * s);
        }

        public void UpdateWalkBounce(bool isMoving, float speedScale = 1f, float moveDirX = 0f)
        {
            EnsureBound();
            _isWalking = isMoving;
            _walkSpeedScale = Mathf.Max(0.25f, speedScale);
            float amp = _motionStyle == MotionStyle.ZoomLean ? 13f : (_motionStyle == MotionStyle.HoverFloat ? 11f : (_motionStyle == MotionStyle.HeroRun ? 7.5f : 5f));
            _moveLeanDeg = (isMoving && Mathf.Abs(moveDirX) > 0.05f) ? -Mathf.Sign(moveDirX) * amp : 0f;
        }

        public void ResetVisual()
        {
            _flashTimer = _hitJoltTimer = _kickTiltDeg = _moveLeanDeg = _targetAimLeanDeg = _aimLeanDeg = 0f;
            _squash = _targetAimStanceScale = _aimStanceScale = Vector2.one;
            _kickOffset = _targetAimStanceOffset = _aimStanceOffset = Vector2.zero;
            _walkPhase = Random.Range(0f, Mathf.PI * 2f);
            _isAimingWeapon = _isWalking = false; _walkSpeedScale = 1f;
            if (_sr != null) { _sr.color = _baseColor; if (_usingFlashShader) ApplyFlashAmount(0f); }
            if (_visualTarget != null)
            {
                _visualTarget.localScale = new Vector3((_visualTarget.localScale.x < 0f ? -1f : 1f) * _baseScale.x, _baseScale.y, _baseScale.z);
                _visualTarget.localRotation = Quaternion.Euler(_basePitchX, 0f, 0f);
                if (_visualTarget != transform) _visualTarget.localPosition = Vector3.zero;
            }
        }

        private void Update()
        {
            if (!_bound || _visualTarget == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_usingFlashShader) ApplyFlashAmount(_flashTimer > 0f ? Mathf.Clamp01(_flashTimer / Mathf.Max(0.02f, _flashDuration)) : 0f);
                else if (_flashTimer <= 0f && _sr != null) _sr.color = _baseColor;
            }

            float t16 = Mathf.Clamp01(dt * 16f), t18 = Mathf.Clamp01(dt * 18f);
            _squash = Vector2.Lerp(_squash, Vector2.one, t16);
            _kickOffset = Vector2.Lerp(_kickOffset, Vector2.zero, t18);
            _kickTiltDeg = Mathf.Lerp(_kickTiltDeg, 0f, t16);
            _aimLeanDeg = Mathf.Lerp(_aimLeanDeg, _targetAimLeanDeg, t18);
            _aimStanceOffset = Vector2.Lerp(_aimStanceOffset, _targetAimStanceOffset, t18);
            _aimStanceScale = Vector2.Lerp(_aimStanceScale, _targetAimStanceScale, t18);

            _idlePhase += dt * 4.6f;
            float bx = 1f, by = 1f, hopY = 0f, tiltZ = _moveLeanDeg + _aimLeanDeg + _kickTiltDeg;

            if (_motionStyle == MotionStyle.HoverFloat)
            {
                float h = Mathf.Sin(_idlePhase * 1.35f);
                hopY = 0.14f + h * 0.14f; bx = 1f + h * 0.04f; by = 1f - h * 0.04f;
                tiltZ += Mathf.Cos(_idlePhase * 0.9f) * 5.5f;
            }
            else if (_isWalking)
            {
                float rate = _motionStyle == MotionStyle.HeroRun ? 15.5f : (_motionStyle == MotionStyle.ZoomLean ? 18f : (_motionStyle == MotionStyle.HeavyStomp ? 9.5f : 13.5f));
                _walkPhase += dt * rate * _walkSpeedScale;
                float s = Mathf.Sin(_walkPhase), absS = Mathf.Abs(s);
                if (_motionStyle == MotionStyle.ZoomLean) { hopY = absS * 0.08f; bx = 1f + s * 0.07f; by = 1f - s * 0.07f; tiltZ += Mathf.Cos(_walkPhase) * 5.5f; }
                else if (_motionStyle == MotionStyle.HeavyStomp) { hopY = absS * 0.10f; bx = 1f - absS * 0.09f + 0.04f; by = 1f + absS * 0.10f - 0.04f; tiltZ += s * 7.5f; }
                else { bool hero = _motionStyle == MotionStyle.HeroRun; hopY = absS * (hero ? 0.16f : 0.19f); bx = 1f - absS * 0.10f + 0.05f; by = 1f + absS * 0.12f - 0.05f; tiltZ += s * (hero ? 9.5f : 12.5f); }
            }
            else
            {
                float b = Mathf.Sin(_idlePhase);
                bx = 1f + b * 0.045f; by = 1f - b * 0.050f; hopY = Mathf.Max(0f, -b) * 0.03f;
                tiltZ += Mathf.Cos(_idlePhase * 0.5f) * 2.4f;
            }

            _visualTarget.localScale = new Vector3((_visualTarget.localScale.x < 0f ? -1f : 1f) * _baseScale.x * _squash.x * bx * _aimStanceScale.x, _baseScale.y * _squash.y * by * _aimStanceScale.y, _baseScale.z);
            _visualTarget.localRotation = Quaternion.Lerp(_visualTarget.localRotation, Quaternion.Euler(_basePitchX, 0f, tiltZ), Mathf.Clamp01(dt * 20f));

            if (_visualTarget != transform)
            {
                Vector2 vib = (_isAimingWeapon && _aimWeaponType == PrimaryWeaponType.Minigun) ? new Vector2(Mathf.Sin(Time.time * 58f) * 0.022f, Mathf.Cos(Time.time * 47f) * 0.016f) : Vector2.zero;
                Vector2 j = (_hitJoltTimer > 0f && (_hitJoltTimer -= dt) > -1f) ? new Vector2(Random.Range(-0.08f, 0.08f), Random.Range(-0.06f, 0.06f)) : Vector2.zero;
                _visualTarget.localPosition = new Vector3(_aimStanceOffset.x + _kickOffset.x + vib.x + j.x, hopY + _aimStanceOffset.y + _kickOffset.y + vib.y + j.y, 0f);
            }
        }
    }
}
