using UnityEngine;

namespace CartoonSurvivor
{
    public enum MotionStyle
    {
        HeroRun = 0,
        ChaserHop = 1,
        ZoomLean = 2,
        HoverFloat = 3,
        HeavyStomp = 4
    }

    /// <summary>
    /// Expressive 2D cartoon animation & hit-reaction rig (idle breathing, archetype walk-hop /
    /// hover / speed-lean / heavy-stomp, firing recoil kick, directional hit jolt & squash-stretch).
    /// Animates a dedicated VisualBody child Transform when supplied so ground shadows & HP bars stay steady.
    /// </summary>
    public class HitFlashAndSquash : MonoBehaviour
    {
        private static Material _sharedFlashMat;
        private static bool _shaderSearched;
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        private SpriteRenderer _sr;
        private Transform _visualTarget;
        private MaterialPropertyBlock _mpb;
        private bool _usingFlashShader;
        private Color _baseColor = Color.white;
        private Color _flashColor = new Color(1f, 0.48f, 0.36f, 1f);
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _baseLocalPos = Vector3.zero;

        private MotionStyle _motionStyle = MotionStyle.ChaserHop;
        private float _basePitchX;
        private float _flashTimer;
        private float _flashDuration = 0.09f;
        private float _hitJoltTimer;
        private Vector2 _squash = Vector2.one;
        private Vector2 _kickOffset = Vector2.zero;
        private float _kickTiltDeg;
        private float _walkPhase;
        private float _idlePhase;
        private float _moveLeanDeg;
        private float _targetAimLeanDeg;
        private Vector2 _targetAimStanceOffset;
        private Vector2 _targetAimStanceScale = Vector2.one;
        private float _aimLeanDeg;
        private Vector2 _aimStanceOffset;
        private Vector2 _aimStanceScale = Vector2.one;
        private bool _isAimingWeapon;
        private PrimaryWeaponType _aimWeaponType = PrimaryWeaponType.Pistol;
        private bool _isWalking;
        private float _walkSpeedScale = 1f;
        private bool _bound;

        private static Material GetSharedFlashMaterial()
        {
            if (!_shaderSearched)
            {
                _shaderSearched = true;
                Shader shader = Resources.Load<Shader>("Shaders/SpriteHitFlash");
                if (shader == null)
                {
                    shader = Shader.Find("Custom/SpriteHitFlash");
                }
                if (shader != null && shader.isSupported)
                {
                    _sharedFlashMat = new Material(shader) { name = "SharedSpriteHitFlashMat" };
                }
            }
            return _sharedFlashMat;
        }

        private void SetupFlashMaterial()
        {
            _usingFlashShader = false;
            if (_sr == null) return;

            Material mat = GetSharedFlashMaterial();
            if (mat != null)
            {
                _sr.sharedMaterial = mat;
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _usingFlashShader = true;
            }
        }

        private void ApplyFlashAmount(float amount)
        {
            if (!_usingFlashShader || _sr == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FlashAmountId, amount);
            _mpb.SetColor(FlashColorId, Color.white);
            _sr.SetPropertyBlock(_mpb);
        }

        private void Awake()
        {
            _idlePhase = Random.Range(0f, Mathf.PI * 2f);
            EnsureBound();
        }

        public void Bind(
            SpriteRenderer sr,
            Color baseColor,
            Vector3 baseScale,
            Transform visualTarget = null,
            MotionStyle style = MotionStyle.ChaserHop,
            float basePitchX = 0f)
        {
            _sr = sr;
            _visualTarget = visualTarget != null ? visualTarget : (sr != null ? sr.transform : transform);
            _motionStyle = style;
            _basePitchX = basePitchX;
            _baseColor = baseColor;
            _baseScale = new Vector3(
                Mathf.Max(0.01f, Mathf.Abs(baseScale.x)),
                Mathf.Max(0.01f, Mathf.Abs(baseScale.y)),
                Mathf.Approximately(baseScale.z, 0f) ? 1f : baseScale.z);
            _baseLocalPos = (_visualTarget != null && _visualTarget != transform) ? Vector3.zero : Vector3.zero;

            bool nearWhite = baseColor.r > 0.9f && baseColor.g > 0.9f && baseColor.b > 0.9f;
            _flashColor = nearWhite ? new Color(1f, 0.30f, 0.28f, 1f) : Color.white;
            _bound = _sr != null && _visualTarget != null;
            SetupFlashMaterial();
            ResetVisual();
        }

