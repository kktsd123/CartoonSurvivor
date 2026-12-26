using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// Pooled audio engine loading real Resources/Audio/*.ogg assets with WebGL-safe volume/pitch guards,
    /// pentatonic pickup combos, and first-gesture browser BGM unlock.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }
        public bool IsMuted { get; private set; }

        private const int SourcePoolSize = 14;
        private static readonly float[] PickupPitches = { 1.000f, 1.122f, 1.260f, 1.498f, 1.682f, 2.000f, 2.245f, 2.520f };
        private static readonly float[] SkillPitches = { 1.06f, 0.92f, 1.14f, 0.86f };

        private static readonly (string key, string fallback)[] SfxDefs =
        {
            ("sfx_boba", null), ("sfx_rifle", "sfx_boba"), ("sfx_minigun", "sfx_boba"), ("sfx_bolt", "sfx_boba"),
            ("sfx_hit", "sfx_boba"), ("sfx_crit", "sfx_hit"), ("sfx_explosion", "sfx_hit"), ("sfx_barrett", "sfx_explosion"),
            ("sfx_shockwave", "sfx_explosion"), ("sfx_dash", "sfx_shockwave"), ("sfx_ultimate", "sfx_explosion"),
            ("sfx_weapon_switch", "sfx_hit"), ("sfx_skill_activate", "sfx_crit"), ("sfx_soda", "sfx_shockwave"),
            ("sfx_skate", "sfx_dash"), ("sfx_pickup", "sfx_crit"), ("sfx_player_hit", "sfx_hit"),
            ("sfx_click", "sfx_weapon_switch"), ("sfx_levelup", "sfx_skill_activate"),
            ("sfx_boss_warn", "sfx_shockwave"), ("sfx_victory", "sfx_skill_activate"), ("sfx_defeat", "sfx_shockwave")
        };

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private AudioSource[] _sources;
        private AudioSource _bgmSource;
        private int _nextSource, _pickupCombo;
        private string _currentBgm;
        private float _bgmTargetVol = 0.36f;
        private bool _bgmUnlocked;
        private float _lastShoot = -10f, _lastHit = -10f, _lastExp = -10f, _lastWave = -10f, _lastPick = -10f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _sources = new AudioSource[SourcePoolSize];
            for (int i = 0; i < SourcePoolSize; i++) _sources[i] = AddSource(false, 0.5f);
            _bgmSource = AddSource(true, 0.32f);
            foreach (var (key, fb) in SfxDefs)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + key);
                if (clip != null) EnsureLoaded(clip);
                else if (fb != null) _clips.TryGetValue(fb, out clip);
                _clips[key] = clip;
            }
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            if (IsMuted || _bgmSource == null || _bgmSource.clip == null || _bgmUnlocked) return;
            if (!Input.GetMouseButtonDown(0) && Input.touchCount <= 0 && !Input.anyKeyDown) return;
            _bgmUnlocked = true;
            EnsureLoaded(_bgmSource.clip);
            if (!_bgmSource.isPlaying) { _bgmSource.volume = _bgmTargetVol; _bgmSource.Play(); }
        }

        private AudioSource AddSource(bool loop, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 1f; s.maxDistance = 500f;
            s.bypassEffects = s.bypassListenerEffects = s.bypassReverbZones = true;
            s.volume = vol; s.pitch = 1f; s.mute = IsMuted;
            return s;
        }

        private static void EnsureLoaded(AudioClip clip)
        {
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        public void PlayBgm(string resourceName, float volume = 0.36f)
        {
            if (string.IsNullOrEmpty(resourceName) || _bgmSource == null) return;
            _bgmTargetVol = volume;
            if (_currentBgm != resourceName || _bgmSource.clip == null)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + resourceName);
                if (clip == null) return;
                _currentBgm = resourceName;
                _bgmSource.clip = clip;
            }
            EnsureLoaded(_bgmSource.clip);
            _bgmSource.volume = volume;
            _bgmSource.mute = IsMuted;
            if (!_bgmSource.isPlaying) _bgmSource.Play();
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            if (_sources != null)
                for (int i = 0; i < _sources.Length; i++)
                    if (_sources[i] != null) _sources[i].mute = IsMuted;
            if (_bgmSource != null) _bgmSource.mute = IsMuted;
            if (!IsMuted) PlayButtonClick();
        }

        public void PlayPrimaryShoot(PrimaryWeaponType weapon)
        {
            float gap = weapon == PrimaryWeaponType.Minigun ? 0.048f : (weapon == PrimaryWeaponType.Barrett ? 0.14f : 0.055f);
            if (!CanPlay(ref _lastShoot, gap)) return;
            if (weapon == PrimaryWeaponType.Rifle) PlayKey("sfx_rifle", Random.Range(0.28f, 0.35f), Random.Range(0.95f, 1.07f));
            else if (weapon == PrimaryWeaponType.Minigun) PlayKey("sfx_minigun", Random.Range(0.24f, 0.30f), Random.Range(0.92f, 1.10f));
            else if (weapon == PrimaryWeaponType.Barrett) PlayKey("sfx_barrett", 0.56f, Random.Range(0.96f, 1.04f));
            else PlayKey("sfx_boba", Random.Range(0.26f, 0.33f), Random.Range(0.94f, 1.08f));
        }

        public void PlayShoot(WeaponType type)
        {
            if (!CanPlay(ref _lastShoot, type == WeaponType.BobaGatling ? 0.058f : 0.045f)) return;
            if (type == WeaponType.BobaGatling) PlayKey("sfx_boba", Random.Range(0.24f, 0.30f), Random.Range(0.92f, 1.10f));
            else if (type == WeaponType.SodaGrenade) PlayKey("sfx_soda", Random.Range(0.32f, 0.38f), Random.Range(1.18f, 1.30f));
            else if (type == WeaponType.NeonSkateboard) PlayKey("sfx_skate", Random.Range(0.30f, 0.36f), Random.Range(1.06f, 1.20f));
            else if (type == WeaponType.PowerBankBolt) PlayKey("sfx_bolt", Random.Range(0.34f, 0.40f), Random.Range(0.90f, 1.12f));
        }

        public void PlayHit(bool isCrit)
        {
            if (!CanPlay(ref _lastHit, isCrit ? 0.042f : 0.052f)) return;
            PlayKey(isCrit ? "sfx_crit" : "sfx_hit", isCrit ? Random.Range(0.36f, 0.42f) : Random.Range(0.24f, 0.30f),
                isCrit ? Random.Range(0.95f, 1.08f) : Random.Range(0.88f, 1.14f));
        }

        public void PlayExplosion() { if (CanPlay(ref _lastExp, 0.075f)) PlayKey("sfx_explosion", Random.Range(0.46f, 0.54f), Random.Range(0.94f, 1.06f)); }
        public void PlayShockwave() { if (CanPlay(ref _lastWave, 0.09f)) PlayKey("sfx_shockwave", 0.42f, Random.Range(0.94f, 1.06f)); }
        public void PlayDash() => PlayKey("sfx_dash", 0.42f, Random.Range(0.94f, 1.08f));
        public void PlayLevelUp() => PlayKey("sfx_levelup", 0.50f, 1.22f);
        public void PlayBossWarning() => PlayKey("sfx_boss_warn", 0.50f, 0.68f);
        public void PlayPlayerHit() => PlayKey("sfx_player_hit", 0.48f, Random.Range(0.72f, 0.82f));
        public void PlayButtonClick() => PlayKey("sfx_click", 0.28f, Random.Range(1.25f, 1.38f));
        public void PlayVictory() => PlayKey("sfx_victory", 0.52f, 1.14f);
        public void PlayDefeat() => PlayKey("sfx_defeat", 0.46f, 0.62f);
        public void PlayUltimate() => PlayKey("sfx_ultimate", 0.60f, 1f);
        public void PlayWeaponSwitch() => PlayKey("sfx_weapon_switch", 0.44f, Random.Range(0.95f, 1.06f));
        public void PlayTacticalSkill(TacticalSkillType skill) => PlayKey("sfx_skill_activate", 0.52f, SkillPitches[Mathf.Clamp((int)skill, 0, SkillPitches.Length - 1)]);

        public void PlayExpPickup()
        {
            float now = Time.unscaledTime;
            if (now - _lastPick < 0.040f) return;
            _pickupCombo = (now - _lastPick <= 0.48f) ? Mathf.Min(_pickupCombo + 1, PickupPitches.Length - 1) : 0;
            _lastPick = now;
            PlayKey("sfx_pickup", 0.22f, PickupPitches[_pickupCombo] * Random.Range(0.985f, 1.015f));
        }

        private static bool CanPlay(ref float lastTime, float minGap)
        {
            float now = Time.unscaledTime;
            if (now - lastTime < minGap) return false;
            lastTime = now;
            return true;
        }

        private void PlayKey(string key, float volume, float pitch)
        {
            if (IsMuted || !_clips.TryGetValue(key, out AudioClip clip) || clip == null || _sources == null || _sources.Length == 0) return;
            float vol = (float.IsNaN(volume) || float.IsInfinity(volume)) ? 0.35f : Mathf.Clamp(volume, 0.01f, 1f);
            float pit = (float.IsNaN(pitch) || float.IsInfinity(pitch)) ? 1f : Mathf.Clamp(pitch, 0.5f, 2.5f);
            for (int i = 0; i < _sources.Length; i++)
            {
                int idx = (_nextSource + i) % _sources.Length;
                var s = _sources[idx];
                if (s != null && !s.isPlaying)
                {
                    _nextSource = (idx + 1) % _sources.Length;
                    s.clip = clip; s.volume = vol; s.pitch = pit; s.mute = IsMuted; s.Play();
                    return;
                }
            }
            var fb = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Length;
            if (fb != null) { fb.mute = IsMuted; fb.PlayOneShot(clip, vol); }
        }
    }
}
