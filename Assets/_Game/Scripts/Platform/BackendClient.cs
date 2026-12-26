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
        public int unlockedStage = 1, gold, equippedWeapon, equippedSkill, version = 1;
        public int[] talentLevels = new int[SaveData.TalentCount], ownedWeapons = { 0 }, ownedSkills = { 0 }, skillLevels = { 1, 0, 0, 0 };
        public bool firstRunTrialDone;
    }

    [Serializable] public class SaveHolderDto { public SaveDataDto save; }
    [Serializable] public class SaveResponseDto { public int code; public string message; public SaveHolderDto data; }
    [Serializable] public class WxLoginRequestDto { public string code, nickname, avatarUrl; }
    [Serializable] public class WxLoginDataDto { public string token; public int expiresIn; public bool isNewUser; public SaveDataDto save; }
    [Serializable] public class WxLoginResponseDto { public int code; public string message; public WxLoginDataDto data; }
    [Serializable] public class TalentUpgradeRequestDto { public int talentIndex; }
    [Serializable] public class TalentUpgradeDataDto { public SaveDataDto save; public int talentIndex, newLevel, cost, nextCost; }
    [Serializable] public class TalentUpgradeResponseDto { public int code; public string message; public TalentUpgradeDataDto data; }
    [Serializable] public class WeaponBuyRequestDto { public int weaponId; }
    [Serializable] public class WeaponBuyDataDto { public SaveDataDto save; public int weaponId, cost; }
    [Serializable] public class WeaponBuyResponseDto { public int code; public string message; public WeaponBuyDataDto data; }
    [Serializable] public class WeaponEquipRequestDto { public int weaponId; }
    [Serializable] public class WeaponEquipDataDto { public SaveDataDto save; public int weaponId; }
    [Serializable] public class WeaponEquipResponseDto { public int code; public string message; public WeaponEquipDataDto data; }
    [Serializable] public class SkillBuyRequestDto { public int skillId; }
    [Serializable] public class SkillBuyDataDto { public SaveDataDto save; public int skillId, cost; }
    [Serializable] public class SkillBuyResponseDto { public int code; public string message; public SkillBuyDataDto data; }
    [Serializable] public class SkillEquipRequestDto { public int skillId; }
    [Serializable] public class SkillEquipDataDto { public SaveDataDto save; public int skillId; }
    [Serializable] public class SkillEquipResponseDto { public int code; public string message; public SkillEquipDataDto data; }
    [Serializable] public class SkillUpgradeRequestDto { public int skillId; }
    [Serializable] public class SkillUpgradeDataDto { public SaveDataDto save; public int skillId, newLevel, cost, nextCost; }
    [Serializable] public class SkillUpgradeResponseDto { public int code; public string message; public SkillUpgradeDataDto data; }
    [Serializable] public class RunStartRequestDto { public int stageIndex; }
    [Serializable] public class RunStartDataDto { public string runId; public long serverTime; }
    [Serializable] public class RunStartResponseDto { public int code; public string message; public RunStartDataDto data; }
    [Serializable] public class RunFinishRequestDto { public string runId; public int stageIndex, kills, collectedGold, clearedWaves; public bool victory, usedRevive; public float elapsedSeconds; }
    [Serializable] public class RunRewardDto { public string runId; public int stageIndex, elapsedSeconds, kills, collectedGold, clearGold, totalGold, newlyUnlockedStage; public bool victory, goldCapped, doubleGoldAvailable; }
    [Serializable] public class RunFinishDataDto { public RunRewardDto reward; public SaveDataDto save; }
    [Serializable] public class RunFinishResponseDto { public int code; public string message; public RunFinishDataDto data; }
    [Serializable] public class AdRewardRequestDto { public string placement, runId; }
    [Serializable] public class AdRewardDataDto { public string placement; public bool granted; public int bonusGold; public SaveDataDto save; }
    [Serializable] public class AdRewardResponseDto { public int code; public string message; public AdRewardDataDto data; }
    [Serializable] public class AdUnitDto { public string placement, adUnitId; }
    [Serializable] public class RemoteConfigDataDto { public string minClientVersion, notice; public bool adsEnabled = true; public AdUnitDto[] adUnits; }
    [Serializable] public class RemoteConfigResponseDto { public int code; public string message; public RemoteConfigDataDto data; }
    [Serializable] public class LeaderboardEntryDto { public int rank, unlockedStage, totalKills, bestClearSeconds; public string nickname, avatarUrl; public bool isMe; }
    [Serializable] public class LeaderboardDataDto { public LeaderboardEntryDto[] entries; public int myRank; public LeaderboardEntryDto me; }
    [Serializable] public class LeaderboardResponseDto { public int code; public string message; public LeaderboardDataDto data; }
    #endregion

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

        public string GetAdUnitId(string placement) =>
            !string.IsNullOrEmpty(placement) && _adUnitIds.TryGetValue(placement, out string id) ? id : string.Empty;

        public void Bootstrap(SaveData localSave, Action<SaveDataDto> onAuthoritativeSave, Action onRemoteConfigReady) =>
            StartCoroutine(BootstrapRoutine(localSave, onAuthoritativeSave, onRemoteConfigReady));

        private IEnumerator BootstrapRoutine(SaveData localSave, Action<SaveDataDto> onAuthoritativeSave, Action onRemoteConfigReady)
        {
            WeChatBridge.InitShareMenu("都市割草大作战 · 15波街头狂潮，快来挑战我的最高波数！");
            if (Resources.Load<TextAsset>("server_url") is TextAsset urlAsset && !string.IsNullOrWhiteSpace(urlAsset.text))
                BaseUrl = urlAsset.text.Trim();

            yield return GetJson<RemoteConfigResponseDto>("/api/v1/config/remote", res =>
            {
                if (res == null || res.code != 0 || res.data == null) return;
                AdsEnabled = res.data.adsEnabled;
                RemoteNotice = res.data.notice ?? string.Empty;
                _adUnitIds.Clear();
                if (res.data.adUnits != null)
                    foreach (var u in res.data.adUnits)
                        if (u != null && !string.IsNullOrEmpty(u.placement)) _adUnitIds[u.placement] = u.adUnitId ?? string.Empty;
                IsOnline = true;
                onRemoteConfigReady?.Invoke();
            });

            string wxCode = string.Empty;
            if (WeChatBridge.IsWeChat)
            {
                bool wxDone = false;
                float deadline = Time.realtimeSinceStartup + 4.2f;
                WeChatBridge.Login(c => { wxCode = c; wxDone = true; });
                while (!wxDone && Time.realtimeSinceStartup < deadline) yield return null;
            }
            string loginCode = !string.IsNullOrEmpty(wxCode) ? wxCode : GetOrCreateLoginCode();
            SaveDataDto serverSave = null;
            yield return PostJson<WxLoginRequestDto, WxLoginResponseDto>("/api/v1/auth/wx-login",
                new WxLoginRequestDto { code = loginCode, nickname = "街头潮鸡", avatarUrl = string.Empty }, res =>
                {
                    if (res == null || res.code != 0 || res.data == null || string.IsNullOrEmpty(res.data.token)) return;
                    Token = res.data.token;
                    IsOnline = true;
                    serverSave = res.data.save;
                    Debug.Log($"[BackendClient] Logged in (isNew={res.data.isNewUser}, ver={serverSave?.version ?? 0}, gold={serverSave?.gold ?? 0})");
                });

            if (!IsLoggedIn || serverSave == null)
            {
                Debug.LogWarning("[BackendClient] Offline fallback active (backend unreachable or login rejected).");
                yield break;
            }

            bool localAhead = localSave != null && (localSave.unlockedStage > serverSave.unlockedStage ||
                localSave.gold > serverSave.gold || SumArray(localSave.talentLevels) > SumArray(serverSave.talentLevels));
            if (localAhead && localSave.version == serverSave.version)
            {
                SaveDataDto syncReq = ToDto(localSave);
                syncReq.version = serverSave.version;
                yield return PostJson<SaveDataDto, SaveResponseDto>("/api/v1/save/sync", syncReq, r =>
                { if (r?.data?.save != null) serverSave = r.data.save; });
            }
            onAuthoritativeSave?.Invoke(serverSave);
        }

        public void StartRun(int stageIndex, Action<string> onStarted = null)
        {
            ActiveRunId = LastFinishedRunId = null;
            _runFinishSubmitted = false;
            if (!IsLoggedIn) return;
            PostAuthed<RunStartRequestDto, RunStartResponseDto>("/api/v1/run/start", new RunStartRequestDto { stageIndex = stageIndex }, res =>
            {
                if (res != null && res.code == 0 && !string.IsNullOrEmpty(res.data?.runId)) { ActiveRunId = res.data.runId; onStarted?.Invoke(ActiveRunId); }
                else if (res != null) Debug.LogWarning($"[BackendClient] run/start rejected: code={res.code} msg={res.message}");
            });
        }

        public void FinishRun(int stageIndex, bool victory, float elapsedSeconds, int kills, int collectedGold, bool usedRevive, Action<RunFinishResponseDto> onDone = null, int clearedWaves = 0)
        {
            if (!IsLoggedIn || string.IsNullOrEmpty(ActiveRunId) || _runFinishSubmitted) { onDone?.Invoke(null); return; }
            _runFinishSubmitted = true;
            LastFinishedRunId = ActiveRunId;
            var req = new RunFinishRequestDto
            {
                runId = ActiveRunId, stageIndex = stageIndex, victory = victory,
                elapsedSeconds = Mathf.Max(0.1f, elapsedSeconds), kills = Mathf.Max(0, kills),
                collectedGold = Mathf.Max(0, collectedGold), usedRevive = usedRevive, clearedWaves = Mathf.Max(0, clearedWaves)
            };
            PostAuthed<RunFinishRequestDto, RunFinishResponseDto>("/api/v1/run/finish", req, res =>
            {
                if (res != null && res.code != 0) Debug.LogWarning($"[BackendClient] run/finish code={res.code} msg={res.message}");
                onDone?.Invoke(res);
            });
        }

        public void UpgradeTalent(int talentIndex, Action<TalentUpgradeResponseDto> onDone) => PostAuthed("/api/v1/talent/upgrade", new TalentUpgradeRequestDto { talentIndex = talentIndex }, onDone);
        public void BuyWeapon(int weaponId, Action<WeaponBuyResponseDto> onDone) => PostAuthed("/api/v1/weapon/buy", new WeaponBuyRequestDto { weaponId = weaponId }, onDone);
        public void EquipWeapon(int weaponId, Action<WeaponEquipResponseDto> onDone) => PostAuthed("/api/v1/weapon/equip", new WeaponEquipRequestDto { weaponId = weaponId }, onDone);
        public void BuySkill(int skillId, Action<SkillBuyResponseDto> onDone) => PostAuthed("/api/v1/skill/buy", new SkillBuyRequestDto { skillId = skillId }, onDone);
        public void EquipSkill(int skillId, Action<SkillEquipResponseDto> onDone) => PostAuthed("/api/v1/skill/equip", new SkillEquipRequestDto { skillId = skillId }, onDone);
        public void UpgradeSkill(int skillId, Action<SkillUpgradeResponseDto> onDone) => PostAuthed("/api/v1/skill/upgrade", new SkillUpgradeRequestDto { skillId = skillId }, onDone);
        public void SyncSave(SaveData save, Action<SaveResponseDto> onDone = null) { if (save == null) onDone?.Invoke(null); else PostAuthed("/api/v1/save/sync", ToDto(save), onDone); }

        public void ReportAdReward(string placement, string runId, Action<AdRewardResponseDto> onDone = null) =>
            PostAuthed<AdRewardRequestDto, AdRewardResponseDto>("/api/v1/ad/reward", new AdRewardRequestDto { placement = placement, runId = runId ?? string.Empty }, res =>
            {
                if (res != null && res.code != 0) Debug.LogWarning($"[BackendClient] ad/reward({placement}) code={res.code} msg={res.message}");
                onDone?.Invoke(res);
            });

        public void FetchLeaderboard(int limit, Action<LeaderboardResponseDto> onDone)
        {
            if (!IsLoggedIn) { onDone?.Invoke(null); return; }
            StartCoroutine(GetJson<LeaderboardResponseDto>($"/api/v1/leaderboard?limit={Mathf.Clamp(limit, 1, 100)}", onDone));
        }

        public static void ApplyDtoToSave(SaveDataDto dto, SaveData target)
        {
            if (dto == null || target == null) return;
            target.unlockedStage = Mathf.Clamp(dto.unlockedStage, 1, SaveData.MaxStageCount);
            target.gold = Mathf.Max(0, dto.gold);
            target.version = Mathf.Max(1, dto.version);
            CopyClamped(dto.talentLevels, ref target.talentLevels, SaveData.TalentCount);
            if (dto.ownedWeapons?.Length > 0) target.ownedWeapons = (int[])dto.ownedWeapons.Clone();
            target.equippedWeapon = Mathf.Clamp(dto.equippedWeapon, 0, SaveData.PrimaryWeaponCount - 1);
            if (dto.ownedSkills?.Length > 0) target.ownedSkills = (int[])dto.ownedSkills.Clone();
            target.equippedSkill = Mathf.Clamp(dto.equippedSkill, 0, SaveData.TacticalSkillCount - 1);
            CopyClamped(dto.skillLevels, ref target.skillLevels, SaveData.TacticalSkillCount);
            target.firstRunTrialDone = dto.firstRunTrialDone;
            target.EnsureValid();
        }

        private static void CopyClamped(int[] src, ref int[] dst, int count)
        {
            if (src == null || src.Length == 0) return;
            if (dst == null || dst.Length < count) dst = new int[count];
            for (int i = 0; i < count; i++) dst[i] = i < src.Length ? Mathf.Max(0, src[i]) : 0;
        }

        private static SaveDataDto ToDto(SaveData s)
        {
            s.EnsureValid();
            var dto = new SaveDataDto
            {
                unlockedStage = s.unlockedStage, gold = s.gold, version = Mathf.Max(1, s.version),
                ownedWeapons = (int[])s.ownedWeapons.Clone(), equippedWeapon = s.equippedWeapon,
                ownedSkills = (int[])s.ownedSkills.Clone(), equippedSkill = s.equippedSkill, firstRunTrialDone = s.firstRunTrialDone
            };
            Array.Copy(s.talentLevels, dto.talentLevels, SaveData.TalentCount);
            Array.Copy(s.skillLevels, dto.skillLevels, SaveData.TacticalSkillCount);
            return dto;
        }

        private static int SumArray(int[] arr) { int s = 0; if (arr != null) for (int i = 0; i < arr.Length; i++) s += arr[i]; return s; }

        private static string GetOrCreateLoginCode()
        {
            // shortcut: WeChat runtime uses mock code until WeChatWASM.WX.Login SDK is imported.
            string saved = PlayerPrefs.GetString(DevCodePrefKey, string.Empty);
            if (string.IsNullOrEmpty(saved)) { saved = "dev_" + Guid.NewGuid().ToString("N").Substring(0, 12); PlayerPrefs.SetString(DevCodePrefKey, saved); PlayerPrefs.Save(); }
            return saved;
        }

        private void PostAuthed<TReq, TRes>(string path, TReq body, Action<TRes> onDone) { if (!IsLoggedIn) onDone?.Invoke(default); else StartCoroutine(PostJson(path, body, onDone)); }

        private IEnumerator PostJson<TReq, TRes>(string path, TReq body, Action<TRes> onDone)
        {
            var req = new UnityWebRequest(BaseUrl.TrimEnd('/') + path, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))),
                downloadHandler = new DownloadHandlerBuffer()
            };
            req.SetRequestHeader("Content-Type", "application/json");
            yield return SendJson(req, "POST " + path, onDone);
        }

        private IEnumerator GetJson<TRes>(string path, Action<TRes> onDone) => SendJson(UnityWebRequest.Get(BaseUrl.TrimEnd('/') + path), "GET " + path, onDone);

        private IEnumerator SendJson<TRes>(UnityWebRequest req, string label, Action<TRes> onDone)
        {
            using (req)
            {
                if (!string.IsNullOrEmpty(Token)) req.SetRequestHeader("Authorization", "Bearer " + Token);
                req.timeout = Mathf.Max(2, Mathf.RoundToInt(RequestTimeoutSeconds));
                yield return req.SendWebRequest();
                string text = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (req.result == UnityWebRequest.Result.ConnectionError || string.IsNullOrEmpty(text)) { onDone?.Invoke(default); yield break; }
                TRes parsed = default;
                try { parsed = JsonUtility.FromJson<TRes>(text); }
                catch (Exception ex) { Debug.LogWarning($"[BackendClient] Failed to parse {label}: {ex.Message}"); }
                onDone?.Invoke(parsed);
            }
        }
    }
}