        private void EnsureBound()
        {
            if (_bound && _sr != null && _visualTarget != null)
            {
                return;
            }

            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null)
            {
                _sr = GetComponentInChildren<SpriteRenderer>();
            }

            if (_sr != null)
            {
                _visualTarget = _sr.transform;
                _baseColor = _sr.color;
                Vector3 ls = _visualTarget.localScale;
                _baseScale = new Vector3(
                    Mathf.Max(0.01f, Mathf.Abs(ls.x)),
                    Mathf.Max(0.01f, Mathf.Abs(ls.y)),
                    Mathf.Approximately(ls.z, 0f) ? 1f : ls.z);
                bool nearWhite = _baseColor.r > 0.9f && _baseColor.g > 0.9f && _baseColor.b > 0.9f;
                _flashColor = nearWhite ? new Color(1f, 0.30f, 0.28f, 1f) : Color.white;
                _bound = true;
                SetupFlashMaterial();
            }
        }

        public void TriggerHitFlash(float duration = 0.09f)
        {
            EnsureBound();
            _flashDuration = Mathf.Max(0.02f, duration);
            _flashTimer = Mathf.Max(_flashTimer, _flashDuration);
            if (_usingFlashShader)
            {
                ApplyFlashAmount(1f);
            }
            else if (_sr != null)
            {
                _sr.color = _flashColor;
            }
        }

        public void TriggerSquash(float xScale, float yScale)
        {
            EnsureBound();
            _squash = new Vector2(Mathf.Clamp(xScale, 0.42f, 1.85f), Mathf.Clamp(yScale, 0.42f, 1.85f));
        }

        public void TriggerHitReact(Vector2 hitDir, bool isCrit)
        {
            EnsureBound();
            TriggerHitFlash(isCrit ? 0.12f : 0.085f);
            TriggerSquash(isCrit ? 1.50f : 1.34f, isCrit ? 0.60f : 0.72f);

            Vector2 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector2.right;
            _kickOffset = dir * (isCrit ? 0.24f : 0.14f);
            _kickTiltDeg = (dir.x >= 0f ? -1f : 1f) * (isCrit ? 22f : 13f);
            _hitJoltTimer = isCrit ? 0.11f : 0.065f;
        }

        public void UpdateBaseScale(Vector3 baseScale)
        {
            _baseScale = new Vector3(
                Mathf.Max(0.01f, Mathf.Abs(baseScale.x)),
                Mathf.Max(0.01f, Mathf.Abs(baseScale.y)),
                Mathf.Approximately(baseScale.z, 0f) ? 1f : baseScale.z);
        }

        public void SetAimPosture(bool isAiming, Vector2 aimDir, PrimaryWeaponType weapon)
        {
            EnsureBound();
            _isAimingWeapon = isAiming;
            _aimWeaponType = weapon;
            if (!isAiming)
            {
                _targetAimLeanDeg = 0f;
                _targetAimStanceOffset = Vector2.zero;
                _targetAimStanceScale = Vector2.one;
                return;
            }

            Vector2 dir = aimDir.sqrMagnitude > 0.001f ? aimDir.normalized : Vector2.right;
            float xSign = dir.x >= 0f ? 1f : -1f;
            float pitchTilt = Mathf.Clamp(dir.y * 13f, -11f, 11f) * xSign;

            switch (weapon)
            {
                case PrimaryWeaponType.Pistol:
                    _targetAimLeanDeg = -xSign * 7.5f + pitchTilt * 0.55f;
                    _targetAimStanceOffset = dir * 0.06f;
                    _targetAimStanceScale = new Vector2(1.05f, 0.96f);
                    break;
                case PrimaryWeaponType.Rifle:
                    _targetAimLeanDeg = -xSign * 9.5f + pitchTilt * 0.70f;
                    _targetAimStanceOffset = dir * 0.075f + new Vector2(0f, -0.025f);
                    _targetAimStanceScale = new Vector2(1.08f, 0.92f);
                    break;
                case PrimaryWeaponType.Minigun:
                    _targetAimLeanDeg = xSign * 6.5f + pitchTilt * 0.45f;
                    _targetAimStanceOffset = -dir * 0.035f + new Vector2(0f, -0.045f);
                    _targetAimStanceScale = new Vector2(1.12f, 0.90f);
                    break;
                case PrimaryWeaponType.Barrett:
                default:
                    _targetAimLeanDeg = -xSign * 5.5f + pitchTilt * 0.85f;
                    _targetAimStanceOffset = dir * 0.085f + new Vector2(0f, -0.065f);
                    _targetAimStanceScale = new Vector2(1.13f, 0.87f);
                    break;
            }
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

            if (isMoving && Mathf.Abs(moveDirX) > 0.05f)
            {
                float leanAmp = _motionStyle == MotionStyle.ZoomLean ? 13f
                    : (_motionStyle == MotionStyle.HoverFloat ? 11f
                    : (_motionStyle == MotionStyle.HeroRun ? 7.5f : 5f));
                _moveLeanDeg = -Mathf.Sign(moveDirX) * leanAmp;
            }
            else
            {
                _moveLeanDeg = 0f;
            }
        }

