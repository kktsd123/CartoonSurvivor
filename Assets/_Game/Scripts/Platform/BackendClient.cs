using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace CartoonSurvivor
{
    #region Backend DTOs (JsonUtility-compatible, matches API_CONTRACT.md)

    [Serializable]
    public class SaveDataDto
    {
        public int unlockedStage = 1;
        public int gold;
        public int[] talentLevels = new int[SaveData.TalentCount];
        public int[] ownedWeapons = new int[] { 0 };
        public int equippedWeapon = 0;
        public int[] ownedSkills = new int[] { 0 };
        public int equippedSkill = 0;
        public int[] skillLevels = new int[] { 1, 0, 0, 0 };
        public bool firstRunTrialDone = false;
        public int version = 1;
    }

    [Serializable]
    public class SaveHolderDto { public SaveDataDto save; }

    [Serializable]
    public class SaveResponseDto { public int code; public string message; public SaveHolderDto data; }

    [Serializable]
    public class WxLoginRequestDto { public string code; public string nickname; public string avatarUrl; }

    [Serializable]
    public class WxLoginDataDto { public string token; public int expiresIn; public bool isNewUser; public SaveDataDto save; }

    [Serializable]
    public class WxLoginResponseDto { public int code; public string message; public WxLoginDataDto data; }

    [Serializable]
    public class TalentUpgradeRequestDto { public int talentIndex; }

    [Serializable]
    public class TalentUpgradeDataDto
    {
        public SaveDataDto save;
        public int talentIndex;
        public int newLevel;
        public int cost;
        public int nextCost;
    }

    [Serializable]
    public class TalentUpgradeResponseDto { public int code; public string message; public TalentUpgradeDataDto data; }

    [Serializable]
    public class WeaponBuyRequestDto { public int weaponId; }

    [Serializable]
    public class WeaponBuyDataDto { public SaveDataDto save; public int weaponId; public int cost; }

    [Serializable]
    public class WeaponBuyResponseDto { public int code; public string message; public WeaponBuyDataDto data; }

    [Serializable]
    public class WeaponEquipRequestDto { public int weaponId; }

    [Serializable]
    public class WeaponEquipDataDto { public SaveDataDto save; public int weaponId; }

    [Serializable]
    public class WeaponEquipResponseDto { public int code; public string message; public WeaponEquipDataDto data; }

    [Serializable]
    public class SkillBuyRequestDto { public int skillId; }

    [Serializable]
    public class SkillBuyDataDto { public SaveDataDto save; public int skillId; public int cost; }

    [Serializable]
    public class SkillBuyResponseDto { public int code; public string message; public SkillBuyDataDto data; }

    [Serializable]
    public class SkillEquipRequestDto { public int skillId; }

    [Serializable]
    public class SkillEquipDataDto { public SaveDataDto save; public int skillId; }

    [Serializable]
    public class SkillEquipResponseDto { public int code; public string message; public SkillEquipDataDto data; }

    [Serializable]
    public class SkillUpgradeRequestDto { public int skillId; }

    [Serializable]
    public class SkillUpgradeDataDto
    {
        public SaveDataDto save;
        public int skillId;
        public int newLevel;
        public int cost;
        public int nextCost;
    }

    [Serializable]
    public class SkillUpgradeResponseDto { public int code; public string message; public SkillUpgradeDataDto data; }

    [Serializable]
    public class RunStartRequestDto { public int stageIndex; }

    [Serializable]
    public class RunStartDataDto { public string runId; public long serverTime; }

    [Serializable]
    public class RunStartResponseDto { public int code; public string message; public RunStartDataDto data; }

    [Serializable]
    public class RunFinishRequestDto
    {
        public string runId;
        public int stageIndex;
        public bool victory;
        public float elapsedSeconds;
        public int kills;
        public int collectedGold;
        public bool usedRevive;
        public int clearedWaves;
    }

    [Serializable]
    public class RunRewardDto
    {
        public string runId;
        public int stageIndex;
        public bool victory;
        public int elapsedSeconds;
        public int kills;
        public int collectedGold;
        public int clearGold;
        public int totalGold;
        public bool goldCapped;
        public int newlyUnlockedStage;
        public bool doubleGoldAvailable;
    }

    [Serializable]
    public class RunFinishDataDto { public RunRewardDto reward; public SaveDataDto save; }

    [Serializable]
    public class RunFinishResponseDto { public int code; public string message; public RunFinishDataDto data; }

    [Serializable]
    public class AdRewardRequestDto { public string placement; public string runId; }

    [Serializable]
    public class AdRewardDataDto { public string placement; public bool granted; public int bonusGold; public SaveDataDto save; }

    [Serializable]
    public class AdRewardResponseDto { public int code; public string message; public AdRewardDataDto data; }

    [Serializable]
    public class AdUnitDto { public string placement; public string adUnitId; }

    [Serializable]
    public class RemoteConfigDataDto
    {
        public string minClientVersion;
        public bool adsEnabled = true;
        public AdUnitDto[] adUnits;
        public string notice;
    }

    [Serializable]
    public class RemoteConfigResponseDto { public int code; public string message; public RemoteConfigDataDto data; }

    [Serializable]
    public class LeaderboardEntryDto
    {
        public int rank;
        public string nickname;
        public string avatarUrl;
        public int unlockedStage;
        public int totalKills;
        public int bestClearSeconds;
        public bool isMe;
    }

    [Serializable]
    public class LeaderboardDataDto
    {
        public LeaderboardEntryDto[] entries;
        public int myRank;
        public LeaderboardEntryDto me;
    }

    [Serializable]
    public class LeaderboardResponseDto { public int code; public string message; public LeaderboardDataDto data; }

    #endregion

    /// <summary>
    /// Thin HTTP client for CartoonSurvivorServer (/api/v1/*) with clean offline fallback.
    /// </summary>
    public class BackendClient : MonoBehaviour
    {
        private const string DevCodePrefKey = "cartoon_survivor_dev_code_v1";

        [Header("Backend Endpoint")]
        public string BaseUrl = "http://127.0.0.1:3000";
        public float RequestTimeoutSeconds = 8f;

        public bool IsOnline { get; private set; }
        public bool IsLoggedIn => !string.IsNullOrEmpty(Token);
        public string Token { get; private set; }
        public bool AdsEnabled { get; private set; } = true;
        public string RemoteNotice { get; private set; } = string.Empty;
        public string ActiveRunId { get; private set; }
        public string LastFinishedRunId { get; private set; }

        private readonly Dictionary<string, string> _adUnitIds = new Dictionary<string, string>();
        private bool _runFinishSubmitted;

        public string GetAdUnitId(string placement)
        {
            if (string.IsNullOrEmpty(placement)) return string.Empty;
            return _adUnitIds.TryGetValue(placement, out string id) ? id : string.Empty;
        }

        public void Bootstrap(SaveData localSave, Action<SaveDataDto> onAuthoritativeSave, Action onRemoteConfigReady)
        {
            StartCoroutine(BootstrapRoutine(localSave, onAuthoritativeSave, onRemoteConfigReady));
        }

        private IEnumerator BootstrapRoutine(SaveData localSave, Action<SaveDataDto> onAuthoritativeSave, Action onRemoteConfigReady)
        {
            // 1. Fetch remote config (public endpoint, controls adsEnabled review switch).
            yield return GetJson<RemoteConfigResponseDto>("/api/v1/config/remote", res =>
            {
                if (res != null && res.code == 0 && res.data != null)
                {
                    AdsEnabled = res.data.adsEnabled;
                    RemoteNotice = res.data.notice ?? string.Empty;
                    _adUnitIds.Clear();
                    if (res.data.adUnits != null)
                    {
                        for (int i = 0; i < res.data.adUnits.Length; i++)
                        {
                            AdUnitDto u = res.data.adUnits[i];
                            if (u != null && !string.IsNullOrEmpty(u.placement))
                            {
                                _adUnitIds[u.placement] = u.adUnitId ?? string.Empty;
                            }
                        }
                    }
                    IsOnline = true;
                    onRemoteConfigReady?.Invoke();
                }
            });

            // 2. Login via wx-login (uses persistent dev mock code outside WeChat runtime).
            string loginCode = GetOrCreateLoginCode();
            var loginReq = new WxLoginRequestDto
            {
                code = loginCode,
                nickname = "街头潮鸡",
                avatarUrl = string.Empty
            };

            SaveDataDto serverSave = null;
            yield return PostJson<WxLoginRequestDto, WxLoginResponseDto>("/api/v1/auth/wx-login", loginReq, res =>
            {
                if (res != null && res.code == 0 && res.data != null && !string.IsNullOrEmpty(res.data.token))
                {
                    Token = res.data.token;
                    IsOnline = true;
                    serverSave = res.data.save;
                    Debug.Log($"[BackendClient] Logged in (isNew={res.data.isNewUser}, ver={serverSave?.version ?? 0}, gold={serverSave?.gold ?? 0})");
                }
            });

            if (!IsLoggedIn || serverSave == null)
            {
                Debug.LogWarning("[BackendClient] Offline fallback active (backend unreachable or login rejected).");
                yield break;
            }

            // 3. Reconcile offline progress if local save has strictly more progress than fresh server save.
            bool localAhead = localSave != null &&
                              (localSave.unlockedStage > serverSave.unlockedStage ||
                               localSave.gold > serverSave.gold ||
                               SumTalents(localSave.talentLevels) > SumTalents(serverSave.talentLevels));

            if (localAhead && localSave.version == serverSave.version)
            {
                SaveDataDto syncReq = ToDto(localSave);
                syncReq.version = serverSave.version;
                yield return PostJson<SaveDataDto, SaveResponseDto>("/api/v1/save/sync", syncReq, syncRes =>
                {
                    if (syncRes != null && syncRes.data != null && syncRes.data.save != null)
                    {
                        serverSave = syncRes.data.save;
                    }
                });
            }

            onAuthoritativeSave?.Invoke(serverSave);
        }

        public void StartRun(int stageIndex, Action<string> onStarted = null)
        {
            ActiveRunId = null;
            LastFinishedRunId = null;
            _runFinishSubmitted = false;
            if (!IsLoggedIn) return;

            StartCoroutine(PostJson<RunStartRequestDto, RunStartResponseDto>(
                "/api/v1/run/start",
                new RunStartRequestDto { stageIndex = stageIndex },
                res =>
                {
                    if (res != null && res.code == 0 && res.data != null && !string.IsNullOrEmpty(res.data.runId))
                    {
                        ActiveRunId = res.data.runId;
                        onStarted?.Invoke(ActiveRunId);
                    }
                    else if (res != null)
                    {
                        Debug.LogWarning($"[BackendClient] run/start rejected: code={res.code} msg={res.message}");
                    }
                }));
        }

        public void FinishRun(
            int stageIndex,
            bool victory,
            float elapsedSeconds,
            int kills,
            int collectedGold,
            bool usedRevive,
            Action<RunFinishResponseDto> onDone = null,
            int clearedWaves = 0)
        {
            if (!IsLoggedIn || string.IsNullOrEmpty(ActiveRunId) || _runFinishSubmitted)
            {
                onDone?.Invoke(null);
                return;
            }

            _runFinishSubmitted = true;
            string runId = ActiveRunId;
            LastFinishedRunId = runId;

            var req = new RunFinishRequestDto
            {
                runId = runId,
                stageIndex = stageIndex,
                victory = victory,
                elapsedSeconds = Mathf.Max(0.1f, elapsedSeconds),
                kills = Mathf.Max(0, kills),
                collectedGold = Mathf.Max(0, collectedGold),
                usedRevive = usedRevive,
                clearedWaves = Mathf.Max(0, clearedWaves)
            };

            StartCoroutine(PostJson<RunFinishRequestDto, RunFinishResponseDto>("/api/v1/run/finish", req, res =>
            {
                if (res != null && res.code != 0)
                {
                    Debug.LogWarning($"[BackendClient] run/finish code={res.code} msg={res.message}");
                }
                onDone?.Invoke(res);
            }));
        }

        public void UpgradeTalent(int talentIndex, Action<TalentUpgradeResponseDto> onDone)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(PostJson<TalentUpgradeRequestDto, TalentUpgradeResponseDto>(
                "/api/v1/talent/upgrade",
                new TalentUpgradeRequestDto { talentIndex = talentIndex },
                res => onDone?.Invoke(res)));
        }

        public void BuyWeapon(int weaponId, Action<WeaponBuyResponseDto> onDone)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(PostJson<WeaponBuyRequestDto, WeaponBuyResponseDto>(
                "/api/v1/weapon/buy",
                new WeaponBuyRequestDto { weaponId = weaponId },
                res => onDone?.Invoke(res)));
        }

        public void EquipWeapon(int weaponId, Action<WeaponEquipResponseDto> onDone)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(PostJson<WeaponEquipRequestDto, WeaponEquipResponseDto>(
                "/api/v1/weapon/equip",
                new WeaponEquipRequestDto { weaponId = weaponId },
                res => onDone?.Invoke(res)));
        }

        public void BuySkill(int skillId, Action<SkillBuyResponseDto> onDone)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(PostJson<SkillBuyRequestDto, SkillBuyResponseDto>(
                "/api/v1/skill/buy",
                new SkillBuyRequestDto { skillId = skillId },
                res => onDone?.Invoke(res)));
        }

        public void EquipSkill(int skillId, Action<SkillEquipResponseDto> onDone)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(PostJson<SkillEquipRequestDto, SkillEquipResponseDto>(
                "/api/v1/skill/equip",
                new SkillEquipRequestDto { skillId = skillId },
                res => onDone?.Invoke(res)));
        }

        public void UpgradeSkill(int skillId, Action<SkillUpgradeResponseDto> onDone)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(PostJson<SkillUpgradeRequestDto, SkillUpgradeResponseDto>(
                "/api/v1/skill/upgrade",
                new SkillUpgradeRequestDto { skillId = skillId },
                res => onDone?.Invoke(res)));
        }

        public void SyncSave(SaveData save, Action<SaveResponseDto> onDone = null)
        {
            if (!IsLoggedIn || save == null)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(PostJson<SaveDataDto, SaveResponseDto>(
                "/api/v1/save/sync",
                ToDto(save),
                res => onDone?.Invoke(res)));
        }

        public void ReportAdReward(string placement, string runId, Action<AdRewardResponseDto> onDone = null)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            var req = new AdRewardRequestDto
            {
                placement = placement,
                runId = runId ?? string.Empty
            };

            StartCoroutine(PostJson<AdRewardRequestDto, AdRewardResponseDto>("/api/v1/ad/reward", req, res =>
            {
                if (res != null && res.code != 0)
                {
                    Debug.LogWarning($"[BackendClient] ad/reward({placement}) code={res.code} msg={res.message}");
                }
                onDone?.Invoke(res);
            }));
        }

        public void FetchLeaderboard(int limit, Action<LeaderboardResponseDto> onDone)
        {
            if (!IsLoggedIn)
            {
                onDone?.Invoke(null);
                return;
            }

            int clamped = Mathf.Clamp(limit, 1, 100);
            StartCoroutine(GetJson<LeaderboardResponseDto>($"/api/v1/leaderboard?limit={clamped}", onDone));
        }

        public static void ApplyDtoToSave(SaveDataDto dto, SaveData target)
        {
            if (dto == null || target == null) return;
            target.unlockedStage = Mathf.Clamp(dto.unlockedStage, 1, SaveData.MaxStageCount);
            target.gold = Mathf.Max(0, dto.gold);
            target.version = Mathf.Max(1, dto.version);
            if (dto.talentLevels != null && dto.talentLevels.Length > 0)
            {
                if (target.talentLevels == null || target.talentLevels.Length < SaveData.TalentCount)
                {
                    target.talentLevels = new int[SaveData.TalentCount];
                }
                int len = Mathf.Min(dto.talentLevels.Length, SaveData.TalentCount);
                for (int i = 0; i < SaveData.TalentCount; i++)
                {
                    target.talentLevels[i] = i < len ? Mathf.Max(0, dto.talentLevels[i]) : 0;
                }
            }
            if (dto.ownedWeapons != null && dto.ownedWeapons.Length > 0)
            {
                target.ownedWeapons = (int[])dto.ownedWeapons.Clone();
            }
            target.equippedWeapon = Mathf.Clamp(dto.equippedWeapon, 0, SaveData.PrimaryWeaponCount - 1);
            if (dto.ownedSkills != null && dto.ownedSkills.Length > 0)
            {
                target.ownedSkills = (int[])dto.ownedSkills.Clone();
            }
            target.equippedSkill = Mathf.Clamp(dto.equippedSkill, 0, SaveData.TacticalSkillCount - 1);
            if (dto.skillLevels != null && dto.skillLevels.Length > 0)
            {
                if (target.skillLevels == null || target.skillLevels.Length < SaveData.TacticalSkillCount)
                {
                    target.skillLevels = new int[SaveData.TacticalSkillCount];
                }
                int len = Mathf.Min(dto.skillLevels.Length, SaveData.TacticalSkillCount);
                for (int i = 0; i < SaveData.TacticalSkillCount; i++)
                {
                    target.skillLevels[i] = i < len ? Mathf.Max(0, dto.skillLevels[i]) : 0;
                }
            }
            target.firstRunTrialDone = dto.firstRunTrialDone;
            target.EnsureValid();
        }

        private static SaveDataDto ToDto(SaveData save)
        {
            save.EnsureValid();
            var dto = new SaveDataDto
            {
                unlockedStage = save.unlockedStage,
                gold = save.gold,
                version = Mathf.Max(1, save.version),
                talentLevels = new int[SaveData.TalentCount],
                ownedWeapons = (int[])save.ownedWeapons.Clone(),
                equippedWeapon = save.equippedWeapon,
                ownedSkills = (int[])save.ownedSkills.Clone(),
                equippedSkill = save.equippedSkill,
                skillLevels = new int[SaveData.TacticalSkillCount],
                firstRunTrialDone = save.firstRunTrialDone
            };
            Array.Copy(save.talentLevels, dto.talentLevels, SaveData.TalentCount);
            Array.Copy(save.skillLevels, dto.skillLevels, SaveData.TacticalSkillCount);
            return dto;
        }

        private static int SumTalents(int[] levels)
        {
            if (levels == null) return 0;
            int sum = 0;
            for (int i = 0; i < levels.Length; i++) sum += levels[i];
            return sum;
        }

        private static string GetOrCreateLoginCode()
        {
            // shortcut: WeChat runtime uses mock code until WeChatWASM.WX.Login SDK is imported.
            string saved = PlayerPrefs.GetString(DevCodePrefKey, string.Empty);
            if (string.IsNullOrEmpty(saved))
            {
                saved = "dev_" + Guid.NewGuid().ToString("N").Substring(0, 12);
                PlayerPrefs.SetString(DevCodePrefKey, saved);
                PlayerPrefs.Save();
            }
            return saved;
        }

        private IEnumerator PostJson<TReq, TRes>(string path, TReq body, Action<TRes> onDone)
        {
            string url = BaseUrl.TrimEnd('/') + path;
            byte[] payload = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));

            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(Token))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + Token);
                }
                req.timeout = Mathf.Max(2, Mathf.RoundToInt(RequestTimeoutSeconds));

                yield return req.SendWebRequest();

                string text = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (req.result == UnityWebRequest.Result.ConnectionError || string.IsNullOrEmpty(text))
                {
                    onDone?.Invoke(default);
                    yield break;
                }

                TRes parsed = default;
                try
                {
                    parsed = JsonUtility.FromJson<TRes>(text);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[BackendClient] Failed to parse POST {path}: {ex.Message}");
                }
                onDone?.Invoke(parsed);
            }
        }

        private IEnumerator GetJson<TRes>(string path, Action<TRes> onDone)
        {
            string url = BaseUrl.TrimEnd('/') + path;
            using (var req = UnityWebRequest.Get(url))
            {
                if (!string.IsNullOrEmpty(Token))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + Token);
                }
                req.timeout = Mathf.Max(2, Mathf.RoundToInt(RequestTimeoutSeconds));

                yield return req.SendWebRequest();

                string text = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (req.result == UnityWebRequest.Result.ConnectionError || string.IsNullOrEmpty(text))
                {
                    onDone?.Invoke(default);
                    yield break;
                }

                TRes parsed = default;
                try
                {
                    parsed = JsonUtility.FromJson<TRes>(text);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[BackendClient] Failed to parse GET {path}: {ex.Message}");
                }
                onDone?.Invoke(parsed);
            }
        }
    }
}
