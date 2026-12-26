using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    internal static class PickupHelper
    {
        public static Vector3 ClampArena(Vector3 p, float px, float py) => new Vector3(
            Mathf.Clamp(p.x, GameManager.ArenaMinX + px, GameManager.ArenaMaxX - px),
            Mathf.Clamp(p.y, GameManager.ArenaMinY + py, GameManager.ArenaMaxY - py), 0f);

        public static SpriteRenderer MakeChildSr(Transform parent, string name, Sprite spr, int order, Vector3 pos, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr; sr.sortingOrder = order;
            return sr;
        }

        public static bool TickRun(out GameManager gm, out float dt, out bool release)
        {
            gm = GameManager.Instance; dt = 0f; release = false;
            if (gm == null) return false;
            if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat) { release = true; return false; }
            if (gm.State != GameState.Playing && gm.State != GameState.BossWarning) return false;
            dt = Time.deltaTime;
            return dt > 0f;
        }

        public static void ReleasePooled<T>(string key, T item) where T : Component
        {
            if (PoolManager.Instance != null) PoolManager.Instance.Release(key, item); else Object.Destroy(item.gameObject);
        }
    }

    public class ExpOrb : MonoBehaviour
    {
        public const string PoolKey = "Enemy.ExpOrb";
        private enum Phase { PopBounce, Idle, Magnet }

        private SpriteRenderer _sr, _haloSr;
        private LaneEnemySpawner _owner;
        private int _exp, _gold;
        private Phase _phase;
        private Vector3 _originPos;
        private Vector2 _scatterOffset;
        private float _phaseTimer, _magnetSpeed, _baseScale = 0.28f;
        private Color _orbColor;
        private bool _isReleased;

        public void Init(Vector3 spawnPos, int exp, int gold, LaneEnemySpawner owner)
        {
            _sr ??= GetComponent<SpriteRenderer>() ?? gameObject.AddComponent<SpriteRenderer>();
            _haloSr ??= PickupHelper.MakeChildSr(transform, "Halo", ProceduralArt.GetGlowSprite(), 14, Vector3.zero, Vector3.one * 2.1f);
            _isReleased = false; _owner = owner; _exp = Mathf.Max(0, exp); _gold = Mathf.Max(0, gold);
            _phase = Phase.PopBounce; _phaseTimer = 0f; _magnetSpeed = 10.5f;
            _originPos = PickupHelper.ClampArena(spawnPos, 0.4f, 0.4f);
            float ang = Random.Range(0f, Mathf.PI * 2f), dist = Random.Range(0.25f, 0.72f);
            _scatterOffset = new Vector2(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist);
            transform.position = _originPos;
            RefreshVisual();
        }

        public void MergeValue(int addExp, int addGold) { _exp += Mathf.Max(0, addExp); _gold += Mathf.Max(0, addGold); RefreshVisual(); }

        private void RefreshVisual()
        {
            bool rich = _exp >= 40 || _gold >= 10;
            _baseScale = rich ? 0.42f : 0.28f;
            _orbColor = rich ? new Color(1f, 0.84f, 0.18f, 1f) : new Color(0.22f, 0.94f, 1f, 1f);
            _sr.sprite = ProceduralArt.GetShape(PlaceholderShape.Diamond, _orbColor, Color.white);
            _sr.color = Color.white; _sr.sortingOrder = 15;
            transform.localScale = Vector3.one * _baseScale;
            if (_haloSr != null) _haloSr.color = new Color(_orbColor.r, _orbColor.g, _orbColor.b, 0.45f);
        }

        private void Update()
        {
            if (_isReleased) return;
            if (!PickupHelper.TickRun(out GameManager gm, out float dt, out bool rel)) { if (rel) ReleaseNow(); return; }
            SideScrollerPlayer player = gm.Player;
            if (player == null) { ReleaseNow(); return; }

            float pickupR = 2.1f * (gm.Save != null ? (1f + gm.Save.GetTalentLevel(TalentType.Magnet) * 0.35f) : 1f);
            float pickupR2 = pickupR * pickupR;
            bool globalMag = gm.GlobalMagnetRemaining > 0f;

            if (_phase == Phase.PopBounce)
            {
                _phaseTimer += dt;
                float t = Mathf.Clamp01(_phaseTimer / 0.40f);
                Vector3 pos = PickupHelper.ClampArena(_originPos + new Vector3(_scatterOffset.x * t, _scatterOffset.y * t + Mathf.Sin(t * Mathf.PI) * 0.48f, 0f), 0.35f, 0.35f);
                transform.position = pos;
                if (_phaseTimer >= 0.16f && (globalMag || ((Vector2)player.transform.position - (Vector2)pos).sqrMagnitude <= pickupR2)) _phase = Phase.Magnet;
                else if (_phaseTimer >= 0.40f) { _originPos = pos; _phase = Phase.Idle; }
            }
            else if (_phase == Phase.Idle)
            {
                _phaseTimer += dt;
                transform.position = _originPos + new Vector3(0f, Mathf.Sin(_phaseTimer * 5.2f) * 0.06f, 0f);
                if (globalMag || ((Vector2)player.transform.position - (Vector2)_originPos).sqrMagnitude <= pickupR2) _phase = Phase.Magnet;
            }
            else
            {
                Vector3 target = player.transform.position, toP = target - transform.position;
                if (toP.sqrMagnitude <= 0.58f * 0.58f)
                {
                    if (_exp > 0) gm.AddExp(_exp);
                    if (_gold > 0) gm.AddGold(_gold);
                    SoundManager.Instance?.PlayExpPickup();
                    VfxManager.Instance?.SpawnBurstSparks(target, _orbColor, 3, 3.8f, 0.20f);
                    ReleaseNow();
                    return;
                }
                _magnetSpeed = Mathf.Min(26f, _magnetSpeed + 26f * dt);
                transform.position += toP.normalized * (_magnetSpeed * dt);
                transform.localScale = Vector3.one * (_baseScale * (1f + 0.14f * Mathf.Sin(Time.time * 16f)));
            }
        }

        public void ReleaseNow()
        {
            if (_isReleased) return;
            _isReleased = true;
            _owner?.UnregisterExpOrb(this); _owner = null;
            PickupHelper.ReleasePooled(PoolKey, this);
        }
    }

    public class SupplyCrate : MonoBehaviour
    {
        public const string PoolKey = "Enemy.SupplyCrate";
        public static readonly List<SupplyCrate> ActiveCrates = new List<SupplyCrate>();
        private static bool _crateArtLoaded;
        private static Sprite _cachedCrateArt;

        private SpriteRenderer _boxSr, _chuteSr, _beaconSr;
        private Transform _boxTransform;
        private LaneEnemySpawner _owner;
        private SupplyDropKind _kind;
        private Vector3 _targetPos;
        private float _dropHeight, _elapsed, _boxBaseScale = 0.92f;
        private bool _landed, _isReleased;
        private Color _bodyColor;

        public float HitRadius => 0.68f;
        public bool IsBroken { get; private set; }

        public void Init(Vector3 targetPos, SupplyDropKind kind, LaneEnemySpawner owner)
        {
            if (_boxTransform == null) { _boxSr = PickupHelper.MakeChildSr(transform, "CrateVisual", null, 26, Vector3.zero, Vector3.one); _boxTransform = _boxSr.transform; }
            _chuteSr ??= PickupHelper.MakeChildSr(_boxTransform, "Parachute", ProceduralArt.GetCircleSprite(), 25, new Vector3(0f, 0.82f, 0f), new Vector3(1.15f, 0.55f, 1f));
            _beaconSr ??= PickupHelper.MakeChildSr(transform, "BeaconRing", ProceduralArt.GetRingSprite(), 7, Vector3.zero, Vector3.one);

            _isReleased = IsBroken = _landed = false; _owner = owner; _kind = kind; _elapsed = 0f;
            _targetPos = PickupHelper.ClampArena(targetPos, 1.4f, 1.1f);
            transform.SetPositionAndRotation(_targetPos, Quaternion.identity);
            transform.localScale = Vector3.one;
            _dropHeight = kind == SupplyDropKind.LuckyBlindBox ? 1.6f : 5.2f;

            (Color body, Color accent, _) = GetCrateTheme(kind); _bodyColor = body;
            if (!_crateArtLoaded) { _crateArtLoaded = true; _cachedCrateArt = Resources.Load<Sprite>("Art/crate_blindbox"); }
            if (_cachedCrateArt != null)
            {
                _boxSr.sprite = _cachedCrateArt;
                float rawH = Mathf.Max(0.1f, _cachedCrateArt.bounds.size.y);
                _boxBaseScale = 1.05f / rawH;
                _chuteSr.transform.localPosition = new Vector3(0f, rawH * 0.65f, 0f);
                _chuteSr.transform.localScale = new Vector3(rawH * 0.95f, rawH * 0.45f, 1f);
            }
            else
            {
                _boxSr.sprite = ProceduralArt.GetShape(PlaceholderShape.Crate, _bodyColor, accent);
                _boxBaseScale = 0.92f;
                _chuteSr.transform.localPosition = new Vector3(0f, 0.82f, 0f);
                _chuteSr.transform.localScale = new Vector3(1.15f, 0.55f, 1f);
            }
            _boxSr.color = Color.white;
            _boxTransform.SetLocalPositionAndRotation(new Vector3(0f, _dropHeight, 0f), Quaternion.identity);
            _boxTransform.localScale = Vector3.one * _boxBaseScale;
            _chuteSr.gameObject.SetActive(true); _chuteSr.color = accent;
            _beaconSr.color = new Color(_bodyColor.r, _bodyColor.g, _bodyColor.b, 0.85f);
            _beaconSr.transform.localScale = Vector3.one * 1.4f;
            if (!ActiveCrates.Contains(this)) ActiveCrates.Add(this);
        }

        private void Update()
        {
            if (_isReleased || IsBroken) return;
            if (!PickupHelper.TickRun(out GameManager gm, out float dt, out bool rel)) { if (rel) ReleaseNow(); return; }

            _elapsed += dt;
            float s7 = Mathf.Sin(_elapsed * 7f), pulse = 1.25f + 0.35f * s7;
            _beaconSr.transform.localScale = new Vector3(pulse, pulse, 1f);
            _beaconSr.color = new Color(_bodyColor.r, _bodyColor.g, _bodyColor.b, 0.45f + 0.35f * s7);

            if (!_landed)
            {
                _dropHeight = Mathf.Max(0f, _dropHeight - 3.6f * dt);
                float sway = Mathf.Sin(_elapsed * 4.5f);
                _boxTransform.SetLocalPositionAndRotation(new Vector3(sway * 0.25f * Mathf.Clamp01(_dropHeight / 3f), _dropHeight, 0f), Quaternion.Euler(0f, 0f, sway * 8f));
                if (_dropHeight <= 0.01f)
                {
                    _landed = true;
                    _boxTransform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    _chuteSr.gameObject.SetActive(false);
                    VfxManager.Instance?.SpawnShockwave(_targetPos, 1.4f, _bodyColor, 0.28f);
                }
            }
            else { float b = 1f + 0.07f * s7; _boxTransform.localScale = new Vector3(_boxBaseScale * b, _boxBaseScale / b, 1f); }

            SideScrollerPlayer p = gm.Player;
            if (p != null && _dropHeight <= 1.2f)
            {
                float td = HitRadius + p.HitRadius + 0.2f;
                if (((Vector2)p.transform.position - (Vector2)transform.position).sqrMagnitude <= td * td) BreakCrate();
            }
        }

        public void BreakCrate()
        {
            if (IsBroken || _isReleased) return;
            IsBroken = true;
            VfxManager.Instance?.SpawnInkSplashDecal(transform.position, new Color(_bodyColor.r, _bodyColor.g, _bodyColor.b, 0.42f), 1.30f, 2.0f);
            VfxManager.Instance?.SpawnShockwave(transform.position, 2.4f, _bodyColor, 0.34f);
            VfxManager.Instance?.SpawnBurstSparks(transform.position, _bodyColor, 14, 6.8f, 0.38f);
            SoundManager.Instance?.PlayExplosion();
            DamagePopup.Spawn(transform.position + new Vector3(0f, 0.6f, 0f), GetCrateTheme(_kind).label, _bodyColor, true);
            GameManager.Instance?.TriggerSupplyDrop(_kind);
            ReleaseNow();
        }

        public void ReleaseNow()
        {
            if (_isReleased) return;
            _isReleased = true;
            ActiveCrates.Remove(this);
            _owner?.UnregisterSupplyCrate(this); _owner = null;
            PickupHelper.ReleasePooled(PoolKey, this);
        }

        private static (Color body, Color accent, string label) GetCrateTheme(SupplyDropKind kind) => kind switch
        {
            SupplyDropKind.ScreenClearSpeaker => (new Color(0.55f, 0.28f, 0.95f), new Color(0.32f, 0.92f, 1f), "清屏音响"),
            SupplyDropKind.RapidFireDrink => (new Color(1f, 0.48f, 0.14f), new Color(1f, 0.92f, 0.32f), "双倍火力"),
            SupplyDropKind.PancakeHeal => (new Color(0.26f, 0.82f, 0.42f), new Color(1f, 0.96f, 0.72f), "煎饼回血"),
            SupplyDropKind.MagnetPulse => (new Color(0.18f, 0.88f, 1f), new Color(1f, 0.28f, 0.42f), "超级磁铁"),
            SupplyDropKind.LuckyBlindBox => (new Color(1f, 0.78f, 0.15f), new Color(1f, 0.30f, 0.62f), "幸运盲盒"),
            _ => (new Color(1f, 0.78f, 0.15f), new Color(1f, 0.30f, 0.62f), "补给空投")
        };
    }

    public class OilBarrel : MonoBehaviour
    {
        public const string PoolKey = "Enemy.OilBarrel";
        public static readonly List<OilBarrel> ActiveBarrels = new List<OilBarrel>();
        private static bool _barrelArtLoaded;
        private static Sprite _cachedBarrelArt;

        private SpriteRenderer _sr, _ringSr;
        private LaneEnemySpawner _owner;
        private float _hp, _elapsed, _baseScale = 1f;
        private bool _isReleased;

        public float HitRadius => 0.65f;
        public bool IsDetonated { get; private set; }

        public void Init(Vector3 pos, LaneEnemySpawner owner)
        {
            _sr ??= PickupHelper.MakeChildSr(transform, "BarrelVisual", null, 24, Vector3.zero, Vector3.one);
            _ringSr ??= PickupHelper.MakeChildSr(transform, "HazardRing", ProceduralArt.GetRingSprite(), 7, new Vector3(0f, -0.15f, 0f), Vector3.one);
            _owner = owner; _isReleased = IsDetonated = false; _hp = 18f; _elapsed = 0f;
            transform.position = PickupHelper.ClampArena(pos, 1.4f, 1.1f);
            transform.localScale = Vector3.one;

            if (!_barrelArtLoaded) { _barrelArtLoaded = true; _cachedBarrelArt = Resources.Load<Sprite>("Art/prop_oil_barrel"); }
            if (_cachedBarrelArt != null) { _sr.sprite = _cachedBarrelArt; _baseScale = 1.15f / Mathf.Max(0.1f, _cachedBarrelArt.bounds.size.y); }
            else { _sr.sprite = ProceduralArt.GetShape(PlaceholderShape.Crate, new Color(0.95f, 0.22f, 0.22f), new Color(1f, 0.85f, 0.16f)); _baseScale = 0.92f; }

            _sr.color = Color.white;
            _sr.transform.localScale = Vector3.one * _baseScale;
            _sr.transform.localRotation = Quaternion.Euler(CameraFollow2D.StandeeTiltX, 0f, 0f);
            _ringSr.color = new Color(1f, 0.32f, 0.18f, 0.72f);
            if (!ActiveBarrels.Contains(this)) ActiveBarrels.Add(this);
        }

        public void TakeHit(float damage)
        {
            if (IsDetonated || _isReleased) return;
            _hp -= Mathf.Max(10f, damage);
            _sr.transform.localScale = new Vector3(_baseScale * 1.25f, _baseScale * 0.80f, 1f);
            VfxManager.Instance?.SpawnBurstSparks(transform.position, new Color(1f, 0.65f, 0.16f), 4, 4.2f, 0.18f);
            if (_hp <= 0f) Detonate(false);
        }

        public void Detonate(bool isChain)
        {
            if (IsDetonated || _isReleased) return;
            IsDetonated = true;

            Vector3 center = transform.position;
            GameManager gm = GameManager.Instance;
            int radarLv = gm?.Save != null ? gm.Save.GetTalentLevel(TalentType.Radar) : 0;
            float blastR = 4.2f + radarLv * 0.28f;
            float stageScale = gm?.CurrentStage != null ? (1f + (gm.CurrentStage.stageIndex - 1) * 0.55f) : 1f;
            float blastDmg = (195f + radarLv * 30f) * stageScale * (gm?.Player?.Stats != null ? gm.Player.Stats.DamageMult : 1f);

            Color fireOrange = new Color(1f, 0.42f, 0.12f), fireGold = new Color(1f, 0.86f, 0.22f);
            VfxManager.Instance?.SpawnInkSplashDecal(center, new Color(1f, 0.34f, 0.12f, 0.44f), 2.1f, 2.4f);
            VfxManager.Instance?.SpawnShockwave(center, blastR, fireOrange, 0.40f);
            VfxManager.Instance?.SpawnShockwave(center, blastR * 0.68f, fireGold, 0.28f);
            VfxManager.Instance?.SpawnBurstSparks(center, fireOrange, 18, 8.6f, 0.42f);
            SoundManager.Instance?.PlayExplosion();
            DamagePopup.Spawn(center + new Vector3(0f, 0.85f, 0f), isChain ? "连环爆破!" : "油桶爆破!", fireGold, true);

            if (gm != null)
            {
                gm.TriggerHitstop(0.032f, 0.18f, 0.24f);
                gm.CameraRig?.PunchFov(-2.0f, 0.16f);
                if (gm.Spawner != null)
                {
                    IReadOnlyList<EnemyBase> enemies = gm.Spawner.ActiveEnemies;
                    for (int i = enemies.Count - 1; i >= 0; i--)
                    {
                        EnemyBase e = enemies[i];
                        if (e == null || e.IsDead) continue;
                        Vector2 d = (Vector2)e.transform.position - (Vector2)center;
                        float r = blastR + e.HitRadius;
                        if (d.sqrMagnitude <= r * r) { e.ApplyBurn(4.0f, blastDmg * 0.08f); e.TakeDamage2D(blastDmg, true, (d.sqrMagnitude > 0.001f ? d.normalized : Vector2.right) * 6.2f, 0f, 0.35f); }
                    }
                }
            }

            float chainR2 = (blastR + 0.8f) * (blastR + 0.8f);
            for (int i = ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel o = ActiveBarrels[i];
                if (o != null && o != this && !o.IsDetonated && ((Vector2)o.transform.position - (Vector2)center).sqrMagnitude <= chainR2) o.Detonate(true);
            }
            ReleaseNow();
        }

        private void Update()
        {
            if (_isReleased || IsDetonated) return;
            if (!PickupHelper.TickRun(out _, out float dt, out bool rel)) { if (rel) ReleaseNow(); return; }
            _elapsed += dt;
            _sr.transform.localScale = Vector3.Lerp(_sr.transform.localScale, Vector3.one * _baseScale, Mathf.Clamp01(dt * 12f));
            float s = Mathf.Sin(_elapsed * 6.5f), pulse = 1.20f + 0.22f * s;
            _ringSr.transform.localScale = new Vector3(pulse, pulse * 0.65f, 1f);
            _ringSr.color = new Color(1f, 0.30f, 0.16f, 0.42f + 0.32f * s);
        }

        public void ReleaseNow()
        {
            if (_isReleased) return;
            _isReleased = true;
            ActiveBarrels.Remove(this);
            _owner?.UnregisterOilBarrel(this); _owner = null;
            PickupHelper.ReleasePooled(PoolKey, this);
        }
    }
}