        public void ResetVisual()
        {
            _flashTimer = 0f;
            _hitJoltTimer = 0f;
            _squash = Vector2.one;
            _kickOffset = Vector2.zero;
            _kickTiltDeg = 0f;
            _walkPhase = Random.Range(0f, Mathf.PI * 2f);
            _moveLeanDeg = 0f;
            _targetAimLeanDeg = 0f;
            _targetAimStanceOffset = Vector2.zero;
            _targetAimStanceScale = Vector2.one;
            _aimLeanDeg = 0f;
            _aimStanceOffset = Vector2.zero;
            _aimStanceScale = Vector2.one;
            _isAimingWeapon = false;
            _isWalking = false;
            _walkSpeedScale = 1f;

            if (_sr != null)
            {
                _sr.color = _baseColor;
                if (_usingFlashShader)
                {
                    ApplyFlashAmount(0f);
                }
            }

            if (_visualTarget != null)
            {
                float signX = _visualTarget.localScale.x < 0f ? -1f : 1f;
                _visualTarget.localScale = new Vector3(signX * _baseScale.x, _baseScale.y, _baseScale.z);
                _visualTarget.localRotation = Quaternion.Euler(_basePitchX, 0f, 0f);
                if (_visualTarget != transform)
                {
                    _visualTarget.localPosition = _baseLocalPos;
                }
            }
        }

        private void Update()
        {
            if (!_bound || _visualTarget == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_usingFlashShader)
                {
                    float amt = _flashTimer > 0f
                        ? Mathf.Clamp01(_flashTimer / Mathf.Max(0.02f, _flashDuration))
                        : 0f;
                    ApplyFlashAmount(amt);
                }
                else if (_flashTimer <= 0f && _sr != null)
                {
                    _sr.color = _baseColor;
                }
            }

            float recoverT = Mathf.Clamp01(dt * 16f);
            _squash = Vector2.Lerp(_squash, Vector2.one, recoverT);
            _kickOffset = Vector2.Lerp(_kickOffset, Vector2.zero, Mathf.Clamp01(dt * 18f));
            _kickTiltDeg = Mathf.Lerp(_kickTiltDeg, 0f, Mathf.Clamp01(dt * 16f));

            float aimBlend = Mathf.Clamp01(dt * 18f);
            _aimLeanDeg = Mathf.Lerp(_aimLeanDeg, _targetAimLeanDeg, aimBlend);
            _aimStanceOffset = Vector2.Lerp(_aimStanceOffset, _targetAimStanceOffset, aimBlend);
            _aimStanceScale = Vector2.Lerp(_aimStanceScale, _targetAimStanceScale, aimBlend);

            Vector2 minigunVib = Vector2.zero;
            if (_isAimingWeapon && _aimWeaponType == PrimaryWeaponType.Minigun)
            {
                minigunVib = new Vector2(
                    Mathf.Sin(Time.time * 58f) * 0.022f,
                    Mathf.Cos(Time.time * 47f) * 0.016f);
            }

            _idlePhase += dt * 4.6f;

