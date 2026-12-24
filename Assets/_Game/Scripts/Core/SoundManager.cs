using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// 44.1kHz layered foley/arcade procedural SFX engine with multi-variant clip pools,
    /// state-variable filtering (LP/BP/HP), pink-noise textures, analog soft-clipping warmth,
    /// and WebGL-safe channel pooling (zero JS_Sound_SetVolume NaN errors).
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        public bool IsMuted { get; private set; }

        private const int SampleRate = 44100;
        private const int SourcePoolSize = 14;

        private AudioSource[] _sources;
        private int _nextSourceIndex;

        // Multi-variant pools for high-frequency combat SFX (eliminates robotic repetition)
        private AudioClip[] _shootBobaPool;
        private AudioClip[] _shootRiflePool;
        private AudioClip[] _shootMinigunPool;
        private AudioClip _shootBarrett;
        private AudioClip[] _shootSodaPool;
        private AudioClip[] _shootSkatePool;
        private AudioClip[] _shootBoltPool;
        private AudioClip[] _hitNormalPool;
        private AudioClip[] _hitCritPool;
        private AudioClip[] _explosionPool;
        private AudioClip[] _expPickupPool;

        private AudioClip _shockwave;
        private AudioClip _dash;
        private AudioClip _levelUp;
        private AudioClip _bossWarning;
        private AudioClip _playerHit;
        private AudioClip _buttonClick;
        private AudioClip _victory;
        private AudioClip _defeat;
        private AudioClip _ultimate;
        private AudioClip _weaponSwitch;
        private AudioClip _skillActivate;

        private AudioSource _bgmSource;
        private string _currentBgmName;
        private float _bgmTargetVolume = 0.36f;
        private bool _bgmUnlocked;
        private float _lastShootTime = -10f;
        private float _lastHitTime = -10f;
        private float _lastExplosionTime = -10f;
        private float _lastShockwaveTime = -10f;
        private float _lastPickupTime = -10f;
        private int _pickupCombo;
        private int _variantCursor;

        // Warm pentatonic scale ratios for musical gem/exp pickup combos
        private static readonly float[] PickupComboPitches =
        {
            1.000f, 1.122f, 1.260f, 1.498f, 1.682f,
            2.000f, 2.245f, 2.520f
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitAudioSources();
            BuildProceduralClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (IsMuted || _bgmSource == null || _bgmSource.clip == null) return;

            // WebGL browser autoplay safeguard: retry starting BGM on first user pointer/key gesture.
            if (!_bgmUnlocked && (Input.GetMouseButtonDown(0) || Input.touchCount > 0 || Input.anyKeyDown))
            {
                _bgmUnlocked = true;
                if (_bgmSource.clip.loadState == AudioDataLoadState.Unloaded)
                {
                    _bgmSource.clip.LoadAudioData();
                }
                if (!_bgmSource.isPlaying)
                {
                    _bgmSource.volume = _bgmTargetVolume;
                    _bgmSource.Play();
                }
            }
        }

        private void InitAudioSources()
        {
            _sources = new AudioSource[SourcePoolSize];
            for (int i = 0; i < SourcePoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 1f;
                src.maxDistance = 500f;
                src.bypassEffects = true;
                src.bypassListenerEffects = true;
                src.bypassReverbZones = true;
                src.volume = 0.5f;
                src.pitch = 1f;
                src.mute = IsMuted;
                _sources[i] = src;
            }

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.dopplerLevel = 0f;
            _bgmSource.bypassEffects = true;
            _bgmSource.bypassListenerEffects = true;
            _bgmSource.bypassReverbZones = true;
            _bgmSource.volume = 0.32f;
            _bgmSource.mute = IsMuted;
        }

        public void PlayBgm(string resourceName, float volume = 0.36f)
        {
            if (string.IsNullOrEmpty(resourceName) || _bgmSource == null) return;
            _bgmTargetVolume = volume;

            if (_currentBgmName == resourceName && _bgmSource.clip != null)
            {
                _bgmSource.volume = volume;
                _bgmSource.mute = IsMuted;
                if (_bgmSource.clip.loadState == AudioDataLoadState.Unloaded)
                {
                    _bgmSource.clip.LoadAudioData();
                }
                if (!_bgmSource.isPlaying)
                {
                    _bgmSource.Play();
                }
                return;
            }

            AudioClip clip = Resources.Load<AudioClip>("Audio/" + resourceName);
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }

            _currentBgmName = resourceName;
            _bgmSource.clip = clip;
            _bgmSource.volume = volume;
            _bgmSource.mute = IsMuted;
            _bgmSource.Play();
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            if (_sources != null)
            {
                for (int i = 0; i < _sources.Length; i++)
                {
                    if (_sources[i] != null) _sources[i].mute = IsMuted;
                }
            }
            if (_bgmSource != null)
            {
                _bgmSource.mute = IsMuted;
            }

            if (!IsMuted)
            {
                PlayButtonClick();
            }
        }

        public void PlayPrimaryShoot(PrimaryWeaponType weapon)
        {
            float now = Time.unscaledTime;
            float minGap = weapon == PrimaryWeaponType.Minigun ? 0.048f : (weapon == PrimaryWeaponType.Barrett ? 0.14f : 0.055f);
            if (now - _lastShootTime < minGap) return;
            _lastShootTime = now;

            switch (weapon)
            {
                case PrimaryWeaponType.Rifle:
                    PlayClip(PickVariant(_shootRiflePool), Random.Range(0.28f, 0.35f), Random.Range(0.95f, 1.07f));
                    break;
                case PrimaryWeaponType.Minigun:
                    PlayClip(PickVariant(_shootMinigunPool), Random.Range(0.24f, 0.30f), Random.Range(0.92f, 1.10f));
                    break;
                case PrimaryWeaponType.Barrett:
                    PlayClip(_shootBarrett, 0.56f, Random.Range(0.96f, 1.04f));
                    break;
                case PrimaryWeaponType.Pistol:
                default:
                    PlayClip(PickVariant(_shootBobaPool), Random.Range(0.26f, 0.33f), Random.Range(0.94f, 1.08f));
                    break;
            }
        }

        public void PlayShoot(WeaponType type)
        {
            float now = Time.unscaledTime;
            float minGap = type == WeaponType.BobaGatling ? 0.058f : 0.045f;
            if (now - _lastShootTime < minGap) return;
            _lastShootTime = now;

            switch (type)
            {
                case WeaponType.BobaGatling:
                    PlayClip(PickVariant(_shootBobaPool), Random.Range(0.24f, 0.30f), Random.Range(0.92f, 1.10f));
                    break;
                case WeaponType.SodaGrenade:
                    PlayClip(PickVariant(_shootSodaPool), Random.Range(0.36f, 0.42f), Random.Range(0.94f, 1.07f));
                    break;
                case WeaponType.NeonSkateboard:
                    PlayClip(PickVariant(_shootSkatePool), Random.Range(0.32f, 0.38f), Random.Range(0.93f, 1.08f));
                    break;
                case WeaponType.PowerBankBolt:
                    PlayClip(PickVariant(_shootBoltPool), Random.Range(0.34f, 0.40f), Random.Range(0.90f, 1.12f));
                    break;
            }
        }

        public void PlayHit(bool isCrit)
        {
            float now = Time.unscaledTime;
            if (now - _lastHitTime < (isCrit ? 0.042f : 0.052f)) return;
            _lastHitTime = now;

            if (isCrit)
            {
                PlayClip(PickVariant(_hitCritPool), Random.Range(0.36f, 0.42f), Random.Range(0.95f, 1.08f));
            }
            else
            {
                PlayClip(PickVariant(_hitNormalPool), Random.Range(0.24f, 0.30f), Random.Range(0.88f, 1.14f));
            }
        }

        public void PlayExplosion()
        {
            float now = Time.unscaledTime;
            if (now - _lastExplosionTime < 0.075f) return;
            _lastExplosionTime = now;
            PlayClip(PickVariant(_explosionPool), Random.Range(0.46f, 0.54f), Random.Range(0.94f, 1.06f));
        }

        public void PlayShockwave()
        {
            float now = Time.unscaledTime;
            if (now - _lastShockwaveTime < 0.09f) return;
            _lastShockwaveTime = now;
            PlayClip(_shockwave, 0.42f, Random.Range(0.94f, 1.06f));
        }

        public void PlayExpPickup()
        {
            float now = Time.unscaledTime;
            if (now - _lastPickupTime < 0.040f) return;

            if (now - _lastPickupTime <= 0.48f)
            {
                _pickupCombo = Mathf.Min(_pickupCombo + 1, PickupComboPitches.Length - 1);
            }
            else
            {
                _pickupCombo = 0;
            }

            _lastPickupTime = now;
            float pitch = PickupComboPitches[_pickupCombo] * Random.Range(0.985f, 1.015f);
            PlayClip(PickVariant(_expPickupPool), 0.28f, pitch);
        }

        public void PlayDash()
        {
            PlayClip(_dash, 0.42f, Random.Range(0.94f, 1.08f));
        }

        public void PlayLevelUp()
        {
            PlayClip(_levelUp, 0.50f, 1f);
        }

        public void PlayBossWarning()
        {
            PlayClip(_bossWarning, 0.50f, 1f);
        }

        public void PlayPlayerHit()
        {
            PlayClip(_playerHit, 0.50f, Random.Range(0.93f, 1.05f));
        }

        public void PlayButtonClick()
        {
            PlayClip(_buttonClick, 0.34f, Random.Range(0.96f, 1.05f));
        }

        public void PlayVictory()
        {
            PlayClip(_victory, 0.52f, 1f);
        }

        public void PlayDefeat()
        {
            PlayClip(_defeat, 0.46f, 1f);
        }

        public void PlayUltimate()
        {
            PlayClip(_ultimate, 0.60f, 1f);
        }

        public void PlayWeaponSwitch()
        {
            PlayClip(_weaponSwitch, 0.44f, Random.Range(0.95f, 1.06f));
        }

        public void PlayTacticalSkill(TacticalSkillType skill)
        {
            float pitch = 1f;
            switch (skill)
            {
                case TacticalSkillType.Medkit: pitch = 1.06f; break;
                case TacticalSkillType.EmpBlast: pitch = 0.92f; break;
                case TacticalSkillType.Adrenaline: pitch = 1.14f; break;
                case TacticalSkillType.RiotShield: pitch = 0.86f; break;
            }
            PlayClip(_skillActivate, 0.52f, pitch);
        }

        private AudioClip PickVariant(AudioClip[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            if (pool.Length == 1) return pool[0];
            _variantCursor = (_variantCursor + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;
            return pool[_variantCursor];
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (IsMuted || clip == null || _sources == null || _sources.Length == 0) return;

            float safeVol = (float.IsNaN(volume) || float.IsInfinity(volume))
                ? 0.35f
                : Mathf.Clamp(volume, 0.01f, 1f);
            float safePitch = (float.IsNaN(pitch) || float.IsInfinity(pitch))
                ? 1f
                : Mathf.Clamp(pitch, 0.5f, 2.5f);

            // Prefer an idle AudioSource to avoid WebGL JS_Sound_SetVolume(NaN) on mid-frame channel stop/reuse.
            AudioSource src = null;
            for (int i = 0; i < _sources.Length; i++)
            {
                int idx = (_nextSourceIndex + i) % _sources.Length;
                AudioSource candidate = _sources[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    src = candidate;
                    _nextSourceIndex = (idx + 1) % _sources.Length;
                    break;
                }
            }

            if (src == null)
            {
                src = _sources[_nextSourceIndex];
                _nextSourceIndex = (_nextSourceIndex + 1) % _sources.Length;
                if (src == null) return;
                src.mute = IsMuted;
                src.PlayOneShot(clip, safeVol);
                return;
            }

            src.clip = clip;
            src.volume = safeVol;
            src.pitch = safePitch;
            src.mute = IsMuted;
            src.Play();
        }

        // ==================== Organic Foley & Arcade Layered Synthesis ====================

        private static AudioClip[] LoadExternalOrFallback(string resName, AudioClip[] fallbackPool)
        {
            AudioClip ext = Resources.Load<AudioClip>("Audio/" + resName);
            if (ext != null)
            {
                if (ext.loadState == AudioDataLoadState.Unloaded) ext.LoadAudioData();
                return new[] { ext };
            }
            return fallbackPool;
        }

        private static AudioClip LoadExternalClip(string resName, AudioClip fallback)
        {
            AudioClip ext = Resources.Load<AudioClip>("Audio/" + resName);
            if (ext != null)
            {
                if (ext.loadState == AudioDataLoadState.Unloaded) ext.LoadAudioData();
                return ext;
            }
            return fallback;
        }

        private void BuildProceduralClips()
        {
            _shootBobaPool = LoadExternalOrFallback("sfx_boba", new[]
            {
                CreateBobaPopClip("SFX_Boba_0", 0x11A3u, 1.00f),
                CreateBobaPopClip("SFX_Boba_1", 0x29F7u, 1.06f),
                CreateBobaPopClip("SFX_Boba_2", 0x4C19u, 0.94f),
                CreateBobaPopClip("SFX_Boba_3", 0x7E53u, 1.03f)
            });

            _shootRiflePool = LoadExternalOrFallback("sfx_rifle", new[]
            {
                CreateBobaPopClip("SFX_Rifle_0", 0x21B5u, 0.88f),
                CreateBobaPopClip("SFX_Rifle_1", 0x39E1u, 0.92f)
            });

            _shootMinigunPool = LoadExternalOrFallback("sfx_minigun", new[]
            {
                CreateBobaPopClip("SFX_Minigun_0", 0x47C3u, 0.78f),
                CreateBobaPopClip("SFX_Minigun_1", 0x69D7u, 0.83f)
            });

            _shootBarrett = LoadExternalClip("sfx_barrett", CreateExplosionBoomClip("SFX_Barrett", 0x89E5u, 1.18f));

            _shootSodaPool = LoadExternalOrFallback("sfx_soda", new[]
            {
                CreateSodaTossClip("SFX_Soda_0", 0x33B1u, 1.00f),
                CreateSodaTossClip("SFX_Soda_1", 0x55D9u, 0.95f),
                CreateSodaTossClip("SFX_Soda_2", 0x81C7u, 1.05f)
            });

            _shootSkatePool = LoadExternalOrFallback("sfx_skate", new[]
            {
                CreateSkateWhooshClip("SFX_Skate_0", 0x41B3u, 1.00f),
                CreateSkateWhooshClip("SFX_Skate_1", 0x67E5u, 1.07f),
                CreateSkateWhooshClip("SFX_Skate_2", 0x91A9u, 0.93f)
            });

            _shootBoltPool = LoadExternalOrFallback("sfx_bolt", new[]
            {
                CreateThunderSnapClip("SFX_Bolt_0", 0x19E2B7u, 1.00f),
                CreateThunderSnapClip("SFX_Bolt_1", 0x4A91F3u, 0.92f),
                CreateThunderSnapClip("SFX_Bolt_2", 0x8C3D21u, 1.08f)
            });

            _hitNormalPool = LoadExternalOrFallback("sfx_hit", new[]
            {
                CreateOrganicSmackClip("SFX_Hit_0", 0x22C1u, 1.00f),
                CreateOrganicSmackClip("SFX_Hit_1", 0x51F3u, 0.91f),
                CreateOrganicSmackClip("SFX_Hit_2", 0x77A5u, 1.09f),
                CreateOrganicSmackClip("SFX_Hit_3", 0x99E7u, 0.96f)
            });

            _hitCritPool = LoadExternalOrFallback("sfx_crit", new[]
            {
                CreateComicCritClip("SFX_Crit_0", 0x31A9u, 1.00f),
                CreateComicCritClip("SFX_Crit_1", 0x62C3u, 1.06f),
                CreateComicCritClip("SFX_Crit_2", 0x93E7u, 0.95f)
            });

            _explosionPool = LoadExternalOrFallback("sfx_explosion", new[]
            {
                CreateExplosionBoomClip("SFX_Exp_0", 0x77A1C3u, 1.00f),
                CreateExplosionBoomClip("SFX_Exp_1", 0xA5C3E1u, 0.93f),
                CreateExplosionBoomClip("SFX_Exp_2", 0x3E7B9Du, 1.06f)
            });

            _expPickupPool = LoadExternalOrFallback("sfx_pickup", new[]
            {
                CreateMarimbaPlinkClip("SFX_Pick_0", 0x1234u, 783.99f),
                CreateMarimbaPlinkClip("SFX_Pick_1", 0x5678u, 802.00f),
                CreateMarimbaPlinkClip("SFX_Pick_2", 0x9ABCu, 768.00f)
            });

            _shockwave = LoadExternalClip("sfx_shockwave", CreateShockwaveWhooshClip("SFX_Shockwave", 0x51A8D3u));
            _dash = LoadExternalClip("sfx_dash", CreateClothWhooshClip("SFX_Dash", 0x33D4F1u));
            _playerHit = LoadExternalClip("sfx_player_hit", CreateHeavyThudClip("SFX_PlayerHit", 0x66A4D3u));
            _buttonClick = LoadExternalClip("sfx_click", CreateTactileUiPopClip("SFX_Click", 0x44B2A1u));
            _levelUp = LoadExternalClip("sfx_levelup", CreateWarmChordJingle("SFX_LevelUp", new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.080f, true));
            _bossWarning = LoadExternalClip("sfx_boss_warn", CreateBrassHornAlertClip("SFX_BossWarn"));
            _victory = LoadExternalClip("sfx_victory", CreateWarmChordJingle("SFX_Victory", new[] { 523.25f, 659.25f, 783.99f, 987.77f, 1046.50f }, 0.095f, true));
            _defeat = LoadExternalClip("sfx_defeat", CreateWarmChordJingle("SFX_Defeat", new[] { 392.00f, 349.23f, 311.13f, 261.63f }, 0.140f, false));
            _ultimate = LoadExternalClip("sfx_ultimate", CreateStreetDropUltimateClip("SFX_Ultimate"));
            _weaponSwitch = LoadExternalClip("sfx_weapon_switch", CreateWeaponSwitchFallbackClip("SFX_WeaponSwitch"));
            _skillActivate = LoadExternalClip("sfx_skill_activate", CreateSkillActivateFallbackClip("SFX_SkillActivate"));
        }

        private static AudioClip CreateWeaponSwitchFallbackClip(string name)
        {
            int count = Mathf.RoundToInt(0.22f * SampleRate);
            var data = new float[count];
            var pink = new PinkNoiseState(0x9C11Au);
            var svf = new SvfState();
            float p1 = 0f, p2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float click1 = 0f;
                if (sec < 0.07f)
                {
                    p1 += (2f * Mathf.PI * Mathf.Lerp(1450f, 780f, sec / 0.07f)) / SampleRate;
                    click1 = (Mathf.Sin(p1) * 0.55f + svf.StepBandPass(pink.Next(), 3100f, 1.8f) * 0.7f) * Mathf.Exp(-sec * 65f);
                }

                float click2 = 0f;
                if (sec >= 0.085f)
                {
                    float s2 = sec - 0.085f;
                    p2 += (2f * Mathf.PI * Mathf.Lerp(2100f, 1080f, Mathf.Min(1f, s2 / 0.09f))) / SampleRate;
                    click2 = (Mathf.Sin(p2) * 0.65f + svf.StepBandPass(pink.Next(), 4200f, 2.0f) * 0.6f) * Mathf.Exp(-s2 * 48f);
                }

                data[i] = SoftClip((click1 + click2) * 1.15f);
            }
            return MakeClip(name, data);
        }

        private static AudioClip CreateSkillActivateFallbackClip(string name)
        {
            int count = Mathf.RoundToInt(0.38f * SampleRate);
            var data = new float[count];
            float pMain = 0f, pHarm = 0f;
            var pink = new PinkNoiseState(0x7B21Du);
            var svf = new SvfState();

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;
                float freq = Mathf.Lerp(420f, 1180f, Mathf.Pow(t, 0.65f));
                pMain += (2f * Mathf.PI * freq) / SampleRate;
                pHarm += (2f * Mathf.PI * freq * 1.5f) / SampleRate;
                float env = Mathf.Min(1f, sec / 0.012f) * Mathf.Exp(-sec * 6.8f);
                float chime = (Mathf.Sin(pMain) * 0.65f + Mathf.Sin(pHarm) * 0.35f) * env;
                float whoosh = svf.StepBandPass(pink.Next(), Mathf.Lerp(1200f, 3400f, t), 1.4f) * Mathf.Exp(-sec * 12f) * 0.45f;
                data[i] = SoftClip((chime + whoosh) * 1.1f);
            }
            return MakeClip(name, data);
        }

        private static AudioClip CreateShockwaveWhooshClip(string name, uint seed)
        {
            int count = Mathf.RoundToInt(0.24f * SampleRate);
            var data = new float[count];
            float phase = 0f;
            var pink = new PinkNoiseState(seed);
            var svf = new SvfState();

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float subFreq = Mathf.Lerp(175f, 44f, Mathf.Pow(t, 0.55f));
                phase += (2f * Mathf.PI * subFreq) / SampleRate;
                float sub = Mathf.Sin(phase) * Mathf.Pow(1f - t, 1.35f) * 0.72f;
                float cutoff = Mathf.Lerp(1600f, 220f, Mathf.Pow(t, 0.7f));
                float whoosh = svf.StepLowPass(pink.Next(), cutoff, 1.25f) * Mathf.Sin(t * Mathf.PI) * 0.85f;
                float env = Mathf.Min(1f, i / 90f);
                data[i] = SoftClip((sub + whoosh) * env * 1.15f);
            }

            return MakeClip(name, data);
        }

        /// <summary>
        /// Bubble-tea air-cannon "POP-THWIP!" (pneumatic cork pop upward bend + crisp air puff + soft chest thump).
        /// </summary>
        private static AudioClip CreateBobaPopClip(string name, uint seed, float toneScale)
        {
            int count = Mathf.RoundToInt(0.085f * SampleRate);
            var data = new float[count];
            float pPop = 0f, pSub = 0f;
            var svf = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float sec = i / (float)SampleRate;

                // Upward bubble/cork pop pitch bend in first 28ms
                float popFreq = (185f + 330f * Mathf.Pow(Mathf.Min(1f, sec / 0.028f), 0.55f)) * toneScale;
                pPop += (2f * Mathf.PI * popFreq) / SampleRate;
                float popEnv = Mathf.Exp(-sec * 62f) * Mathf.Min(1f, sec / 0.0018f);
                float pop = Mathf.Sin(pPop) * popEnv * 0.58f;

                // Soft warm sub-thump body
                float subFreq = Mathf.Lerp(155f, 72f, t) * toneScale;
                pSub += (2f * Mathf.PI * subFreq) / SampleRate;
                float sub = Mathf.Sin(pSub) * Mathf.Exp(-sec * 48f) * 0.32f;

                // Crisp air-puff transient (band-passed pink noise around 1.8kHz)
                float air = svf.StepBandPass(pink.Next(), 1850f * toneScale, 1.4f) * Mathf.Exp(-sec * 95f) * 0.65f;

                data[i] = SoftClip((pop + sub + air) * 1.15f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Fizzy soda grenade toss: metallic pull-tab snap + hollow thoomp + carbonated spray hiss.
        /// </summary>
        private static AudioClip CreateSodaTossClip(string name, uint seed, float toneScale)
        {
            int count = Mathf.RoundToInt(0.17f * SampleRate);
            var data = new float[count];
            float pBody = 0f, pPing = 0f;
            var fizzHp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;

                // Hollow launcher thoomp
                float fBody = Mathf.Lerp(260f, 115f, Mathf.Pow(t, 0.7f)) * toneScale;
                pBody += (2f * Mathf.PI * fBody) / SampleRate;
                float body = Mathf.Sin(pBody) * Mathf.Exp(-sec * 28f) * Mathf.Min(1f, sec / 0.002f) * 0.52f;

                // Tiny metallic aluminum-can tab click (first 18ms)
                pPing += (2f * Mathf.PI * 2420f * toneScale) / SampleRate;
                float click = Mathf.Sin(pPing) * Mathf.Exp(-sec * 180f) * 0.28f;

                // Fizzy carbonated spray tail (high-passed noise peaking around 15ms-140ms)
                float fizzEnv = Mathf.Min(1f, sec / 0.012f) * Mathf.Exp(-sec * 18f);
                float fizz = fizzHp.StepHighPass(pink.Next(), 3800f, 0.9f) * fizzEnv * 0.42f;

                data[i] = SoftClip((body + click + fizz) * 1.1f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Neon skateboard launch: sweeping air whoosh + warm rolling urethane hum.
        /// </summary>
        private static AudioClip CreateSkateWhooshClip(string name, uint seed, float toneScale)
        {
            int count = Mathf.RoundToInt(0.19f * SampleRate);
            var data = new float[count];
            float pRoll = 0f;
            var bp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Sin(t * Mathf.PI);

                // Sweeping band-pass air swoosh (550Hz -> 2400Hz -> 700Hz)
                float cut = (550f + 1850f * Mathf.Sin(t * Mathf.PI)) * toneScale;
                float air = bp.StepBandPass(pink.Next(), cut, 2.2f) * env * 0.85f;

                // Subtle warm skate-wheel resonant hum
                float fRoll = Mathf.Lerp(170f, 320f, Mathf.Sin(t * Mathf.PI)) * toneScale;
                pRoll += (2f * Mathf.PI * fRoll) / SampleRate;
                float roll = Mathf.Sin(pRoll) * env * 0.24f;

                data[i] = SoftClip((air + roll) * 1.15f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// High-voltage lightning snap: crisp crack transient + multi-burst electric crackle + low thunder punch.
        /// </summary>
        private static AudioClip CreateThunderSnapClip(string name, uint seed, float toneScale)
        {
            int count = Mathf.RoundToInt(0.24f * SampleRate);
            var data = new float[count];
            float pBoom = 0f;
            var hp = new SvfState();
            var bp = new SvfState();
            var lp = new SvfState();
            var pink = new PinkNoiseState(seed);
            uint rng = seed ^ 0x5B2E9u;

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;
                float white = NextWhite(ref rng);
                float pNoise = pink.Next();

                // Sharp 5ms initial spark crack
                float crack = hp.StepHighPass(white, 2600f * toneScale, 0.8f) * Mathf.Exp(-sec * 160f) * 0.95f;

                // Organic sputtering electric arcs (gated crackle impulses)
                float gate = (Mathf.Sin(sec * 145f) * Mathf.Cos(sec * 237f) > 0.12f) ? 1f : 0.22f;
                float arc = bp.StepBandPass(white, 3200f * toneScale, 1.5f) * gate * Mathf.Exp(-sec * 19f) * 0.50f;

                // Deep sub-thunder thump underneath
                float fBoom = Mathf.Lerp(135f, 44f, Mathf.Pow(t, 0.65f)) * toneScale;
                pBoom += (2f * Mathf.PI * fBoom) / SampleRate;
                float boom = (Mathf.Sin(pBoom) * 0.45f + lp.StepLowPass(pNoise, 240f, 0.8f) * 0.65f) * Mathf.Exp(-sec * 13f);

                data[i] = SoftClip((crack + arc + boom) * 1.05f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Tactile meaty cartoon hit smack: 2ms crisp transient + warm punchy body thump (zero robotic beep).
        /// </summary>
        private static AudioClip CreateOrganicSmackClip(string name, uint seed, float toneScale)
        {
            int count = Mathf.RoundToInt(0.075f * SampleRate);
            var data = new float[count];
            float pBody = 0f;
            var bp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;

                // Warm wooden/leathery body thump
                float fBody = Mathf.Lerp(185f, 62f, Mathf.Pow(t, 0.55f)) * toneScale;
                pBody += (2f * Mathf.PI * fBody) / SampleRate;
                float body = Mathf.Sin(pBody) * Mathf.Exp(-sec * 52f) * Mathf.Min(1f, sec / 0.0012f) * 0.62f;

                // Crisp slap transient around 1.4kHz
                float slap = bp.StepBandPass(pink.Next(), 1450f * toneScale, 1.2f) * Mathf.Exp(-sec * 125f) * 0.78f;

                data[i] = SoftClip((body + slap) * 1.22f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Juicy comic critical hit: punchy crunch smack + sparkling glassy bell ping.
        /// </summary>
        private static AudioClip CreateComicCritClip(string name, uint seed, float toneScale)
        {
            int count = Mathf.RoundToInt(0.16f * SampleRate);
            var data = new float[count];
            float pPunch = 0f, pBell1 = 0f, pBell2 = 0f;
            var bp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;

                // Heavy impact punch
                float fPunch = Mathf.Lerp(240f, 68f, Mathf.Pow(t, 0.45f)) * toneScale;
                pPunch += (2f * Mathf.PI * fPunch) / SampleRate;
                float punch = Mathf.Sin(pPunch) * Mathf.Exp(-sec * 38f) * 0.56f;
                float crunch = bp.StepBandPass(pink.Next(), 1900f * toneScale, 1.1f) * Mathf.Exp(-sec * 85f) * 0.62f;

                // Bright glassy arcade crit chime (inharmonic marimba/bell pair)
                pBell1 += (2f * Mathf.PI * 1318.51f * toneScale) / SampleRate;
                pBell2 += (2f * Mathf.PI * 1975.53f * toneScale) / SampleRate;
                float chimeEnv = Mathf.Min(1f, sec / 0.003f) * Mathf.Exp(-sec * 22f);
                float chime = (Mathf.Sin(pBell1) * 0.34f + Mathf.Sin(pBell2) * 0.22f) * chimeEnv;

                data[i] = SoftClip((punch + crunch + chime) * 1.15f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Cinematic cartoon KABOOM: sharp snap + resonant filtered debris rumble + deep 808 sub-drop + fizz tail.
        /// </summary>
        private static AudioClip CreateExplosionBoomClip(string name, uint seed, float toneScale)
        {
            int count = Mathf.RoundToInt(0.42f * SampleRate);
            var data = new float[count];
            float pSub = 0f;
            var lpRumble = new SvfState();
            var hpFizz = new SvfState();
            var pink = new PinkNoiseState(seed);
            uint rng = seed ^ 0x41C9u;

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;
                float pNoise = pink.Next();
                float wNoise = NextWhite(ref rng);

                // Punchy sub-bass drop
                float fSub = Mathf.Lerp(125f, 34f, Mathf.Pow(t, 0.5f)) * toneScale;
                pSub += (2f * Mathf.PI * fSub) / SampleRate;
                float sub = Mathf.Sin(pSub) * Mathf.Exp(-sec * 8.5f) * Mathf.Min(1f, sec / 0.002f) * 0.72f;

                // Sweeping low-pass debris rumble (1400Hz -> 160Hz)
                float rumbleCut = Mathf.Lerp(1450f, 150f, Mathf.Pow(t, 0.65f));
                float rumble = lpRumble.StepLowPass(pNoise, rumbleCut, 0.9f) * Mathf.Exp(-sec * 7.2f) * 0.92f;

                // Initial blast crack + sparkling soda fizz tail
                float crack = wNoise * Mathf.Exp(-sec * 110f) * 0.55f;
                float fizz = hpFizz.StepHighPass(wNoise, 4600f, 0.7f) * Mathf.Exp(-sec * 12f) * 0.16f;

                data[i] = SoftClip((sub + rumble + crack + fizz) * 1.12f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Warm woody-marimba / glassy gem plink for exp & coin pickups.
        /// </summary>
        private static AudioClip CreateMarimbaPlinkClip(string name, uint seed, float baseFreq)
        {
            int count = Mathf.RoundToInt(0.12f * SampleRate);
            var data = new float[count];
            float p1 = 0f, p2 = 0f, p3 = 0f;
            var bp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                p1 += (2f * Mathf.PI * baseFreq) / SampleRate;
                p2 += (2f * Mathf.PI * baseFreq * 2.0f) / SampleRate;
                p3 += (2f * Mathf.PI * baseFreq * 3.98f) / SampleRate; // wooden marimba overtone

                float env1 = Mathf.Min(1f, sec / 0.002f) * Mathf.Exp(-sec * 24f);
                float env2 = Mathf.Exp(-sec * 42f);
                float env3 = Mathf.Exp(-sec * 95f);

                // Subtle wooden mallet tap
                float mallet = bp.StepBandPass(pink.Next(), 2400f, 1.8f) * Mathf.Exp(-sec * 210f) * 0.25f;
                float tone = Mathf.Sin(p1) * env1 * 0.58f + Mathf.Sin(p2) * env2 * 0.22f + Mathf.Sin(p3) * env3 * 0.16f;

                data[i] = SoftClip((tone + mallet) * 1.1f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Clean cloth & air dash SWOOSH (zero sine whistle!).
        /// </summary>
        private static AudioClip CreateClothWhooshClip(string name, uint seed)
        {
            int count = Mathf.RoundToInt(0.18f * SampleRate);
            var data = new float[count];
            var bp = new SvfState();
            var lp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.75f);
                float n = pink.Next();

                float sweep = 420f + 2200f * Mathf.Pow(Mathf.Sin(t * Mathf.PI), 1.2f);
                float air = bp.StepBandPass(n, sweep, 1.6f) * env * 0.95f;
                float body = lp.StepLowPass(n, 320f, 0.8f) * env * 0.45f;

                data[i] = SoftClip((air + body) * 1.15f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Heavy meaty player-damage thud + muffled low crunch (feels impactful without harsh buzzer).
        /// </summary>
        private static AudioClip CreateHeavyThudClip(string name, uint seed)
        {
            int count = Mathf.RoundToInt(0.22f * SampleRate);
            var data = new float[count];
            float pSub = 0f;
            var lp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;

                float fSub = Mathf.Lerp(150f, 46f, Mathf.Pow(t, 0.55f));
                pSub += (2f * Mathf.PI * fSub) / SampleRate;
                float sub = Mathf.Sin(pSub) * Mathf.Exp(-sec * 16f) * 0.72f;
                float crunch = lp.StepLowPass(pink.Next(), Mathf.Lerp(950f, 180f, t), 1.0f) * Mathf.Exp(-sec * 20f) * 0.72f;

                data[i] = SoftClip((sub + crunch) * 1.25f);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Crisp tactile cartoon UI woodblock/bubble pop for buttons.
        /// </summary>
        private static AudioClip CreateTactileUiPopClip(string name, uint seed)
        {
            int count = Mathf.RoundToInt(0.055f * SampleRate);
            var data = new float[count];
            float p = 0f;
            var bp = new SvfState();
            var pink = new PinkNoiseState(seed);

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float freq = 420f + 460f * Mathf.Min(1f, sec / 0.018f);
                p += (2f * Mathf.PI * freq) / SampleRate;
                float tone = Mathf.Sin(p) * Mathf.Exp(-sec * 75f) * Mathf.Min(1f, sec / 0.0015f) * 0.55f;
                float tap = bp.StepBandPass(pink.Next(), 2200f, 1.8f) * Mathf.Exp(-sec * 180f) * 0.35f;
                data[i] = SoftClip(tone + tap);
            }
            return MakeClip(name, data);
        }

        /// <summary>
        /// Warm Rhodes/marimba overlapping musical jingle (replaces dry mechanical beeps).
        /// </summary>
        private static AudioClip CreateWarmChordJingle(string name, float[] notes, float stepSec, bool addSparkle)
        {
            float tailSec = 0.28f;
            int total = Mathf.RoundToInt((notes.Length * stepSec + tailSec) * SampleRate);
            var data = new float[total];

            for (int n = 0; n < notes.Length; n++)
            {
                int startIdx = Mathf.RoundToInt(n * stepSec * SampleRate);
                float freq = notes[n];
                float p1 = 0f, p2 = 0f, p3 = 0f;
                float detune = freq * 1.0035f; // gentle chorus warmth

                for (int i = startIdx; i < total; i++)
                {
                    float sec = (i - startIdx) / (float)SampleRate;
                    float env = Mathf.Min(1f, sec / 0.005f) * Mathf.Exp(-sec * (n == notes.Length - 1 ? 5.8f : 11.5f));
                    if (env < 0.001f) break;

                    p1 += (2f * Mathf.PI * freq) / SampleRate;
                    p2 += (2f * Mathf.PI * detune) / SampleRate;
                    p3 += (2f * Mathf.PI * freq * 2f) / SampleRate;

                    float voice = (Mathf.Sin(p1) * 0.45f + Mathf.Sin(p2) * 0.35f + Mathf.Sin(p3) * 0.16f * Mathf.Exp(-sec * 12f)) * env;
                    if (addSparkle)
                    {
                        voice += Mathf.Sin(p3 * 1.5f) * 0.07f * Mathf.Exp(-sec * 24f);
                    }
                    data[i] += voice * 0.52f;
                }
            }

            ApplySlapbackDelay(data, Mathf.RoundToInt(0.065f * SampleRate), 0.24f);
            for (int i = 0; i < total; i++) data[i] = SoftClip(data[i]);
            return MakeClip(name, data);
        }

        /// <summary>
        /// Warm street-stadium brass horn pulse for Boss incoming warning.
        /// </summary>
        private static AudioClip CreateBrassHornAlertClip(string name)
        {
            int count = Mathf.RoundToInt(0.76f * SampleRate);
            var data = new float[count];
            float p1 = 0f, p2 = 0f, pSub = 0f;
            var lp = new SvfState();

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;

                // Two dramatic stadium brass hits (0..0.32s and 0.36..0.76s)
                float hit1 = (sec < 0.32f) ? Mathf.Min(1f, sec / 0.018f) * Mathf.Exp(-Mathf.Max(0f, sec - 0.12f) * 9f) : 0f;
                float hit2 = (sec >= 0.34f) ? Mathf.Min(1f, (sec - 0.34f) / 0.020f) * Mathf.Exp(-Mathf.Max(0f, sec - 0.48f) * 5.5f) : 0f;
                float env = Mathf.Clamp01(hit1 + hit2);

                float f = sec < 0.34f ? 146.83f : 138.59f; // tense minor-second brass drop (D3 -> C#3)
                p1 += (2f * Mathf.PI * f) / SampleRate;
                p2 += (2f * Mathf.PI * f * 1.006f) / SampleRate;
                pSub += (2f * Mathf.PI * f * 0.5f) / SampleRate;

                float saw1 = ((p1 / (2f * Mathf.PI)) % 1f) * 2f - 1f;
                float saw2 = ((p2 / (2f * Mathf.PI)) % 1f) * 2f - 1f;
                float brass = lp.StepLowPass((saw1 + saw2) * 0.5f, 620f + 980f * env, 1.1f);
                float sub = Mathf.Sin(pSub) * 0.42f;

                data[i] = SoftClip((brass * 0.65f + sub) * env * 1.15f);
            }
            ApplySlapbackDelay(data, Mathf.RoundToInt(0.085f * SampleRate), 0.28f);
            return MakeClip(name, data);
        }

        /// <summary>
        /// Street-DJ Ultimate Drop: air-riser swoosh -> punchy 808 sub-drop + warm stadium power chord + sparkle burst.
        /// </summary>
        private static AudioClip CreateStreetDropUltimateClip(string name)
        {
            int count = Mathf.RoundToInt(0.74f * SampleRate);
            var data = new float[count];
            float pBass = 0f, pC1 = 0f, pC2 = 0f, pC3 = 0f, pC4 = 0f;
            var bpRise = new SvfState();
            var lpDrop = new SvfState();
            var pink = new PinkNoiseState(0x99F1A7u);

            for (int i = 0; i < count; i++)
            {
                float sec = i / (float)SampleRate;
                float t = i / (float)count;
                float pNoise = pink.Next();
                float sample = 0f;

                if (sec < 0.16f)
                {
                    // Tight air-suction riser leading into the drop
                    float u = sec / 0.16f;
                    float riseCut = Mathf.Lerp(320f, 3400f, u * u);
                    sample += bpRise.StepBandPass(pNoise, riseCut, 1.9f) * u * 0.78f;
                }
                else
                {
                    float u = (sec - 0.16f) / 0.58f;
                    float dropSec = sec - 0.16f;

                    // Massive warm 808 bass drop
                    float fBass = Mathf.Lerp(150f, 41f, Mathf.Pow(u, 0.55f));
                    pBass += (2f * Mathf.PI * fBass) / SampleRate;
                    float bass = Mathf.Sin(pBass) * Mathf.Exp(-dropSec * 4.5f) * 0.72f;

                    // Filtered blast texture
                    float blast = lpDrop.StepLowPass(pNoise, Mathf.Lerp(2600f, 240f, Mathf.Pow(u, 0.6f)), 1.0f) * Mathf.Exp(-dropSec * 7.5f) * 0.65f;

                    // Lush warm major-9th neon synth chord (C4-G4-B4-D5)
                    pC1 += (2f * Mathf.PI * 261.63f) / SampleRate;
                    pC2 += (2f * Mathf.PI * 392.00f) / SampleRate;
                    pC3 += (2f * Mathf.PI * 493.88f) / SampleRate;
                    pC4 += (2f * Mathf.PI * 587.33f) / SampleRate;
                    float chordEnv = Mathf.Min(1f, dropSec / 0.008f) * Mathf.Exp(-dropSec * 4.2f);
                    float chord = (Mathf.Sin(pC1) * 0.35f + Mathf.Sin(pC2) * 0.30f + Mathf.Sin(pC3) * 0.22f + Mathf.Sin(pC4) * 0.20f) * chordEnv * 0.60f;

                    sample += bass + blast + chord;
                }

                data[i] = SoftClip(sample * 1.12f);
            }

            ApplySlapbackDelay(data, Mathf.RoundToInt(0.075f * SampleRate), 0.24f);
            return MakeClip(name, data);
        }

        // ==================== DSP Building Blocks ====================

        private struct SvfState
        {
            private float _low;
            private float _band;

            private void Update(float input, float cutoffHz, float q)
            {
                float f = Mathf.Clamp(2f * Mathf.Sin(Mathf.PI * Mathf.Clamp(cutoffHz, 30f, SampleRate * 0.42f) / SampleRate), 0.001f, 0.95f);
                float damp = Mathf.Clamp(1f / Mathf.Max(0.5f, q), 0.1f, 1.9f);
                float high = input - _low - damp * _band;
                _band += f * high;
                _low += f * _band;
            }

            public float StepLowPass(float input, float cutoffHz, float q)
            {
                Update(input, cutoffHz, q);
                return _low;
            }

            public float StepBandPass(float input, float cutoffHz, float q)
            {
                Update(input, cutoffHz, q);
                return _band;
            }

            public float StepHighPass(float input, float cutoffHz, float q)
            {
                float prevLow = _low;
                float prevBand = _band;
                Update(input, cutoffHz, q);
                float damp = Mathf.Clamp(1f / Mathf.Max(0.5f, q), 0.1f, 1.9f);
                return input - prevLow - damp * prevBand;
            }
        }

        /// <summary>
        /// Paul Kellet 3-pole pink noise filter: dramatically warmer & more organic than harsh white noise.
        /// </summary>
        private struct PinkNoiseState
        {
            private uint _rng;
            private float _b0, _b1, _b2;

            public PinkNoiseState(uint seed)
            {
                _rng = seed == 0 ? 0x1234567u : seed;
                _b0 = _b1 = _b2 = 0f;
            }

            public float Next()
            {
                float white = NextWhite(ref _rng);
                _b0 = 0.99765f * _b0 + white * 0.0990460f;
                _b1 = 0.96300f * _b1 + white * 0.2965164f;
                _b2 = 0.57000f * _b2 + white * 1.0526913f;
                return Mathf.Clamp((_b0 + _b1 + _b2 + white * 0.1848f) * 0.25f, -1f, 1f);
            }
        }

        private static float NextWhite(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return ((state & 0xFFFF) / 32767.5f) - 1f;
        }

        /// <summary>
        /// Warm analog soft saturation (avoids harsh digital clipping).
        /// </summary>
        private static float SoftClip(float x)
        {
            // Fast rational tanh approximation in [-1, 1]
            float ax = Mathf.Abs(x);
            if (ax > 2.8f) return x > 0f ? 1f : -1f;
            float x2 = x * x;
            return x * (27f + x2) / (27f + 9f * x2);
        }

        private static void ApplySlapbackDelay(float[] data, int delaySamples, float mix)
        {
            if (data == null || delaySamples <= 0 || delaySamples >= data.Length) return;
            for (int i = delaySamples; i < data.Length; i++)
            {
                data[i] = Mathf.Clamp(data[i] + data[i - delaySamples] * mix, -1f, 1f);
            }
        }

        private static AudioClip MakeClip(string clipName, float[] data)
        {
            var clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