            float bounceX = 1f;
            float bounceY = 1f;
            float hopY = 0f;
            float targetTiltZ = _moveLeanDeg + _aimLeanDeg + _kickTiltDeg;

            if (_motionStyle == MotionStyle.HoverFloat)
            {
                // Drones & DJ mech smoothly float in mid-air even while firing
                float hover = Mathf.Sin(_idlePhase * 1.35f);
                hopY = 0.14f + hover * 0.14f;
                bounceX = 1f + hover * 0.04f;
                bounceY = 1f - hover * 0.04f;
                targetTiltZ += Mathf.Cos(_idlePhase * 0.9f) * 5.5f;
            }
            else if (_isWalking)
            {
                float rate = _motionStyle == MotionStyle.HeroRun ? 15.5f
                    : (_motionStyle == MotionStyle.ZoomLean ? 18f
                    : (_motionStyle == MotionStyle.HeavyStomp ? 9.5f : 13.5f));
                _walkPhase += dt * rate * _walkSpeedScale;

                float s = Mathf.Sin(_walkPhase);
                float absS = Mathf.Abs(s);

                if (_motionStyle == MotionStyle.ZoomLean)
                {
                    // Fast wheeled scooter/bike: snappy vibration + speed stretch
                    hopY = absS * 0.08f;
                    bounceX = 1f + s * 0.07f;
                    bounceY = 1f - s * 0.07f;
                    targetTiltZ += Mathf.Cos(_walkPhase) * 5.5f;
                }
                else if (_motionStyle == MotionStyle.HeavyStomp)
                {
                    // Heavy tank/boss: chunky ground stomp
                    hopY = absS * 0.10f;
                    bounceX = 1f - absS * 0.09f + 0.04f;
                    bounceY = 1f + absS * 0.10f - 0.04f;
                    targetTiltZ += s * 7.5f;
                }
                else
                {
                    // HeroRun & ChaserHop: lively Brawl-Stars cartoon run-hop & waddle
                    float hopAmp = _motionStyle == MotionStyle.HeroRun ? 0.16f : 0.19f;
                    float waddleAmp = _motionStyle == MotionStyle.HeroRun ? 9.5f : 12.5f;
                    hopY = absS * hopAmp;
                    bounceX = 1f - absS * 0.10f + 0.05f;
                    bounceY = 1f + absS * 0.12f - 0.05f;
                    targetTiltZ += s * waddleAmp;
                }
            }
            else
            {
                // Expressive idle breathing so sprites NEVER look like frozen stickers
                float breath = Mathf.Sin(_idlePhase);
                bounceX = 1f + breath * 0.045f;
                bounceY = 1f - breath * 0.050f;
                hopY = Mathf.Max(0f, -breath) * 0.03f;
                targetTiltZ += Mathf.Cos(_idlePhase * 0.5f) * 2.4f;
            }

            // Apply scale
            float signX = _visualTarget.localScale.x < 0f ? -1f : 1f;
            _visualTarget.localScale = new Vector3(
                signX * _baseScale.x * _squash.x * bounceX * _aimStanceScale.x,
                _baseScale.y * _squash.y * bounceY * _aimStanceScale.y,
                _baseScale.z);

            // Apply rotation (preserve 3D standee X pitch while waddling/tilting on Z)
            Quaternion targetRot = Quaternion.Euler(_basePitchX, 0f, targetTiltZ);
            _visualTarget.localRotation = Quaternion.Lerp(_visualTarget.localRotation, targetRot, Mathf.Clamp01(dt * 20f));

            // Apply vertical hop + recoil/hit-jolt offset ONLY when animating a dedicated child transform
            if (_visualTarget != transform)
            {
                Vector2 jitter = Vector2.zero;
                if (_hitJoltTimer > 0f)
                {
                    _hitJoltTimer -= dt;
                    jitter = new Vector2(Random.Range(-0.08f, 0.08f), Random.Range(-0.06f, 0.06f));
                }

                _visualTarget.localPosition = new Vector3(
                    _baseLocalPos.x + _aimStanceOffset.x + _kickOffset.x + minigunVib.x + jitter.x,
                    _baseLocalPos.y + hopY + _aimStanceOffset.y + _kickOffset.y + minigunVib.y + jitter.y,
                    0f);
            }
        }
    }
}
