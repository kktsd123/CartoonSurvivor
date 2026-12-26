using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CartoonSurvivor
{
    public class GameUIController : MonoBehaviour
    {
        private static readonly Color DarkInk = new Color(0.05f, 0.06f, 0.11f, 1f);
        private static readonly Color PanelBg = new Color(0.13f, 0.15f, 0.25f, 0.96f);
        private static readonly Color CardBg = new Color(0.18f, 0.21f, 0.34f, 1f);
        private static readonly Color AccentYellow = new Color(1.00f, 0.84f, 0.14f, 1f);
        private static readonly Color AccentCyan = new Color(0.14f, 0.90f, 1.00f, 1f);
        private static readonly Color AccentGreen = new Color(0.22f, 0.90f, 0.44f, 1f);
        private static readonly Color AccentRed = new Color(0.98f, 0.24f, 0.34f, 1f);
        private static readonly Color AccentMagenta = new Color(0.98f, 0.26f, 0.66f, 1f);
        private static readonly Color AccentOrange = new Color(1.00f, 0.50f, 0.14f, 1f);
        private static readonly Color DisabledGray = new Color(0.36f, 0.39f, 0.48f, 1f);
        private static readonly Color DimGold = new Color(0.45f, 0.42f, 0.34f, 1f);
        private static readonly Color SubTextCol = new Color(0.88f, 0.92f, 0.98f, 1f);
        private static readonly Color MutedCol = new Color(0.84f, 0.86f, 0.92f, 1f);
        private static readonly Color DarkPillBg = new Color(0.09f, 0.11f, 0.19f, 0.95f);

        private static readonly Color[] TalentAccents = { AccentOrange, AccentGreen, AccentCyan, AccentYellow, new Color(0.62f, 0.44f, 1f, 1f), AccentCyan, AccentMagenta, AccentRed };
        private static readonly string[] TalentIcons = {
            "Art/icon_talent_wrench", "Art/icon_talent_hoodie", "Art/icon_talent_sneaker", "Art/icon_talent_overtime",
            "Art/icon_talent_magnet", "Art/icon_talent_radar", "Art/icon_talent_dashmine", "Art/icon_talent_airdrop"
        };
        private static readonly Color[] WeaponAccents = { AccentCyan, AccentGreen, AccentOrange, AccentMagenta };
        private static readonly Color[] WeaponUltPrimary = { AccentCyan, AccentOrange, AccentMagenta, AccentRed };
        private static readonly Color[] WeaponUltSecondary = { AccentYellow, AccentRed, AccentYellow, AccentYellow };
        private static readonly Color[] SkillAccents = { AccentGreen, AccentCyan, AccentOrange, new Color(0.42f, 0.74f, 1f, 1f) };
        private static readonly string[] SkillShortNames = { "急救包", "震撼弹", "肾上腺", "力场盾" };
        private static readonly string[] BossPaths = {
            "Art/boss_claw_machine", "Art/boss_sightseeing_bus", "Art/boss_neon_dj_mech",
            "Art/boss_sightseeing_bus", "Art/boss_neon_dj_mech"
        };
        private static readonly string[] WeaponChoiceIcons = { "Art/proj_boba_bullet", "Art/proj_soda_grenade", "Art/proj_neon_skateboard", "Art/icon_powerbank_bolt" };
        private static readonly string[] PassiveChoiceIcons = { "Art/icon_iced_americano", "Art/icon_mega_powerbank", "Art/icon_lucky_koi", "Art/icon_shockproof_case" };

        private static Font _cachedFont;

        private GameManager _gm;
        private bool _built, _eventsBound, _stageSelectionInitialized, _lobbyPlayUnlocked, _isPaused, _refreshedThisModal;

        // Root panels & modals
        private GameObject _mainMenuPanel, _hudPanel, _pauseOverlay, _levelUpModal;
        private GameObject _bossWarningBanner, _resultPanel, _leaderboardModal, _talentModal, _armoryModal;
        private GameObject _talentBadgeRoot, _armoryWeaponsRow, _armorySkillsRow;
        private GameObject _bossBarRoot, _rapidFireBadge, _comboBadgeRoot, _firstRunTrialBanner, _toastRoot;

        // Lobby & HUD widgets
        private Text _menuGoldText, _menuCloudStatusText, _heroNameplateText, _talentModalGoldText;
        private Text _armoryModalTitleText, _armoryModalGoldText, _leaderboardBodyText, _leaderboardMyRankText;
        private Text _showcaseIndexText, _showcaseTitleText, _showcaseSubText, _showcaseRewardText;
        private Text _hpText, _expText, _loadoutText, _stageWaveText, _bossHpText, _killsGoldText;
        private Text _rapidFireText, _comboBadgeText, _toastText, _dashLabel, _skillCdText, _skillNameText;
        private Text _ultLabel, _ultComboText, _ammoText, _bossWarningSubText, _levelUpTitleText, _resultHeaderText, _resultStatsText;

        private Image _lobbyHeroImage, _showcaseBgImg, _showcaseBossImg, _showcaseAccentStripe;
        private Image _hpFill, _expFill, _waveProgressFill, _bossHpFill, _comboBadgeBg, _ammoFill;
        private Image _dashCdImg, _skillIconImg, _skillOuterRing, _skillCdImg, _ultChargeFill, _ultOuterRing, _ultComboBg;

        private RectTransform _lobbyHeroRect, _lobbySpotRingRect;
        private Vector2 _lobbyHeroBasePos, _joystickDir;
        private int _lastLobbyHeroWeaponId = -1, _selectedStageIdx, _lastHudSkillId = -1;
        private float _lobbyHeroPopTimer, _toastTimer;
        private Button _showcasePrevBtn, _showcaseNextBtn;
        private CanvasGroup _bossWarningGroup;
        private VirtualJoystick _joystick;
        private TouchControlButton _dashBtn, _skillBtn, _ultBtn;
        private BtnRef _talentResetBtn, _talentCloseBtn, _armoryWTab, _armorySTab, _lobbyPlayBtn;
        private BtnRef _muteBtn, _refreshChoicesBtn, _takeAllBtn, _reviveBtn, _doubleGoldBtn;

        private readonly List<LeaderboardRow> _leaderboardRows = new List<LeaderboardRow>();
        private readonly List<TalentCard> _talentCards = new List<TalentCard>();
        private readonly List<ArmoryCard> _armoryCards = new List<ArmoryCard>();
        private readonly List<SkillCard> _skillCards = new List<SkillCard>();
        private readonly List<ChoiceCard> _choiceCards = new List<ChoiceCard>();
        private List<UpgradeChoice> _currentChoices = new List<UpgradeChoice>();

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
        private GameObject _gmPanel;
        private BtnRef _gmGodBtn;
        private readonly BtnRef[] _gmWeaponBtns = new BtnRef[SaveData.PrimaryWeaponCount];
#endif

        private struct BtnRef
        {
            public Button Btn;
            public Image Img;
            public Text Txt;
            public RectTransform Rt => Btn.GetComponent<RectTransform>();
            public void Set(bool on, Color bg, Color fg, string label) { Btn.interactable = on; Img.color = bg; Txt.text = label; Txt.color = fg; }
        }

        private class TalentCard { public TalentType Type; public Text Name, Level, Desc; public Image Fill; public BtnRef Upgrade; }
        private class ArmoryCard { public int Id; public GameObject Promo; public Text Status; public BtnRef Primary, Trial; }
        private class SkillCard { public int Id; public Text Status, Cooldown, Synergy, Desc; public BtnRef Action, Upgrade; }
        private class ChoiceCard { public GameObject Root; public Image Badge, IconBg, Icon; public Text BadgeTxt, Title, Desc; public UpgradeChoice Choice; }
        private class LeaderboardRow { public GameObject Root; public Image Bg, Badge; public Text Rank, Name, Stage, Kills, Time; }

        public static Font GetBuiltinFont()
        {
            if (_cachedFont != null) return _cachedFont;
            _cachedFont = Resources.Load<Font>("Fonts/CartoonCN") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_cachedFont == null) { try { _cachedFont = Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Microsoft YaHei", "Arial" }, 24); } catch { } }
            return _cachedFont;
        }

        public void Initialize(GameManager manager) { if (manager != null) _gm = manager; EnsureBuiltAndBound(); }
        private void Start() => EnsureBuiltAndBound();

        private void OnDestroy()
        {
            if (_isPaused) { Time.timeScale = 1f; _isPaused = false; }
            if (_gm == null || !_eventsBound) return;
            _gm.OnStateChanged -= HandleStateChanged;
            _gm.OnLevelUpRequested -= HandleLevelUpRequested;
            _gm.OnToastMessage -= HandleToastMessage;
            _gm.OnSaveUpdated -= HandleSaveUpdated;
            _eventsBound = false;
        }

        private void EnsureBuiltAndBound()
        {
            if (_gm == null) _gm = GameManager.Instance ?? FindObjectOfType<GameManager>();
            if (!_built) { BuildUI(); _built = true; }
            if (_gm == null || _eventsBound) return;
            _gm.EnsureCatalog();
            _gm.OnStateChanged += HandleStateChanged;
            _gm.OnLevelUpRequested += HandleLevelUpRequested;
            _gm.OnToastMessage += HandleToastMessage;
            _gm.OnSaveUpdated += HandleSaveUpdated;
            _eventsBound = true;
            SelectDefaultUnlockedStage();
            HandleStateChanged(_gm.State);
        }

        private void Update()
        {
            if (!_eventsBound) { EnsureBuiltAndBound(); if (!_eventsBound) return; }
            if (_toastTimer > 0f && (_toastTimer -= Time.unscaledDeltaTime) <= 0f && _toastRoot != null) _toastRoot.SetActive(false);
            if (_gm.State == GameState.MainMenu) UpdateLobbyAnimations();
            if (_gm.State == GameState.BossWarning && _bossWarningGroup != null) _bossWarningGroup.alpha = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 11f);
            if (_gm.State == GameState.Playing || _gm.State == GameState.BossWarning) { UpdateHudValues(); _gm.Player?.SetMoveVector(_isPaused ? Vector2.zero : _joystickDir); }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            if (Input.GetKeyDown(KeyCode.F9)) ToggleGmPanel();
#endif
        }

        private void HandleStateChanged(GameState state)
        {
            if (_isPaused && state != GameState.Playing) SetPaused(false);
            if (state != GameState.Playing && state != GameState.BossWarning) ResetTouchControls();
            if (state != GameState.MainMenu) { _talentModal?.SetActive(false); _armoryModal?.SetActive(false); _leaderboardModal?.SetActive(false); }

            _mainMenuPanel.SetActive(state == GameState.MainMenu);
            _hudPanel.SetActive(state == GameState.Playing || state == GameState.BossWarning || state == GameState.LevelUp);
            _bossWarningBanner.SetActive(state == GameState.BossWarning);
            _levelUpModal.SetActive(state == GameState.LevelUp);
            _resultPanel.SetActive(state == GameState.Victory || state == GameState.Defeat);

            if (state == GameState.MainMenu) { if (!_stageSelectionInitialized) SelectDefaultUnlockedStage(); RefreshMainMenu(); }
            else if (state == GameState.BossWarning) _bossWarningSubText.text = $"「{(_gm.CurrentStage?.bossEnemy != null ? _gm.CurrentStage.bossEnemy.displayName : "街区霸主")}」正在切入主干道，注意红框预警!";
            else if (state == GameState.Victory || state == GameState.Defeat) RefreshResultPanel();
        }

        private void HandleLevelUpRequested(List<UpgradeChoice> choices, bool fromBlindBox)
        {
            _refreshedThisModal = false;
            _levelUpTitleText.text = fromBlindBox ? "幸运盲盒 · 免费技能三选一!" : $"升至 Lv.{_gm.PlayerLevel} · 选择强化";
            PopulateLevelUpChoices(choices);
            _levelUpModal.SetActive(true);
            ResetTouchControls();
        }

        private void HandleToastMessage(string msg) { if (!string.IsNullOrEmpty(msg) && _toastRoot != null) { _toastText.text = msg; _toastRoot.SetActive(true); _toastTimer = 2.4f; } }
        private void HandleSaveUpdated() { if (_gm == null) return; if (_gm.State == GameState.MainMenu) RefreshMainMenu(); else if (_gm.State == GameState.Victory || _gm.State == GameState.Defeat) RefreshResultPanel(); }

        // ==================== UI Construction ====================

        private void BuildUI()
        {
            Canvas canvas = GetComponent<Canvas>() ?? gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = GetComponent<CanvasScaler>() ?? gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            BuildMainMenuPanel();
            BuildHudPanel();
            BuildBossWarningBanner();
            BuildLevelUpModal();
            BuildResultPanel();
            BuildLeaderboardModal();
            BuildTalentModal();
            BuildArmoryModal();
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            BuildGmPanel();
#endif
            BuildGlobalToastBanner();
        }

        private void BuildMainMenuPanel()
        {
            _mainMenuPanel = MakeStretch("MainMenuPanel", transform);
            Image bg = _mainMenuPanel.AddComponent<Image>();
            Sprite lobbyBg = Resources.Load<Sprite>("Art/lobby_bg") ?? Resources.Load<Sprite>("Art/bg_stage1");
            bg.sprite = lobbyBg ?? ProceduralArt.GetRectSprite();
            bg.color = lobbyBg != null ? new Color(0.94f, 0.95f, 1f, 1f) : new Color(0.08f, 0.10f, 0.18f, 0.96f);
            MakeImg("HalftoneOverlay", _mainMenuPanel.transform, 0f, 0f, 1f, 1f, new Color(1f, 1f, 1f, 0.16f), ProceduralArt.GetHalftoneTileSprite()).type = Image.Type.Tiled;
            MakeImg("TopNeonTrim", _mainMenuPanel.transform, 0f, 0.993f, 1f, 1f, AccentYellow);
            MakeImg("BotNeonTrim", _mainMenuPanel.transform, 0f, 0f, 1f, 0.007f, AccentCyan);

            Transform safe = MakeSafe("SafeRoot", _mainMenuPanel.transform);
            Text title = MakeTxt("GameTitle", safe, 0.035f, 0.855f, 0.54f, 0.97f, "都市割草大作战", 56, AccentYellow, TextAnchor.MiddleLeft, true, true);
            if (title.GetComponent<Outline>() is Outline tOl) { tOl.effectColor = DarkInk; tOl.effectDistance = new Vector2(3.5f, -3.5f); }
            if (title.GetComponent<Shadow>() is Shadow tSh) { tSh.effectColor = new Color(0f, 0f, 0f, 0.85f); tSh.effectDistance = new Vector2(5f, -5f); }
            MakePill("SubPill", safe, 0.035f, 0.79f, 0.38f, 0.845f, new Color(0.07f, 0.11f, 0.21f, 0.88f), AccentCyan, 2f, "360° 街头割草 · 武器组合大招", 20, AccentCyan, out _, false);

            float cap = WeChatBridge.GetCapsuleRightInsetRatio();
            float cx0 = 0.61f - cap, cx1 = 0.785f - cap, gx0 = 0.798f - cap, gx1 = 0.965f - cap;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            cx0 = 0.575f - cap; cx1 = 0.745f - cap; gx0 = 0.758f - cap; gx1 = 0.916f - cap;
            MakeBtn("MenuGmBtn", safe, 0.928f - cap, 0.880f, 0.985f - cap, 0.952f, "GM", new Color(0.32f, 0.16f, 0.42f, 0.92f), AccentYellow, 20, ToggleGmPanel);
#endif
            MakePill("CloudStatusPill", safe, cx0, 0.878f, cx1, 0.954f, new Color(0.08f, 0.11f, 0.20f, 0.88f), DarkInk, 2f, "本地模式", 21, new Color(0.80f, 0.88f, 0.96f, 1f), out _menuCloudStatusText, false);
            MakePill("GoldPill", safe, gx0, 0.87f, gx1, 0.96f, DarkPillBg, AccentYellow, 3f, "金币: 0", 30, AccentYellow, out _menuGoldText, true);

            // Hero spotlight stage
            RectTransform spot = MakeRect("HeroSpotlightStage", safe, 0.08f, 0.16f, 0.54f, 0.78f);
            MakeImg("FloorGlow", spot, 0.10f, 0.05f, 0.90f, 0.34f, new Color(0.14f, 0.90f, 1f, 0.40f), ProceduralArt.GetGlowSprite());
            RectTransform squash = MakeRect("FloorRingSquash", spot, 0.14f, 0.04f, 0.86f, 0.36f);
            squash.localScale = new Vector3(1f, 0.44f, 1f);
            _lobbySpotRingRect = MakeImg("FloorInkRing", squash, 0f, 0f, 1f, 1f, new Color(1f, 0.84f, 0.14f, 0.78f), ProceduralArt.GetInkBrushRingSprite(), false, true).rectTransform;

            RectTransform heroSlot = MakeRect("HeroPortraitSlot", safe, 0.13f, 0.24f, 0.49f, 0.77f);
            Sprite heroSpr = Resources.Load<Sprite>("Art/hero_player") ?? ProceduralArt.GetStarSprite();
            _lobbyHeroImage = MakeImg("LobbyHeroArt", heroSlot, 0f, 0f, 1f, 1f, Color.white, heroSpr, false, true);
            _lobbyHeroRect = _lobbyHeroImage.rectTransform;
            _lobbyHeroBasePos = _lobbyHeroRect.anchoredPosition;
            MakePill("HeroNameplate", safe, 0.045f, 0.172f, 0.560f, 0.236f, new Color(0.08f, 0.10f, 0.18f, 0.90f), AccentCyan, 2f,
                "墨影暴走潮鸡 · 战术手枪 · 急救医疗包Lv.1", 19, Color.white, out _heroNameplateText, true);

            // Stage showcase card
            RectTransform sc = MakePanel("StageShowcaseCard", safe, 0.58f, 0.27f, 0.965f, 0.82f, new Color(0.12f, 0.14f, 0.23f, 0.92f), DarkInk, 4f);
            RectTransform nav = MakeRect("StageNavRow", sc, 0.04f, 0.835f, 0.96f, 0.96f);
            _showcasePrevBtn = MakeBtn("PrevStageBtn", nav, 0f, 0.04f, 0.16f, 0.96f, "<", new Color(0.22f, 0.27f, 0.42f, 1f), AccentYellow, 32, () => StepStage(-1)).Btn;
            _showcaseAccentStripe = MakeImg("StageBadgePill", nav, 0.19f, 0.04f, 0.81f, 0.96f, AccentYellow, ProceduralArt.GetComicButtonSprite(), true);
            _showcaseIndexText = MakeTxt("StageIdxText", _showcaseAccentStripe.rectTransform, 0f, 0f, 1f, 1f, "第 1 关 / 5", 27, DarkInk, TextAnchor.MiddleCenter, true, false, false, 2f);
            _showcaseNextBtn = MakeBtn("NextStageBtn", nav, 0.84f, 0.04f, 1f, 0.96f, ">", new Color(0.22f, 0.27f, 0.42f, 1f), AccentYellow, 32, () => StepStage(1)).Btn;

            RectTransform pv = MakePanel("ShowcasePreview", sc, 0.04f, 0.34f, 0.96f, 0.805f, new Color(0.07f, 0.09f, 0.15f, 1f), DarkInk, 3f);
            _showcaseBgImg = MakeImg("MapPreview", pv, 0f, 0f, 1f, 1f, new Color(0.90f, 0.92f, 0.98f, 1f));
            StretchFill(_showcaseBgImg.rectTransform, 4f);
            MakeImg("Scrim", pv, 0.01f, 0.01f, 0.99f, 0.38f, new Color(0.04f, 0.05f, 0.11f, 0.56f));
            _showcaseBossImg = MakeImg("BossPreview", pv, 0.55f, 0.04f, 0.98f, 0.97f, Color.white, ProceduralArt.GetStarSprite(), false, true);
            _showcaseTitleText = MakeTxt("StageTitle", pv, 0.04f, 0.03f, 0.62f, 0.37f, "深夜便利店夜市街", 30, Color.white, TextAnchor.MiddleLeft, true, true);
            _showcaseSubText = MakeTxt("StageSub", sc, 0.05f, 0.205f, 0.95f, 0.325f, "暖黄路灯与失控街区", 21, SubTextCol, TextAnchor.MiddleCenter, true, false);
            MakePill("RewardPill", sc, 0.14f, 0.055f, 0.86f, 0.19f, DarkPillBg, AccentYellow, 2f, "通关奖励: +80 金币", 23, AccentYellow, out _showcaseRewardText, true);

            _lobbyPlayBtn = MakeBtn("LobbyPlayBtn", safe, 0.58f, 0.066f, 0.965f, 0.244f, "开始出击!", AccentGreen, DarkInk, 40, () =>
            {
                if (_gm == null || !_lobbyPlayUnlocked) return;
                StageConfig st = GetSelectedStage();
                _gm.StartStage(st != null && st.stageIndex > 0 ? st.stageIndex : _selectedStageIdx + 1);
            });

            BtnRef talentBtn = MakeBtn("OpenTalentBtn", safe, 0.030f, 0.060f, 0.155f, 0.152f, "局外天赋", AccentOrange, DarkInk, 23, () => { _talentModal?.SetActive(true); RefreshMainMenu(); });
            _talentBadgeRoot = MakePill("UpgradeableBadge", talentBtn.Rt, 0.45f, 0.75f, 1.04f, 1.25f, AccentRed, AccentYellow, 2f, "可升级!", 16, AccentYellow, out _, true, 0, false, false).gameObject;

            MakeBtn("OpenArmoryBtn", safe, 0.165f, 0.060f, 0.290f, 0.152f, "军械库", AccentYellow, DarkInk, 23, () => OpenArmoryModal(0));
            MakeBtn("OpenSkillBtn", safe, 0.300f, 0.060f, 0.425f, 0.152f, "局外技能", AccentMagenta, Color.white, 23, () => OpenArmoryModal(1));
            MakeBtn("LeaderboardBtn", safe, 0.435f, 0.060f, 0.555f, 0.152f, "排行榜", AccentCyan, DarkInk, 23, () => { _leaderboardModal?.SetActive(true); RefreshLeaderboard(); });

            // WeChat Mini Game review compliance: 12+ age rating badge + 48-char Healthy Gaming Notice
            MakeBtn("AgeRatingBtn", safe, 0.030f, 0.010f, 0.102f, 0.048f, "适龄 12+", AccentGreen, DarkInk, 15,
                () => _gm?.ShowToast("适龄提示：本游戏适合年满12周岁及以上的用户使用，请合理安排游戏时间。"));
            MakePill("HealthNoticeBar", safe, 0.108f, 0.010f, 0.965f, 0.046f, new Color(0.05f, 0.07f, 0.13f, 0.82f), DarkInk, 1f,
                "健康游戏忠告：抵制不良游戏，拒绝盗版游戏。注意自我保护，谨防受骗上当。适度游戏益脑，沉迷游戏伤身。合理安排时间，享受健康生活。",
                14, new Color(0.78f, 0.84f, 0.92f, 0.94f), out _, false, 11, false);
        }

        private void BuildTalentModal()
        {
            RectTransform f = MakeModalShell("TalentModal", 0.84f, new Color(0.22f, 0.90f, 0.44f, 0.24f), 0.045f, 0.06f, 0.955f, 0.94f, AccentGreen, out _talentModal);
            MakeTxt("TalentModalTitle", f, 0.03f, 0.88f, 0.64f, 0.97f, "局外永久天赋 · 金币强化", 36, AccentYellow, TextAnchor.MiddleLeft, true, true);
            MakePill("TalentGoldPill", f, 0.71f, 0.885f, 0.97f, 0.965f, DarkPillBg, AccentYellow, 3f, "金币: 0", 26, AccentYellow, out _talentModalGoldText, true);

            _talentCards.Clear();
            RectTransform r1 = MakeRow("TalentCardsRow1", f, 0.03f, 0.525f, 0.97f, 0.86f, 16f);
            RectTransform r2 = MakeRow("TalentCardsRow2", f, 0.03f, 0.175f, 0.97f, 0.51f, 16f);
            for (int i = 0; i < SaveData.TalentCount; i++)
            {
                TalentType t = (TalentType)i;
                Color acc = TalentAccents[Mathf.Clamp(i, 0, TalentAccents.Length - 1)];
                RectTransform card = MakePanel($"Talent_{t}", i < 4 ? r1 : r2, 0f, 0f, 1f, 1f, CardBg, DarkInk, 4f);
                MakeImg("TopBar", card, 0.03f, 0.93f, 0.97f, 0.975f, acc);
                MakeMedallion("TalentIcon", card, 0.04f, 0.705f, 0.22f, 0.915f, TintDark(acc, 0.30f), Resources.Load<Sprite>(TalentIcons[i]), acc, 4f, out _);
                Text name = MakeTxt("Name", card, 0.23f, 0.705f, 0.67f, 0.915f, t.ToString(), 22, AccentYellow, TextAnchor.MiddleLeft, true, true);
                Text lv = MakeTxt("Level", card, 0.67f, 0.705f, 0.95f, 0.915f, "Lv.0", 20, acc, TextAnchor.MiddleRight, true, true);
                MakeBar("LevelTrack", card, 0.06f, 0.605f, 0.94f, 0.685f, new Color(0.08f, 0.10f, 0.16f, 1f), acc, out Image fill, out _, 3f, 0);
                fill.fillAmount = 0f;
                Text desc = MakeTxt("Desc", card, 0.055f, 0.285f, 0.945f, 0.595f, "", 16, SubTextCol, TextAnchor.MiddleLeft, true, false, true);
                desc.lineSpacing = 1.12f;
                BtnRef btn = MakeBtn("UpgradeBtn", card, 0.06f, 0.045f, 0.94f, 0.265f, "升级", AccentYellow, DarkInk, 20, () => { if (_gm != null && _gm.TryUpgradeTalent(t)) RefreshMainMenu(); });
                _talentCards.Add(new TalentCard { Type = t, Name = name, Level = lv, Fill = fill, Desc = desc, Upgrade = btn });
            }

            _talentResetBtn = MakeBtn("AdResetTalentBtn", f, 0.14f, 0.04f, 0.58f, 0.145f, "看广告重置 (退还 0 金币)", AccentMagenta, Color.white, 24, () => _gm?.TryAdResetTalents(RefreshMainMenu));
            _talentCloseBtn = MakeBtn("CloseTalentBtn", f, 0.62f, 0.04f, 0.86f, 0.145f, "关闭", AccentYellow, DarkInk, 26, () => _talentModal?.SetActive(false));
            _talentModal.SetActive(false);
        }

        private void BuildArmoryModal()
        {
            RectTransform f = MakeModalShell("ArmoryModal", 0.86f, new Color(1f, 0.84f, 0.14f, 0.22f), 0.045f, 0.08f, 0.955f, 0.92f, AccentYellow, out _armoryModal);
            _armoryModalTitleText = MakeTxt("ArmoryModalTitle", f, 0.035f, 0.865f, 0.385f, 0.965f, "街头军械库 · 主武器", 32, AccentYellow, TextAnchor.MiddleLeft, true, true);
            _armoryWTab = MakeBtn("ArmoryTabWeapons", f, 0.395f, 0.872f, 0.535f, 0.955f, "主武器", AccentYellow, DarkInk, 23, () => SetArmoryTab(0));
            _armorySTab = MakeBtn("ArmoryTabSkills", f, 0.548f, 0.872f, 0.688f, 0.955f, "局外技能", DisabledGray, Color.white, 23, () => SetArmoryTab(1));
            MakePill("ArmoryGoldPill", f, 0.71f, 0.87f, 0.965f, 0.955f, DarkPillBg, AccentYellow, 3f, "金币: 0", 26, AccentYellow, out _armoryModalGoldText, true);

            // Tab 0: 4 Primary Weapons
            RectTransform wRow = MakeRow("ArmoryCardsRow", f, 0.035f, 0.185f, 0.965f, 0.84f, 18f);
            _armoryWeaponsRow = wRow.gameObject;
            _armoryCards.Clear();
            for (int i = 0; i < SaveData.PrimaryWeaponCount; i++)
            {
                int id = i;
                Color acc = WeaponAccents[i], uP = WeaponUltPrimary[id], uS = WeaponUltSecondary[id];
                RectTransform card = MakeShopCard($"ArmoryCard_{i}", wRow, acc, SaveData.GetPrimaryWeaponArtPath(i), SaveData.GetPrimaryWeaponName(i),
                    $"专属大招：{SaveData.GetPrimaryWeaponUltimateName(i)}", TintDark(uP, 0.24f), uP, uS, SaveData.GetPrimaryWeaponDesc(i), 0.265f, out Text status, out _, out _);
                GameObject promo = MakePill("FirstRunPromoBadge", card, 0.08f, 0.745f, 0.92f, 0.825f, AccentMagenta, AccentYellow, 2f, "新号首局免费爽玩!", 17, AccentYellow, out _, true, 0, false, false).gameObject;

                BtnRef pBtn = MakeBtn("PrimaryActionBtn", card, 0.07f, 0.145f, 0.93f, 0.255f, "装备", AccentCyan, DarkInk, 22, () =>
                {
                    if (_gm?.Save == null) return;
                    if (_gm.Save.OwnsWeapon(id)) _gm.TryEquipPrimaryWeapon(id); else _gm.TryBuyPrimaryWeapon(id);
                    RefreshMainMenu();
                });
                BtnRef tBtn = MakeBtn("AdTrialBtn", card, 0.07f, 0.03f, 0.93f, 0.13f, "看广告试用一局", AccentMagenta, Color.white, 19,
                    () => _gm?.TryAdWeaponTrial(id, () => { _armoryModal?.SetActive(false); RefreshMainMenu(); }));
                _armoryCards.Add(new ArmoryCard { Id = i, Promo = promo, Status = status, Primary = pBtn, Trial = tBtn });
            }

            // Tab 1: 4 Tactical Active Skills (Lv.1..5)
            RectTransform sRow = MakeRow("SkillCardsRow", f, 0.035f, 0.185f, 0.965f, 0.84f, 18f);
            _armorySkillsRow = sRow.gameObject;
            _skillCards.Clear();
            for (int i = 0; i < SaveData.TacticalSkillCount; i++)
            {
                int id = i;
                Color acc = SkillAccents[i];
                RectTransform card = MakeShopCard($"SkillCard_{i}", sRow, acc, SaveData.GetTacticalSkillArtPath(i), SaveData.GetTacticalSkillName(i),
                    SaveData.GetTacticalSkillSynergyTag(i), new Color(0.09f, 0.15f, 0.24f, 0.92f), DarkInk, AccentCyan, SaveData.GetTacticalSkillDescAtLevel(i, 1), 0.248f, out Text status, out Text synTag, out Text desc);
                MakePill("CooldownPill", card, 0.22f, 0.785f, 0.78f, 0.848f, new Color(0.10f, 0.16f, 0.26f, 0.95f), acc, 2f,
                    $"CD {Mathf.RoundToInt(SaveData.GetTacticalSkillCooldownAtLevel(i, 1))}秒", 16, acc, out Text cdTag, false);

                BtnRef actBtn = MakeBtn("SkillActionBtn", card, 0.07f, 0.138f, 0.93f, 0.236f, "装备", AccentCyan, DarkInk, 20, () =>
                {
                    if (_gm?.Save == null) return;
                    if (_gm.Save.OwnsSkill(id)) _gm.SelectTacticalSkill(id); else _gm.TryBuyTacticalSkill(id);
                    RefreshMainMenu();
                });
                BtnRef upgBtn = MakeBtn("SkillUpgradeBtn", card, 0.07f, 0.030f, 0.93f, 0.126f, "升级", AccentYellow, DarkInk, 20, () => { if (_gm != null && _gm.TryUpgradeTacticalSkill(id)) RefreshMainMenu(); });
                _skillCards.Add(new SkillCard { Id = i, Status = status, Cooldown = cdTag, Synergy = synTag, Desc = desc, Action = actBtn, Upgrade = upgBtn });
            }
            _armorySkillsRow.SetActive(false);
            MakeBtn("CloseArmoryBtn", f, 0.36f, 0.045f, 0.64f, 0.15f, "关闭", AccentYellow, DarkInk, 26, () => _armoryModal?.SetActive(false));
            _armoryModal.SetActive(false);
        }

        private void BuildHudPanel()
        {
            _hudPanel = MakeStretch("HudPanel", transform);
            Transform safe = MakeSafe("HudSafeArea", _hudPanel.transform);

            // Top-Left: Hero avatar, HP, EXP, Loadout, StreetCombo, FirstRunTrial
            RectTransform tl = MakePanel("TopLeftBox", safe, 0.015f, 0.77f, 0.325f, 0.985f, new Color(0.09f, 0.11f, 0.19f, 0.88f), DarkInk, 3f);
            MakeMedallion("HudHeroAvatar", tl, 0.025f, 0.14f, 0.225f, 0.88f, AccentYellow, Resources.Load<Sprite>("Art/hero_player"), AccentYellow, 4f, out _);
            MakeBar("HpBar", tl, 0.245f, 0.66f, 0.965f, 0.92f, new Color(0.22f, 0.08f, 0.12f, 1f), AccentRed, out _hpFill, out _hpText);
            MakeBar("ExpBar", tl, 0.245f, 0.39f, 0.965f, 0.61f, new Color(0.08f, 0.16f, 0.26f, 1f), AccentCyan, out _expFill, out _expText);
            _loadoutText = MakeTxt("LoadoutText", tl, 0.245f, 0.05f, 0.965f, 0.35f, "装备: 战术手枪", 19, new Color(0.96f, 0.96f, 0.90f), TextAnchor.MiddleLeft, true, false, true);

            RectTransform combo = MakePill("StreetComboBadge", safe, 0.015f, 0.705f, 0.325f, 0.760f, new Color(0.14f, 0.24f, 0.38f, 0.94f), AccentCyan, 2f, "", 19, AccentYellow, out _comboBadgeText, true, 0, false, false);
            _comboBadgeBg = combo.GetComponent<Image>();
            _comboBadgeRoot = combo.gameObject;
            _firstRunTrialBanner = MakePill("FirstRunTrialBanner", safe, 0.015f, 0.648f, 0.325f, 0.698f, new Color(0.86f, 0.34f, 0.08f, 0.94f), AccentYellow, 2f, "首局福利: 暴走机枪免费体验中", 18, AccentYellow, out _, true, 0, false, false).gameObject;

            float cap = WeChatBridge.GetCapsuleRightInsetRatio();
            float wMax = Mathf.Min(0.630f, 0.630f - cap * 0.65f);
            // Top-Center: Wave counter, Boss HP, RapidFire
            RectTransform wBox = MakePanel("WaveCounterBox", safe, 0.332f, 0.885f, wMax, 0.985f, new Color(0.09f, 0.11f, 0.19f, 0.92f), AccentYellow, 3f);
            _stageWaveText = MakeTxt("StageWaveText", wBox, 0.03f, 0.28f, 0.97f, 0.94f, "第 1/15 波 · 剩余 8 敌", 25, Color.white, TextAnchor.MiddleCenter, true, true, false, 0f, 18);
            MakeBar("WaveProgressTrack", wBox, 0.05f, 0.08f, 0.95f, 0.25f, new Color(0.05f, 0.07f, 0.13f, 1f), AccentCyan, out _waveProgressFill, out _, 2f, 0);
            _waveProgressFill.fillAmount = 0.2f;

            RectTransform bossP = MakePanel("BossHpPanel", safe, 0.33f, 0.80f, 0.67f, 0.878f, new Color(0.18f, 0.05f, 0.09f, 0.94f), AccentRed, 4f);
            MakeBar("BossBar", bossP, 0.02f, 0.12f, 0.98f, 0.88f, new Color(0.24f, 0.06f, 0.08f, 1f), new Color(1f, 0.34f, 0.16f, 1f), out _bossHpFill, out _bossHpText);
            (_bossBarRoot = bossP.gameObject).SetActive(false);
            (_rapidFireBadge = MakePill("RapidFireBadge", safe, 0.40f, 0.73f, 0.60f, 0.79f, new Color(0.98f, 0.45f, 0.12f, 0.96f), AccentYellow, 2f, "双倍火力 10.0s", 23, Color.white, out _rapidFireText, true).gameObject).SetActive(false);

            // Top-Right: Kills + Gold + Mute + Pause (auto-clears WeChat floating capsule menu) + optional GM
            RectTransform tr = MakePanel("TopRightBox", safe, wMax + 0.010f, 0.885f, 0.985f - cap, 0.985f, new Color(0.09f, 0.11f, 0.19f, 0.88f), DarkInk, 3f);
            _killsGoldText = MakeTxt("KillsGoldText", tr, 0.04f, 0.08f, 0.55f, 0.92f, "击杀 0  |  金币 0", 25, AccentYellow, TextAnchor.MiddleLeft, true, true, false, 0f, 17);
            _muteBtn = MakeBtn("MuteBtn", tr, 0.56f, 0.14f, 0.77f, 0.86f, "音效: 开", AccentGreen, DarkInk, 21, () =>
            {
                if (SoundManager.Instance != null) { SoundManager.Instance.ToggleMute(); if (!SoundManager.Instance.IsMuted) SoundManager.Instance.PlayButtonClick(); }
                RefreshMuteButton();
            }, false);
            MakeBtn("PauseBtn", tr, 0.79f, 0.14f, 0.97f, 0.86f, "暂停", new Color(0.28f, 0.34f, 0.48f, 1f), Color.white, 22, () => { if (_gm?.State == GameState.Playing) SetPaused(!_isPaused); });
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            MakeBtn("HudGmBtn", safe, 0.928f, 0.814f, 0.985f, 0.874f, "GM", new Color(0.32f, 0.16f, 0.42f, 0.88f), AccentYellow, 19, ToggleGmPanel);
#endif

            // Bottom-Left Joystick + Bottom-Right 2x2 Combat Cluster
            _joystick = CreateVirtualJoystick(safe, new Vector2(170f, 165f), 220f, 84f);
            _joystick.OnDirectionChanged += dir => { _joystickDir = dir; _gm?.Player?.SetMoveVector(_isPaused ? Vector2.zero : _joystickDir); };

            _dashBtn = MakeCircleTouchBtn("TouchDashBtn", safe, "闪避\nDASH", new Vector2(-146f, 130f), 196f, AccentCyan, DarkInk, 34);
            _dashLabel = _dashBtn.GetComponentInChildren<Text>();
            _dashCdImg = MakeRadial("CooldownOverlay", _dashBtn.transform, new Color(0.06f, 0.08f, 0.14f, 0.72f), 0f, false);
            _dashBtn.OnPressed += () => { if (CanAct()) _gm.Player?.TriggerDash(); };

            RectTransform ammoPill = MakePanel("HudAmmoReloadPill", safe, 1f, 0f, 1f, 0f, new Color(0.09f, 0.12f, 0.21f, 0.94f), AccentCyan, 2.5f);
            ammoPill.pivot = new Vector2(0.5f, 0.5f);
            ammoPill.anchoredPosition = new Vector2(-366f, 318f);
            ammoPill.sizeDelta = new Vector2(196f, 64f);
            Button ammoBtn = ammoPill.gameObject.AddComponent<Button>();
            ammoBtn.targetGraphic = ammoPill.GetComponent<Image>();
            ammoBtn.onClick.AddListener(() => { if (CanAct()) _gm.TryManualReload(); });
            _ammoText = MakeTxt("AmmoText", ammoPill, 0.05f, 0.34f, 0.95f, 0.94f, "10/10  [R]", 22, Color.white, TextAnchor.MiddleCenter, true, true);
            MakeBar("AmmoBarTrack", ammoPill, 0.06f, 0.10f, 0.94f, 0.31f, new Color(0.04f, 0.06f, 0.11f, 1f), Color.white, out _ammoFill, out _, 2f, 0);

            _skillBtn = MakeCircleTouchBtn("TouchTacticalSkillBtn", safe, "", new Vector2(-146f, 360f), 150f, new Color(0.11f, 0.22f, 0.28f, 0.94f), Color.white, 26);
            _skillIconImg = MakeImg("SkillIcon", _skillBtn.transform, 0f, 0f, 1f, 1f, Color.white, ProceduralArt.GetStarSprite(), false, true);
            StretchFill(_skillIconImg.rectTransform, 22f);
            _skillOuterRing = MakeImg("SkillOuterRing", _skillBtn.transform, 0f, 0f, 1f, 1f, AccentGreen, ProceduralArt.GetRingSprite());
            StretchFill(_skillOuterRing.rectTransform, -4f);
            _skillCdImg = MakeRadial("SkillCooldownOverlay", _skillBtn.transform, new Color(0.05f, 0.07f, 0.13f, 0.78f), 0f, false);
            _skillCdText = MakeTxt("SkillCooldownText", _skillBtn.transform, 0f, 0f, 1f, 1f, "", 32, Color.white, TextAnchor.MiddleCenter, true, true, false, 8f);
            _skillCdText.gameObject.SetActive(false);
            MakeBottomBadge("SkillNamePill", _skillBtn.transform, 174f, 32f, -4f, new Color(0.09f, 0.12f, 0.20f, 0.94f), AccentCyan, "急救包 [F]", 17, AccentYellow, out _skillNameText);
            _skillBtn.OnPressed += () => { if (CanAct()) _gm.TryUseTacticalSkill(); };

            _ultBtn = MakeCircleTouchBtn("TouchUltimateBtn", safe, "大招\n0%", new Vector2(-366f, 136f), 180f, new Color(0.22f, 0.16f, 0.08f, 0.92f), Color.white, 30);
            _ultLabel = _ultBtn.GetComponentInChildren<Text>();
            if (_ultLabel != null) { _ultLabel.resizeTextForBestFit = true; _ultLabel.resizeTextMinSize = 18; _ultLabel.resizeTextMaxSize = 32; }
            _ultChargeFill = MakeRadial("ChargeFill", _ultBtn.transform, new Color(1f, 0.72f, 0.14f, 0.92f), 6f, true);
            _ultChargeFill.transform.SetSiblingIndex(0);
            _ultOuterRing = MakeImg("UltOuterRing", _ultBtn.transform, 0f, 0f, 1f, 1f, AccentYellow, ProceduralArt.GetRingSprite());
            StretchFill(_ultOuterRing.rectTransform, -4f);
            _ultComboBg = MakeBottomBadge("UltComboBadge", _ultBtn.transform, 228f, 36f, -8f, new Color(0.14f, 0.10f, 0.22f, 0.92f), AccentYellow, "专属: 绝命枪斗术", 19, AccentYellow, out _ultComboText).GetComponent<Image>();
            _ultBtn.OnPressed += () => { if (CanAct()) _gm.TryCastUltimate(); };

            // Pause overlay
            _pauseOverlay = MakeStretch("PauseOverlay", safe);
            Image pDim = _pauseOverlay.AddComponent<Image>();
            pDim.sprite = ProceduralArt.GetRectSprite();
            pDim.color = new Color(0.04f, 0.05f, 0.10f, 0.72f);
            RectTransform pBox = MakePanel("PauseBox", _pauseOverlay.transform, 0.35f, 0.32f, 0.65f, 0.68f, PanelBg, AccentYellow, 5f);
            MakeTxt("PauseTitle", pBox, 0.08f, 0.68f, 0.92f, 0.90f, "战斗已暂停", 42, AccentYellow, TextAnchor.MiddleCenter, true, true);
            MakeBtn("ResumeBtn", pBox, 0.14f, 0.39f, 0.86f, 0.60f, "继续战斗", AccentGreen, DarkInk, 30, () => SetPaused(false));
            MakeBtn("BackMenuBtn", pBox, 0.14f, 0.12f, 0.86f, 0.33f, "返回主界面", AccentRed, Color.white, 28, () => { SetPaused(false); _gm?.ReturnToMainMenu(); });
            _pauseOverlay.SetActive(false);
        }

        private void BuildBossWarningBanner()
        {
            _bossWarningBanner = MakeStretch("BossWarningBanner", transform);
            (_bossWarningGroup = _bossWarningBanner.AddComponent<CanvasGroup>()).blocksRaycasts = false;
            RectTransform strip = MakePanel("WarningStrip", _bossWarningBanner.transform, 0f, 0.40f, 1f, 0.62f, new Color(0.78f, 0.08f, 0.14f, 0.92f), AccentYellow, 6f);
            MakeTxt("WarnTitle", strip, 0.05f, 0.45f, 0.95f, 0.92f, "【高能警报】街区霸主来袭!", 56, AccentYellow, TextAnchor.MiddleCenter, true, true);
            _bossWarningSubText = MakeTxt("WarnSub", strip, 0.05f, 0.08f, 0.95f, 0.44f, "注意地面红框与冲锋路线!", 30, Color.white, TextAnchor.MiddleCenter, true, true);
            _bossWarningBanner.SetActive(false);
        }

        private void BuildLevelUpModal()
        {
            RectTransform f = MakeModalShell("LevelUpModal", 0.80f, Color.clear, 0.08f, 0.09f, 0.92f, 0.91f, AccentYellow, out _levelUpModal);
            _levelUpTitleText = MakeTxt("Title", f, 0.04f, 0.85f, 0.96f, 0.96f, "升级强化 · 选择技能", 44, AccentYellow, TextAnchor.MiddleCenter, true, true);
            RectTransform row = MakeRow("ChoicesRow", f, 0.04f, 0.24f, 0.96f, 0.82f, 26f);
            _choiceCards.Clear();
            for (int i = 0; i < 3; i++)
            {
                RectTransform card = MakePanel($"ChoiceCard_{i}", row, 0f, 0f, 1f, 1f, CardBg, DarkInk, 4f);
                Button btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card.GetComponent<Image>();
                Image badge = MakeImg("TagBadge", card, 0.14f, 0.84f, 0.86f, 0.955f, AccentYellow, ProceduralArt.GetComicButtonSprite(), true);
                Text badgeTxt = MakeTxt("TagText", badge.rectTransform, 0f, 0f, 1f, 1f, "技能", 23, DarkInk, TextAnchor.MiddleCenter, true, false, false, 2f);
                Image iconBg = MakeMedallion("IconMedallion", card, 0.28f, 0.56f, 0.72f, 0.81f, new Color(0.10f, 0.13f, 0.22f, 1f), null, Color.white, 12f, out Image iconImg);
                Text title = MakeTxt("ChoiceTitle", card, 0.05f, 0.425f, 0.95f, 0.55f, "强化名称", 32, Color.white, TextAnchor.MiddleCenter, true, true);
                Text desc = MakeTxt("ChoiceDesc", card, 0.08f, 0.20f, 0.92f, 0.42f, "技能效果说明", 22, SubTextCol, TextAnchor.MiddleCenter, false, false, true);
                desc.verticalOverflow = VerticalWrapMode.Overflow;
                Image pickBar = MakeImg("PickBar", card, 0.10f, 0.045f, 0.90f, 0.18f, AccentGreen, ProceduralArt.GetComicButtonSprite(), true);
                MakeTxt("PickText", pickBar.rectTransform, 0f, 0f, 1f, 1f, "点击选择", 25, DarkInk, TextAnchor.MiddleCenter, true, false, false, 4f);

                var cw = new ChoiceCard { Root = card.gameObject, Badge = badge, BadgeTxt = badgeTxt, IconBg = iconBg, Icon = iconImg, Title = title, Desc = desc };
                btn.onClick.AddListener(() => { SoundManager.Instance?.PlayButtonClick(); if (_gm != null && cw.Choice != null) _gm.ApplyUpgradeChoice(cw.Choice, true); });
                _choiceCards.Add(cw);
            }

            _refreshChoicesBtn = MakeBtn("AdRefreshBtn", f, 0.10f, 0.06f, 0.46f, 0.19f, "看广告刷新 (1/1)", AccentCyan, DarkInk, 28,
                () => { if (_gm != null && !_refreshedThisModal) _gm.RequestRefreshChoices(next => { _refreshedThisModal = true; PopulateLevelUpChoices(next); }); });
            _takeAllBtn = MakeBtn("AdTakeAllBtn", f, 0.54f, 0.06f, 0.90f, 0.19f, "看广告全都要 (剩余 2/2)", AccentMagenta, Color.white, 26, () =>
            {
                if (_gm?.Ads != null && _currentChoices?.Count > 0 && _gm.TakeAllAdsRemaining > 0)
                {
                    var snap = new List<UpgradeChoice>(_currentChoices);
                    _gm.Ads.ShowRewardedAd("levelup_take_all", ok => { if (ok && _gm != null) _gm.ApplyAllPendingChoices(snap); });
                }
            });
            _levelUpModal.SetActive(false);
        }

        private void BuildResultPanel()
        {
            RectTransform b = MakeModalShell("ResultPanel", 0.86f, new Color(1f, 0.84f, 0.2f, 0.30f), 0.19f, 0.10f, 0.81f, 0.90f, AccentYellow, out _resultPanel);
            MakeMedallion("ResultHero", b, 0.05f, 0.77f, 0.20f, 0.95f, AccentYellow, Resources.Load<Sprite>("Art/hero_player"), AccentYellow, 6f, out _);
            _resultHeaderText = MakeTxt("Header", b, 0.22f, 0.78f, 0.95f, 0.94f, "街区清空 · 胜利!", 48, AccentYellow, TextAnchor.MiddleLeft, true, true);
            RectTransform stats = MakePanel("StatsBox", b, 0.06f, 0.43f, 0.94f, 0.74f, CardBg, DarkInk, 4f);
            _resultStatsText = MakeTxt("StatsText", stats, 0f, 0f, 1f, 1f, "", 29, Color.white, TextAnchor.MiddleCenter, true, true, false, 22f);
            _resultStatsText.lineSpacing = 1.25f;

            _reviveBtn = MakeBtn("AdReviveBtn", b, 0.08f, 0.26f, 0.48f, 0.39f, "看广告复活 (满血+清屏)", AccentGreen, DarkInk, 26, () => _gm?.TryAdRevive());
            _doubleGoldBtn = MakeBtn("AdDoubleGoldBtn", b, 0.52f, 0.26f, 0.92f, 0.39f, "看广告双倍金币", AccentYellow, DarkInk, 26, () => _gm?.TryAdDoubleGold(RefreshResultPanel));
            MakeBtn("RetryBtn", b, 0.06f, 0.08f, 0.34f, 0.21f, "重新挑战", AccentCyan, DarkInk, 26, () => _gm?.StartStage(_gm.CurrentStage != null ? _gm.CurrentStage.stageIndex : 1));
            MakeBtn("ShareBtn", b, 0.36f, 0.08f, 0.64f, 0.21f, "炫耀战绩", AccentMagenta, Color.white, 26, () =>
            {
                string st = _gm?.CurrentStage != null ? _gm.CurrentStage.stageName : "都市街区";
                int w = _gm != null ? (_gm.State == GameState.Victory ? _gm.TotalWaves : _gm.CurrentWaveNumber) : 1;
                WeChatBridge.ShareMessage($"我在《都市割草大作战》闯到【{st}】第{w}波，击败{_gm?.KillCount ?? 0}敌！敢来挑战吗？");
            });
            MakeBtn("MenuBtn", b, 0.66f, 0.08f, 0.94f, 0.21f, "返回主界面", new Color(0.32f, 0.38f, 0.52f, 1f), Color.white, 26, () => _gm?.ReturnToMainMenu());
            _resultPanel.SetActive(false);
        }

        private void BuildLeaderboardModal()
        {
            RectTransform f = MakeModalShell("LeaderboardModal", 0.86f, new Color(0.14f, 0.90f, 1f, 0.30f), 0.13f, 0.08f, 0.87f, 0.92f, AccentCyan, out _leaderboardModal);
            MakeTxt("LeaderboardTitle", f, 0.05f, 0.865f, 0.95f, 0.965f, "都市割草 · 街头排行榜", 42, AccentYellow, TextAnchor.MiddleCenter, true, true);
            RectTransform col = MakePanel("ColHeader", f, 0.045f, 0.79f, 0.955f, 0.855f, new Color(0.08f, 0.10f, 0.17f, 1f), DarkInk, 2f);
            (float x0, float x1, string t, TextAnchor a)[] cols = {
                (0.01f, 0.14f, "排名", TextAnchor.MiddleCenter), (0.16f, 0.50f, "街头玩家", TextAnchor.MiddleLeft),
                (0.50f, 0.67f, "最高关卡", TextAnchor.MiddleCenter), (0.67f, 0.83f, "总击杀", TextAnchor.MiddleCenter), (0.83f, 0.99f, "最快通关", TextAnchor.MiddleCenter)
            };
            for (int i = 0; i < cols.Length; i++) MakeTxt($"Col{i}", col, cols[i].x0, 0f, cols[i].x1, 1f, cols[i].t, 21, AccentCyan, cols[i].a, true, false);

            RectTransform list = MakePanel("ListBg", f, 0.045f, 0.255f, 0.955f, 0.78f, DarkPillBg, DarkInk, 3f);
            _leaderboardRows.Clear();
            const int maxRows = 7;
            float step = 0.94f / maxRows;
            for (int i = 0; i < maxRows; i++)
            {
                float yMax = 0.97f - i * step;
                RectTransform r = MakePanel($"RankRow_{i}", list, 0.018f, yMax - step + 0.014f, 0.982f, yMax, CardBg, DarkInk, 2f);
                Image badge = MakeImg("Badge", r, 0.015f, 0.12f, 0.125f, 0.88f, AccentYellow, ProceduralArt.GetComicButtonSprite(), true);
                r.gameObject.SetActive(false);
                _leaderboardRows.Add(new LeaderboardRow {
                    Root = r.gameObject, Bg = r.GetComponent<Image>(), Badge = badge,
                    Rank = MakeTxt("Rank", badge.rectTransform, 0f, 0f, 1f, 1f, $"#{i + 1}", 21, DarkInk, TextAnchor.MiddleCenter, true, false, false, 2f),
                    Name = MakeTxt("Name", r, 0.15f, 0.05f, 0.49f, 0.95f, "", 22, Color.white, TextAnchor.MiddleLeft, true, false),
                    Stage = MakeTxt("Stage", r, 0.50f, 0.05f, 0.67f, 0.95f, "", 21, AccentYellow, TextAnchor.MiddleCenter, true, false),
                    Kills = MakeTxt("Kills", r, 0.67f, 0.05f, 0.83f, 0.95f, "", 21, AccentGreen, TextAnchor.MiddleCenter, true, false),
                    Time = MakeTxt("Time", r, 0.83f, 0.05f, 0.985f, 0.95f, "", 21, AccentCyan, TextAnchor.MiddleCenter, true, false)
                });
            }

            _leaderboardBodyText = MakeTxt("LeaderboardBody", list, 0f, 0f, 1f, 1f, "正在拉取榜单数据...", 26, SubTextCol, TextAnchor.MiddleCenter, true, false, false, 22f);
            MakePill("MyRankBox", f, 0.045f, 0.16f, 0.955f, 0.24f, new Color(0.11f, 0.17f, 0.24f, 0.98f), AccentGreen, 3f, "我的排名: --", 25, AccentGreen, out _leaderboardMyRankText, true);
            MakeBtn("RefreshRankBtn", f, 0.16f, 0.04f, 0.46f, 0.14f, "刷新榜单", AccentCyan, DarkInk, 26, RefreshLeaderboard);
            MakeBtn("CloseRankBtn", f, 0.54f, 0.04f, 0.84f, 0.14f, "关闭", AccentYellow, DarkInk, 26, () => _leaderboardModal?.SetActive(false));
            _leaderboardModal.SetActive(false);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
        private void BuildGmPanel()
        {
            _gmPanel = MakeStretch("GmOverlayRoot", transform);
            RectTransform box = MakePanel("GmPanelBox", MakeSafe("GmSafeArea", _gmPanel.transform), 0.62f, 0.22f, 0.98f, 0.80f, new Color(0.10f, 0.11f, 0.20f, 0.96f), AccentMagenta, 4f);
            MakeTxt("GmTitle", box, 0.04f, 0.855f, 0.96f, 0.965f, "GM 调试面板 [F9]", 26, AccentYellow, TextAnchor.MiddleCenter, true, true);

            RectTransform top = MakeRow("GmTopRow", box, 0.04f, 0.695f, 0.96f, 0.83f, 8f);
            MakeBtn("GmUnlockStagesBtn", top, "解锁全部5关", AccentCyan, DarkInk, 19, () => { _gm?.GmUnlockAllStages(); RefreshMainMenu(); });
            MakeBtn("GmUnlockSkillsBtn", top, "解锁全技能", AccentMagenta, Color.white, 19, () => { _gm?.GmUnlockAllSkills(); RefreshMainMenu(); });
            MakeBtn("GmAddGoldBtn", top, "+100,000 金币", AccentYellow, DarkInk, 18, () => { _gm?.GmAddGold(100000); RefreshMainMenu(); });

            MakeTxt("GmWeaponLabel", box, 0.05f, 0.595f, 0.95f, 0.675f, "切换主武器:", 19, new Color(0.86f, 0.90f, 0.98f), TextAnchor.MiddleLeft, true, false);
            RectTransform wRow = MakeRow("GmWeaponRow", box, 0.04f, 0.445f, 0.96f, 0.59f, 8f);
            string[] names = { "手枪", "步枪", "机枪", "巴雷特" };
            for (int i = 0; i < SaveData.PrimaryWeaponCount; i++)
            {
                int id = i;
                _gmWeaponBtns[i] = MakeBtn($"GmWeaponBtn_{i}", wRow, i < names.Length ? names[i] : SaveData.GetPrimaryWeaponName(i),
                    new Color(0.24f, 0.28f, 0.40f, 1f), Color.white, 20, () => { _gm?.GmSwitchPrimaryWeapon(id); RefreshGmPanel(); RefreshMainMenu(); });
            }

            MakeBtn("GmSummonBossBtn", box, 0.04f, 0.265f, 0.485f, 0.405f, "召唤当前关Boss", AccentOrange, DarkInk, 20, () => _gm?.GmSummonBossNow());
            _gmGodBtn = MakeBtn("GmGodModeBtn", box, 0.515f, 0.265f, 0.96f, 0.405f, "无敌开关: 关", DisabledGray, Color.white, 20, () => { _gm?.GmToggleGodMode(); RefreshGmPanel(); });
            MakeBtn("GmCloseBtn", box, 0.24f, 0.065f, 0.76f, 0.21f, "关闭", AccentRed, Color.white, 22, () => _gmPanel?.SetActive(false));
            _gmPanel.SetActive(false);
        }

        private void ToggleGmPanel() { if (_gmPanel == null) return; bool n = !_gmPanel.activeSelf; _gmPanel.SetActive(n); if (n) RefreshGmPanel(); }

        private void RefreshGmPanel()
        {
            if (_gm == null) return;
            bool god = _gm.GmGodMode;
            _gmGodBtn.Set(true, god ? AccentGreen : DisabledGray, god ? DarkInk : Color.white, god ? "无敌开关: 开" : "无敌开关: 关");
            int active = (int)_gm.ActivePrimaryWeapon;
            for (int i = 0; i < _gmWeaponBtns.Length; i++)
            {
                bool on = i == active;
                _gmWeaponBtns[i].Img.color = on ? AccentYellow : new Color(0.24f, 0.28f, 0.40f, 1f);
                _gmWeaponBtns[i].Txt.color = on ? DarkInk : Color.white;
            }
        }
#endif

        private void BuildGlobalToastBanner()
        {
            Transform safe = MakeSafe("GlobalToastSafe", transform);
            CanvasGroup cg = safe.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = cg.interactable = false;
            RectTransform toast = MakePill("ToastBanner", safe, 0.27f, 0.018f, 0.73f, 0.084f, new Color(0.10f, 0.12f, 0.20f, 0.94f), AccentCyan, 3f, "", 25, AccentYellow, out _toastText, true);
            StretchFill(_toastText.rectTransform, 12f);
            (_toastRoot = toast.gameObject).SetActive(false);
        }

        // ==================== Lobby & Refresh ====================

        private void OpenArmoryModal(int tab = 0) { if (_armoryModal == null) return; _armoryModal.SetActive(true); SetArmoryTab(tab); RefreshMainMenu(); }

        private void SetArmoryTab(int tab)
        {
            bool sk = tab == 1;
            _armoryWeaponsRow.SetActive(!sk);
            _armorySkillsRow.SetActive(sk);
            _armoryModalTitleText.text = sk ? "街头军械库 · 局外技能" : "街头军械库 · 主武器";
            _armoryWTab.Img.color = !sk ? AccentYellow : DisabledGray;
            _armoryWTab.Txt.color = !sk ? DarkInk : Color.white;
            _armorySTab.Img.color = sk ? AccentMagenta : DisabledGray;
            _armorySTab.Txt.color = Color.white;
        }

        private void SelectDefaultUnlockedStage()
        {
            var stages = _gm?.Catalog?.stages;
            if (stages == null || stages.Count == 0) { _selectedStageIdx = 0; return; }
            int unlocked = _gm.Save != null ? _gm.Save.unlockedStage : 1, best = 0;
            for (int i = 0; i < stages.Count; i++)
                if (stages[i] != null && (stages[i].stageIndex > 0 ? stages[i].stageIndex : i + 1) <= unlocked) best = i;
            _selectedStageIdx = best;
            _stageSelectionInitialized = true;
        }

        private void StepStage(int d)
        {
            var stages = _gm?.Catalog?.stages;
            if (stages == null || stages.Count == 0) return;
            _selectedStageIdx = (_selectedStageIdx + d % stages.Count + stages.Count) % stages.Count;
            RefreshStageShowcase();
        }

        private StageConfig GetSelectedStage()
        {
            var stages = _gm?.Catalog?.stages;
            if (stages == null || stages.Count == 0) return null;
            return stages[_selectedStageIdx = Mathf.Clamp(_selectedStageIdx, 0, stages.Count - 1)];
        }

        private void UpdateLobbyAnimations()
        {
            float t = Time.unscaledTime;
            if (_lobbyHeroRect != null)
            {
                float pop = _lobbyHeroPopTimer > 0f ? Mathf.Sin(((_lobbyHeroPopTimer = Mathf.Max(0f, _lobbyHeroPopTimer - Time.unscaledDeltaTime)) / 0.28f) * Mathf.PI) * 0.18f : 0f;
                float s = 1f + 0.025f * Mathf.Sin(t * 2.6f) + pop;
                _lobbyHeroRect.localScale = new Vector3(s, s, 1f);
                _lobbyHeroRect.anchoredPosition = _lobbyHeroBasePos + new Vector2(0f, 7f * Mathf.Sin(t * 2.2f) + pop * 36f);
            }
            if (_lobbySpotRingRect != null) _lobbySpotRingRect.localEulerAngles = new Vector3(0f, 0f, t * 18f);
            bool open = (_talentModal != null && _talentModal.activeSelf) || (_armoryModal != null && _armoryModal.activeSelf) || (_leaderboardModal != null && _leaderboardModal.activeSelf);
            _lobbyPlayBtn.Rt.localScale = Vector3.one * (_lobbyPlayUnlocked && !open ? 1f + 0.024f * Mathf.Sin(t * 4.5f) : 1f);
        }

        private void RefreshMainMenu()
        {
            if (_gm?.Save == null) return;
            SaveData save = _gm.Save;
            _menuGoldText.text = _talentModalGoldText.text = _armoryModalGoldText.text = $"金币: {save.gold}";

            int eqSk = save.equippedSkill;
            string skTag = $"{SaveData.GetTacticalSkillName(eqSk)}Lv.{Mathf.Max(1, save.GetTacticalSkillLevel(eqSk))}";
            string wPart = _gm.PendingAdTrialWeapon.HasValue
                ? "试用" + SaveData.GetPrimaryWeaponName((int)_gm.PendingAdTrialWeapon.Value)
                : (!save.firstRunTrialDone && save.equippedWeapon == 0 ? "首局暴走机枪" : SaveData.GetPrimaryWeaponName(save.equippedWeapon));
            _heroNameplateText.text = $"墨影暴走潮鸡 · {wPart} · {skTag}";

            int wid = _gm.PendingAdTrialWeapon.HasValue
                ? (int)_gm.PendingAdTrialWeapon.Value
                : (!save.firstRunTrialDone && save.equippedWeapon == 0 ? (int)PrimaryWeaponType.Minigun : save.equippedWeapon);
            if (wid != _lastLobbyHeroWeaponId)
            {
                if (_lastLobbyHeroWeaponId >= 0) _lobbyHeroPopTimer = 0.28f;
                _lastLobbyHeroWeaponId = wid;
                _lobbyHeroImage.sprite = Resources.Load<Sprite>(SaveData.GetPrimaryWeaponHeroArtPath(wid)) ?? Resources.Load<Sprite>("Art/hero_player") ?? ProceduralArt.GetStarSprite();
            }

            bool online = _gm.IsBackendOnline;
            _menuCloudStatusText.text = online ? $"云端已连 (v{save.version})" : "本地模式";
            _menuCloudStatusText.color = online ? AccentGreen : new Color(0.80f, 0.86f, 0.94f);

            RefreshStageShowcase();
            RefreshArmoryAndSkillCards(save);
            RefreshTalentCards(save);
        }

        private void RefreshTalentCards(SaveData save)
        {
            bool any = false;
            for (int i = 0; i < _talentCards.Count; i++)
            {
                TalentCard c = _talentCards[i];
                int lv = save.GetTalentLevel(c.Type), max = save.GetTalentMaxLevel(c.Type), cost = save.GetTalentUpgradeCost(c.Type);
                bool isMax = lv >= max, afford = !isMax && save.gold >= cost;
                if (afford) any = true;
                c.Name.text = save.GetTalentName(c.Type);
                c.Level.text = $"Lv.{lv}/{max}";
                c.Fill.fillAmount = max > 0 ? Mathf.Clamp01((float)lv / max) : 0f;
                c.Desc.text = save.GetTalentDesc(c.Type);
                c.Upgrade.Set(afford, isMax ? DisabledGray : (afford ? AccentYellow : DimGold), afford ? DarkInk : Color.white, isMax ? "已满级" : $"升级 ({cost} 金币)");
            }

            bool ads = _gm.AdsEnabled;
            _talentResetBtn.Btn.gameObject.SetActive(ads);
            if (ads)
            {
                int refund = save.GetTotalTalentGoldSpent();
                bool spent = refund > 0;
                _talentResetBtn.Set(spent, spent ? AccentMagenta : DisabledGray, spent ? Color.white : MutedCol,
                    spent ? $"看广告重置 (退还 {refund} 金币)" : "看广告重置 (暂无可退金币)");
            }
            SetAnchors(_talentCloseBtn.Rt, ads ? 0.62f : 0.36f, 0.04f, ads ? 0.86f : 0.64f, 0.145f);
            _talentBadgeRoot.SetActive(any);
        }

        private void RefreshArmoryAndSkillCards(SaveData save)
        {
            bool ads = _gm.AdsEnabled;
            int activeW = (int)_gm.ActivePrimaryWeapon;
            for (int i = 0; i < _armoryCards.Count; i++)
            {
                ArmoryCard c = _armoryCards[i];
                int id = c.Id, price = SaveData.GetPrimaryWeaponPrice(id);
                bool owned = save.OwnsWeapon(id), eq = owned && save.equippedWeapon == id;
                bool trial = !owned && ((_gm.PendingAdTrialWeapon.HasValue && (int)_gm.PendingAdTrialWeapon.Value == id) || activeW == id);

                c.Promo.SetActive(id == (int)PrimaryWeaponType.Minigun && !save.firstRunTrialDone && !owned);
                c.Status.text = owned ? (eq ? "当前装备中" : "已拥有") : (trial ? "已开启本局试用" : $"售价: {price} 金币");
                c.Status.color = owned ? (eq ? AccentGreen : AccentCyan) : (trial ? AccentMagenta : AccentYellow);

                bool showTrial = !owned && ads;
                c.Trial.Btn.gameObject.SetActive(showTrial);
                SetAnchors(c.Primary.Rt, 0.07f, showTrial ? 0.145f : 0.06f, 0.93f, showTrial ? 0.255f : 0.22f);
                if (owned) c.Primary.Set(!eq, eq ? AccentGreen : AccentCyan, DarkInk, eq ? "已装备" : "装备");
                else
                {
                    bool afford = save.gold >= price;
                    c.Primary.Set(afford, afford ? AccentYellow : DimGold, afford ? DarkInk : Color.white, $"购买 ({price} 金币)");
                    if (showTrial) c.Trial.Set(true, AccentMagenta, Color.white, trial ? "试用已就绪" : "看广告试用一局");
                }
            }

            for (int i = 0; i < _skillCards.Count; i++)
            {
                SkillCard c = _skillCards[i];
                int id = c.Id, lv = save.GetTacticalSkillLevel(id), disp = Mathf.Max(1, lv);
                bool owned = save.OwnsSkill(id), eq = owned && save.equippedSkill == id;
                int price = SaveData.GetTacticalSkillPrice(id), upg = save.GetTacticalSkillUpgradeCost(id);

                c.Cooldown.text = $"CD {Mathf.RoundToInt(SaveData.GetTacticalSkillCooldownAtLevel(id, disp))}秒";
                c.Synergy.text = SaveData.GetTacticalSkillSynergyTag(id);
                c.Desc.text = SaveData.GetTacticalSkillDescAtLevel(id, disp);
                c.Status.text = owned ? (eq ? $"Lv.{lv}/{SaveData.TacticalSkillMaxLevel} · 当前装备中" : $"Lv.{lv}/{SaveData.TacticalSkillMaxLevel}") : "未解锁";
                c.Status.color = owned ? (eq ? AccentGreen : AccentCyan) : AccentYellow;
                c.Upgrade.Btn.gameObject.SetActive(owned);

                if (owned)
                {
                    SetAnchors(c.Action.Rt, 0.07f, 0.138f, 0.93f, 0.236f);
                    c.Action.Set(!eq, eq ? AccentGreen : AccentCyan, DarkInk, eq ? "已装备" : "装备");
                    bool max = lv >= SaveData.TacticalSkillMaxLevel, can = !max && upg > 0 && save.gold >= upg;
                    c.Upgrade.Set(can, max ? DisabledGray : (can ? AccentYellow : DimGold),
                        max ? new Color(0.94f, 0.86f, 0.56f, 1f) : (can ? DarkInk : Color.white), max ? "已满级" : $"升级 ({upg}金)");
                }
                else
                {
                    SetAnchors(c.Action.Rt, 0.07f, 0.06f, 0.93f, 0.21f);
                    bool afford = save.gold >= price;
                    c.Action.Set(afford, afford ? AccentYellow : DimGold, afford ? DarkInk : Color.white, $"解锁 ({price}金)");
                }
            }
        }

        private void RefreshStageShowcase()
        {
            var stages = _gm?.Catalog?.stages;
            StageConfig st = GetSelectedStage();
            if (stages == null || st == null) return;
            int num = st.stageIndex > 0 ? st.stageIndex : _selectedStageIdx + 1;
            bool unlocked = num <= (_gm.Save != null ? _gm.Save.unlockedStage : 1);
            _lobbyPlayUnlocked = unlocked;

            _showcaseAccentStripe.color = st.shopAccentColor;
            _showcaseIndexText.text = $"第 {num} 关 / {stages.Count}";
            _showcaseTitleText.text = st.stageName;
            _showcaseSubText.text = st.subtitle;
            _showcaseRewardText.text = $"通关奖励: +{st.clearGoldReward} 金币";

            _showcaseBgImg.sprite = Resources.Load<Sprite>($"Art/bg_stage{num}") ?? Resources.Load<Sprite>("Art/bg_stage1") ?? ProceduralArt.GetRectSprite();
            _showcaseBgImg.color = unlocked ? new Color(0.90f, 0.92f, 0.98f, 1f) : new Color(0.42f, 0.45f, 0.54f, 1f);

            Sprite boss = ResolveBossPreview(st, num);
            _showcaseBossImg.gameObject.SetActive(boss != null);
            if (boss != null) { _showcaseBossImg.sprite = boss; _showcaseBossImg.color = unlocked ? Color.white : new Color(0.45f, 0.48f, 0.56f, 0.92f); }
            _showcasePrevBtn.interactable = _showcaseNextBtn.interactable = stages.Count > 1;
            _lobbyPlayBtn.Set(unlocked, unlocked ? AccentGreen : DisabledGray, unlocked ? DarkInk : Color.white, unlocked ? "开始出击!" : "通关前序解锁");
        }

        private static Sprite ResolveBossPreview(StageConfig st, int num)
        {
            if (st.bossEnemy != null)
            {
                if (st.bossEnemy.customSprite != null) return st.bossEnemy.customSprite;
                if (!string.IsNullOrEmpty(st.bossEnemy.id) && Resources.Load<Sprite>($"Art/{st.bossEnemy.id}") is Sprite byId) return byId;
            }
            if (num >= 1 && num <= BossPaths.Length && Resources.Load<Sprite>(BossPaths[num - 1]) is Sprite bySt) return bySt;
            int pat = st.bossEnemy != null ? (int)st.bossEnemy.bossPattern : 0;
            return pat >= 1 && pat <= 3 ? Resources.Load<Sprite>(BossPaths[pat - 1]) : null;
        }

        // ==================== HUD & Modals Runtime Updates ====================

        private void UpdateHudValues()
        {
            if (_gm == null) return;
            if (_gm.Player?.Stats != null)
            {
                float maxHp = Mathf.Max(1f, _gm.Player.Stats.MaxHp), hp = Mathf.Clamp(_gm.Player.CurrentHp, 0f, maxHp);
                _hpFill.fillAmount = hp / maxHp;
                _hpText.text = $"HP {Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(maxHp)}";
                float cd = Mathf.Clamp01(_gm.Player.DashCooldownNormalized);
                _dashCdImg.fillAmount = cd;
                _dashLabel.text = cd > 0.01f ? "冷却中" : "闪避\nDASH";
            }

            int need = Mathf.Max(1, _gm.ExpToNextLevel);
            _expFill.fillAmount = Mathf.Clamp01((float)_gm.CurrentExp / need);
            _expText.text = $"Lv.{_gm.PlayerLevel}  ({Mathf.Min(_gm.CurrentExp, need)}/{need})";
            if (_gm.Weapons != null) _loadoutText.text = _gm.Weapons.GetLoadoutSummary();

            BossController boss = _gm.Spawner?.ActiveBoss;
            bool bossAlive = boss != null && !boss.IsDead;
            if (_gm.IsBossWave || bossAlive)
            {
                _stageWaveText.text = "最终波 · BOSS 激战"; _stageWaveText.color = AccentYellow;
                _waveProgressFill.fillAmount = 1f; _waveProgressFill.color = AccentRed;
            }
            else
            {
                int cur = Mathf.Max(1, _gm.CurrentWaveNumber), tot = Mathf.Max(1, _gm.TotalWaves);
                _stageWaveText.text = $"第 {cur}/{tot} 波 · 剩余 {Mathf.Max(0, _gm.CurrentWaveRemainingEnemies)} 敌";
                _stageWaveText.color = Color.white;
                _waveProgressFill.fillAmount = Mathf.Clamp01((float)cur / tot);
                _waveProgressFill.color = AccentCyan;
            }

            _bossBarRoot.SetActive(bossAlive);
            if (bossAlive)
            {
                float bMax = Mathf.Max(1f, boss.MaxHp);
                _bossHpFill.fillAmount = Mathf.Clamp01(boss.CurrentHp / bMax);
                _bossHpText.text = $"{(boss.Config != null ? boss.Config.displayName : "街区霸主")}  {Mathf.CeilToInt(boss.CurrentHp)} / {Mathf.CeilToInt(bMax)}";
            }

            _killsGoldText.text = $"击杀 {_gm.KillCount}  |  金币 {_gm.RunGold}";
            RefreshMuteButton();
            UpdateCombatControlsVisual();

            bool rfOn = _gm.RapidFireRemaining > 0f;
            _rapidFireBadge.SetActive(rfOn);
            if (rfOn) _rapidFireText.text = $"双倍火力 {_gm.RapidFireRemaining:0.0}s";

            string combo = _gm.ActiveComboTimer > 0f && !string.IsNullOrEmpty(_gm.ActiveComboBadge) ? _gm.ActiveComboBadge : _gm.Weapons?.GetActiveSynergyBadgeText();
            bool hasCombo = !string.IsNullOrEmpty(combo);
            _comboBadgeRoot.SetActive(hasCombo);
            if (hasCombo)
            {
                _comboBadgeText.text = combo;
                if (_gm.ActiveComboTimer > 0f)
                {
                    float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
                    _comboBadgeBg.color = Color.Lerp(new Color(0.56f, 0.14f, 0.44f, 0.96f), AccentMagenta, p);
                    _comboBadgeText.color = Color.Lerp(AccentYellow, Color.white, p);
                }
                else { _comboBadgeBg.color = new Color(0.14f, 0.24f, 0.38f, 0.94f); _comboBadgeText.color = AccentCyan; }
            }
            _firstRunTrialBanner.SetActive(_gm.IsFirstRunMinigunTrialActive);
        }

        private void UpdateCombatControlsVisual()
        {
            // Ammo & Reload pill
            if (_gm.IsPrimaryReloading)
            {
                float p = Mathf.Clamp01(_gm.PrimaryReloadProgress);
                _ammoFill.fillAmount = p; _ammoFill.color = Color.Lerp(AccentCyan, AccentYellow, p);
                _ammoText.text = "换弹中..."; _ammoText.color = AccentYellow;
            }
            else
            {
                int max = Mathf.Max(1, _gm.PrimaryMaxAmmo), cur = Mathf.Clamp(_gm.PrimaryCurrentAmmo, 0, max);
                float r = (float)cur / max;
                _ammoFill.fillAmount = r;
                _ammoFill.color = _ammoText.color = r < 0.25f ? AccentOrange : Color.white;
                _ammoText.text = $"{cur}/{max}  [R]";
            }

            // Tactical active skill button
            int sid = (int)_gm.ActiveTacticalSkill;
            Color sAcc = SkillAccents[Mathf.Clamp(sid, 0, SkillAccents.Length - 1)];
            if (sid != _lastHudSkillId)
            {
                _lastHudSkillId = sid;
                Sprite icon = Resources.Load<Sprite>(SaveData.GetTacticalSkillArtPath(sid));
                _skillIconImg.sprite = icon ?? ProceduralArt.GetStarSprite();
                _skillIconImg.color = icon != null ? Color.white : sAcc;
                _skillNameText.text = $"{(sid >= 0 && sid < SkillShortNames.Length ? SkillShortNames[sid] : "技能")} [F]";
            }
            bool sReady = _gm.IsTacticalSkillReady;
            _skillCdImg.fillAmount = sReady ? 0f : Mathf.Clamp01(_gm.TacticalSkillCooldownNormalized);
            _skillCdText.gameObject.SetActive(!sReady);
            if (!sReady) _skillCdText.text = $"{Mathf.CeilToInt(_gm.TacticalSkillCooldownRemaining)}s";
            Color sRing = sReady ? sAcc : new Color(0.45f, 0.50f, 0.62f, 1f);
            sRing.a = sReady ? 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 8f) : 0.55f;
            _skillOuterRing.color = sRing;
            if (!_skillBtn.IsHeld) _skillBtn.transform.localScale = Vector3.one * (sReady ? 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 7f) : 1f);

            // Weapon-specific Ultimate button
            float norm = Mathf.Clamp01(_gm.UltimateNormalized);
            bool uReady = _gm.IsUltimateReady;
            int wid = Mathf.Clamp((int)_gm.ActivePrimaryWeapon, 0, WeaponUltPrimary.Length - 1);
            string uName = SaveData.GetPrimaryWeaponUltimateName(wid);
            Color uP = WeaponUltPrimary[wid], uS = WeaponUltSecondary[wid];

            _ultChargeFill.fillAmount = norm;
            _ultChargeFill.color = uReady ? Color.Lerp(uP, uS, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f)) : new Color(uP.r, uP.g, uP.b, 0.72f);
            Color uRing = uReady ? uS : uP;
            uRing.a = uReady ? 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 10f) : 0.45f;
            _ultOuterRing.color = uRing;
            _ultLabel.text = uReady ? $"{uName}\n[E]" : $"大招\n{Mathf.FloorToInt(norm * 100f)}%";
            _ultLabel.color = uReady ? DarkInk : Color.white;
            if (!_ultBtn.IsHeld) _ultBtn.transform.localScale = Vector3.one * (uReady ? 1f + 0.055f * Mathf.Sin(Time.unscaledTime * 9f) : 1f);
            _ultComboText.text = uReady ? $"【{uName}】就绪!" : $"专属: {uName}";
            _ultComboText.color = uReady ? uS : new Color(0.90f, 0.95f, 1f);
            _ultComboBg.color = uReady ? TintDark(uP, 0.42f, 0.96f) : new Color(0.12f, 0.16f, 0.26f, 0.90f);
        }

        private void PopulateLevelUpChoices(List<UpgradeChoice> choices)
        {
            _currentChoices = choices ?? new List<UpgradeChoice>();
            for (int i = 0; i < _choiceCards.Count; i++)
            {
                ChoiceCard card = _choiceCards[i];
                UpgradeChoice c = i < _currentChoices.Count ? _currentChoices[i] : null;
                card.Choice = c;
                card.Root.SetActive(c != null);
                if (c == null) continue;
                Color col = c.BadgeColor.a > 0.01f ? c.BadgeColor : AccentYellow;
                card.Badge.color = col;
                card.BadgeTxt.text = string.IsNullOrEmpty(c.Tag) ? "强化" : c.Tag;
                card.Title.text = c.Title;
                card.Desc.text = c.Description;
                BindChoiceIcon(card, c, col);
            }

            bool ads = _gm == null || _gm.AdsEnabled;
            _refreshChoicesBtn.Btn.gameObject.SetActive(ads);
            _takeAllBtn.Btn.gameObject.SetActive(ads);
            _refreshChoicesBtn.Set(ads && !_refreshedThisModal, _refreshedThisModal ? DisabledGray : AccentCyan, DarkInk, _refreshedThisModal ? "本轮已刷新 (0/1)" : "看广告刷新 (1/1)");
            int rem = _gm != null ? _gm.TakeAllAdsRemaining : GameManager.MaxTakeAllAdsPerRun;
            bool can = ads && _currentChoices.Count > 0 && rem > 0;
            _takeAllBtn.Set(can, can ? AccentMagenta : DisabledGray, can ? Color.white : MutedCol,
                rem > 0 ? $"看广告全都要 (剩余 {rem}/{GameManager.MaxTakeAllAdsPerRun})" : $"本局全都要次数已用完 (0/{GameManager.MaxTakeAllAdsPerRun})");
        }

        private void RefreshResultPanel()
        {
            if (_gm == null) return;
            bool win = _gm.State == GameState.Victory;
            _resultHeaderText.text = win ? "街区清空 · 大获全胜!" : "挑战失败 · 差点就赢了!";
            _resultHeaderText.color = win ? AccentYellow : AccentRed;

            string st = _gm.CurrentStage != null ? _gm.CurrentStage.stageName : "都市街区";
            int tot = Mathf.Max(1, _gm.TotalWaves), cur = Mathf.Clamp(_gm.CurrentWaveNumber, 0, tot);
            _resultStatsText.text = $"关卡：{st}\n通关波数：{(win ? $"{tot}/{tot} (全部清剿)" : $"{cur}/{tot}")}    |    击杀总数：{_gm.KillCount}\n本局金币：+{_gm.RunGold}    |    总金币：{(_gm.Save != null ? _gm.Save.gold : _gm.RunGold)}";

            bool ads = _gm.AdsEnabled, rev = ads && !win && !_gm.HasRevivedThisRun, dbl = ads && !_gm.HasDoubledGoldThisRun;
            _reviveBtn.Btn.gameObject.SetActive(rev);
            _doubleGoldBtn.Btn.gameObject.SetActive(ads);
            _doubleGoldBtn.Set(dbl, dbl ? AccentYellow : DisabledGray, dbl ? DarkInk : Color.white, dbl ? "看广告双倍金币" : "已领取双倍金币");
            SetAnchors(_doubleGoldBtn.Rt, rev ? 0.52f : 0.22f, 0.26f, rev ? 0.92f : 0.78f, 0.39f);
        }

        private void RefreshLeaderboard()
        {
            if (_gm?.Backend == null || !_gm.Backend.IsLoggedIn)
            {
                SetLeaderboardStatus("当前为本地离线模式，暂未连接云端排行榜服务器。");
                _leaderboardMyRankText.text = "我的排名: 离线";
                return;
            }
            SetLeaderboardStatus("正在加载榜单数据...");
            _gm.Backend.FetchLeaderboard(10, res =>
            {
                if (_leaderboardBodyText == null) return;
                if (res == null || res.code != 0 || res.data == null) { SetLeaderboardStatus("排行榜加载失败，请稍后点击刷新。"); _leaderboardMyRankText.text = "我的排名: --"; return; }

                if (res.data.entries != null && res.data.entries.Length > 0)
                {
                    _leaderboardBodyText.gameObject.SetActive(false);
                    int n = Mathf.Min(_leaderboardRows.Count, res.data.entries.Length);
                    for (int i = 0; i < _leaderboardRows.Count; i++)
                    {
                        LeaderboardRow r = _leaderboardRows[i];
                        r.Root.SetActive(i < n);
                        if (i >= n) continue;
                        LeaderboardEntryDto e = res.data.entries[i];
                        r.Bg.color = e.isMe ? new Color(0.16f, 0.30f, 0.42f, 1f) : (i % 2 == 0 ? CardBg : new Color(0.15f, 0.18f, 0.29f, 1f));
                        r.Badge.color = e.rank == 1 ? AccentYellow : (e.rank == 2 ? new Color(0.84f, 0.88f, 0.96f, 1f) : (e.rank == 3 ? AccentOrange : new Color(0.32f, 0.38f, 0.52f, 1f)));
                        r.Rank.text = $"#{e.rank}"; r.Rank.color = e.rank <= 3 ? DarkInk : Color.white;
                        r.Name.text = e.isMe ? $"{e.nickname} (我)" : e.nickname; r.Name.color = e.isMe ? AccentYellow : Color.white;
                        r.Stage.text = $"第{e.unlockedStage}关";
                        r.Kills.text = $"{e.totalKills} 杀";
                        r.Time.text = e.bestClearSeconds > 0 ? FormatTime(e.bestClearSeconds) : "--";
                    }
                }
                else SetLeaderboardStatus("暂无上榜玩家，快去打一局吧!");

                _leaderboardMyRankText.text = (res.data.me != null && res.data.myRank > 0)
                    ? $"我的排名: 第 {res.data.myRank} 名  |  第{res.data.me.unlockedStage}关  |  总击杀 {res.data.me.totalKills}  |  最快 {(res.data.me.bestClearSeconds > 0 ? FormatTime(res.data.me.bestClearSeconds) : "--")}"
                    : "我的排名: 暂未上榜";
            });
        }

        private void SetLeaderboardStatus(string msg)
        {
            for (int i = 0; i < _leaderboardRows.Count; i++) _leaderboardRows[i].Root.SetActive(false);
            _leaderboardBodyText.gameObject.SetActive(true); _leaderboardBodyText.text = msg;
        }

        private void RefreshMuteButton()
        {
            bool muted = SoundManager.Instance != null && SoundManager.Instance.IsMuted;
            _muteBtn.Set(true, muted ? DisabledGray : AccentGreen, muted ? Color.white : DarkInk, muted ? "音效: 关" : "音效: 开");
        }

        private bool CanAct() => !_isPaused && _gm != null && (_gm.State == GameState.Playing || _gm.State == GameState.BossWarning);
        private void ResetTouchControls() { _joystickDir = Vector2.zero; _joystick?.ResetJoystick(); _dashBtn?.ForceRelease(); _skillBtn?.ForceRelease(); _ultBtn?.ForceRelease(); _gm?.Player?.SetMoveVector(Vector2.zero); }
        private void SetPaused(bool paused) { _isPaused = paused; Time.timeScale = paused ? 0f : 1f; _pauseOverlay?.SetActive(paused); if (paused) ResetTouchControls(); }

        // ==================== UI Factory Helpers ====================

        private static Color TintDark(Color c, float f, float a = 1f) => new Color(c.r * f + 0.08f, c.g * f + 0.08f, c.b * f + 0.14f, a);

        private static RectTransform MakeShopCard(string name, Transform parent, Color acc, string artPath, string title, string subTag, Color subBg, Color subOl, Color subFg, string descStr, float descMinY, out Text status, out Text subTxt, out Text desc)
        {
            RectTransform card = MakePanel(name, parent, 0f, 0f, 1f, 1f, CardBg, DarkInk, 4f);
            MakeImg("TopBar", card, 0.03f, 0.94f, 0.97f, 0.978f, acc);
            MakePill("StatusPill", card, 0.07f, 0.845f, 0.93f, 0.930f, DarkPillBg, DarkInk, 2f, "未解锁", 18, AccentYellow, out status, false);
            MakeMedallion("Icon", card, 0.26f, 0.575f, 0.74f, 0.785f, TintDark(acc, 0.28f), Resources.Load<Sprite>(artPath), acc, 10f, out _);
            MakeTxt("Title", card, 0.05f, 0.492f, 0.95f, 0.570f, title, 24, AccentYellow, TextAnchor.MiddleCenter, true, true);
            MakePill("SubTagPill", card, 0.055f, 0.430f, 0.945f, 0.490f, subBg, subOl, 1.5f, subTag, 15, subFg, out subTxt, false, 12, false);
            desc = MakeTxt("Desc", card, 0.06f, descMinY, 0.94f, 0.425f, descStr, 16, SubTextCol, TextAnchor.MiddleCenter, false, false, true);
            desc.lineSpacing = 1.12f;
            return card;
        }

        private static void BindChoiceIcon(ChoiceCard card, UpgradeChoice c, Color accent)
        {
            Sprite art = c.Weapon != null ? c.Weapon.projectileSprite : null;
            if (art == null && c.Weapon != null && (int)c.Weapon.weaponType < WeaponChoiceIcons.Length) art = Resources.Load<Sprite>(WeaponChoiceIcons[(int)c.Weapon.weaponType]);
            else if (c.Kind == UpgradeChoiceKind.PassiveLevel && (int)c.Passive < PassiveChoiceIcons.Length) art = Resources.Load<Sprite>(PassiveChoiceIcons[(int)c.Passive]);
            else if (c.Kind == UpgradeChoiceKind.HealAndGold) art = Resources.Load<Sprite>("Art/crate_blindbox");
            card.Icon.sprite = art ?? ProceduralArt.GetStarSprite();
            card.Icon.color = art != null ? Color.white : accent;
            card.IconBg.color = art != null ? TintDark(accent, 0.35f) : new Color(0.10f, 0.13f, 0.22f, 1f);
        }

        private RectTransform MakeModalShell(string name, float dimAlpha, Color halftone, float x0, float y0, float x1, float y1, Color outline, out GameObject root)
        {
            root = MakeStretch(name, transform);
            Image dim = root.AddComponent<Image>(); dim.sprite = ProceduralArt.GetRectSprite(); dim.color = new Color(0.04f, 0.05f, 0.10f, dimAlpha);
            if (halftone.a > 0.01f) MakeImg("HalftoneOverlay", root.transform, 0f, 0f, 1f, 1f, halftone, ProceduralArt.GetHalftoneTileSprite()).type = Image.Type.Tiled;
            return MakePanel(name + "Frame", MakeSafe(name + "Safe", root.transform), x0, y0, x1, y1, PanelBg, outline, 5f);
        }

        private static GameObject MakeStretch(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); StretchFill(go.GetComponent<RectTransform>()); return go; }
        private static Transform MakeSafe(string name, Transform parent) { GameObject g = MakeStretch(name, parent); g.AddComponent<SafeAreaFitter>(); return g.transform; }
        private static RectTransform MakeRect(string name, Transform parent, float x0, float y0, float x1, float y1) { RectTransform r = MakeStretch(name, parent).GetComponent<RectTransform>(); SetAnchors(r, x0, y0, x1, y1); return r; }

        private static RectTransform MakeRow(string name, Transform parent, float x0, float y0, float x1, float y1, float spacing)
        {
            RectTransform rt = MakeRect(name, parent, x0, y0, x1, y1);
            HorizontalLayoutGroup l = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            l.spacing = spacing; l.childControlWidth = l.childControlHeight = l.childForceExpandWidth = l.childForceExpandHeight = true;
            return rt;
        }

        private static RectTransform MakePanel(string name, Transform parent, float x0, float y0, float x1, float y1, Color bg, Color outlineCol, float outlineSize, bool raycast = true)
        {
            Image img = MakeImg(name, parent, x0, y0, x1, y1, bg, ProceduralArt.GetComicPanelSprite(), true);
            img.raycastTarget = raycast;
            if (outlineSize > 0.5f && (outlineCol.r + outlineCol.g + outlineCol.b) > 0.45f) AddOutline(img.gameObject, outlineCol, Mathf.Min(outlineSize, 3.5f));
            return img.rectTransform;
        }

        private static RectTransform MakePill(string name, Transform parent, float x0, float y0, float x1, float y1, Color bg, Color outline, float olSize, string text, int size, Color col, out Text label, bool textOutline, int bestFitMin = 0, bool raycast = true, bool active = true)
        {
            RectTransform p = MakePanel(name, parent, x0, y0, x1, y1, bg, outline, olSize, raycast);
            label = MakeTxt(name + "Txt", p, 0f, 0f, 1f, 1f, text, size, col, TextAnchor.MiddleCenter, true, textOutline, false, 4f, bestFitMin);
            if (!active) p.gameObject.SetActive(false);
            return p;
        }

        private static RectTransform MakeBottomBadge(string name, Transform parent, float w, float h, float yOff, Color bg, Color ol, string text, int size, Color col, out Text label)
        {
            RectTransform b = MakePill(name, parent, 0.5f, 0f, 0.5f, 0f, bg, ol, 2f, text, size, col, out label, true, 0, false);
            b.pivot = new Vector2(0.5f, 1f); b.anchoredPosition = new Vector2(0f, yOff); b.sizeDelta = new Vector2(w, h);
            return b;
        }

        private static Image MakeImg(string name, Transform parent, float x0, float y0, float x1, float y1, Color col, Sprite spr = null, bool sliced = false, bool aspect = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = spr ?? ProceduralArt.GetRectSprite();
            img.color = col; img.raycastTarget = false; img.preserveAspect = aspect;
            if (sliced) img.type = Image.Type.Sliced;
            SetAnchors(img.rectTransform, x0, y0, x1, y1);
            return img;
        }

        private static Image MakeMedallion(string name, Transform parent, float x0, float y0, float x1, float y1, Color bgCol, Sprite spr, Color fallbackCol, float pad, out Image iconImg)
        {
            Image bg = MakeImg(name + "Bg", parent, x0, y0, x1, y1, bgCol, ProceduralArt.GetCircleSprite(), false, true);
            AddOutline(bg.gameObject, DarkInk, 2.5f);
            iconImg = MakeImg(name + "Art", bg.rectTransform, 0f, 0f, 1f, 1f, spr != null ? Color.white : fallbackCol, spr ?? ProceduralArt.GetStarSprite(), false, true);
            StretchFill(iconImg.rectTransform, pad);
            return bg;
        }

        private static Text MakeTxt(string name, Transform parent, float x0, float y0, float x1, float y1, string content, int size, Color col, TextAnchor align, bool bold, bool outline, bool wrap = false, float pad = 0f, int bestFitMin = 0)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text txt = go.GetComponent<Text>();
            txt.font = GetBuiltinFont(); txt.text = content; txt.fontSize = size; txt.color = col; txt.alignment = align;
            txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; txt.raycastTarget = false;
            if (wrap) { txt.horizontalOverflow = HorizontalWrapMode.Wrap; txt.verticalOverflow = VerticalWrapMode.Truncate; }
            if (bestFitMin > 0) { txt.resizeTextForBestFit = true; txt.resizeTextMinSize = bestFitMin; txt.resizeTextMaxSize = size; }
            if (outline) AddOutline(go, DarkInk, 2f, true);
            SetAnchors(txt.rectTransform, x0, y0, x1, y1);
            if (pad > 0f) { txt.rectTransform.offsetMin = new Vector2(pad, pad); txt.rectTransform.offsetMax = new Vector2(-pad, -pad); }
            return txt;
        }

        private static BtnRef MakeBtn(string name, Transform parent, string label, Color bg, Color fg, int size, Action onClick, bool sfx = true)
            => MakeBtn(name, parent, 0f, 0f, 1f, 1f, label, bg, fg, size, onClick, sfx);

        private static BtnRef MakeBtn(string name, Transform parent, float x0, float y0, float x1, float y1, string label, Color bg, Color fg, int size, Action onClick, bool sfx = true)
        {
            Image img = MakeImg(name, parent, x0, y0, x1, y1, bg, ProceduralArt.GetComicButtonSprite(), true);
            img.raycastTarget = true;
            Button btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { if (sfx) SoundManager.Instance?.PlayButtonClick(); onClick?.Invoke(); });
            Text txt = MakeTxt("Label", img.rectTransform, 0f, 0f, 1f, 1f, label, size, fg, TextAnchor.MiddleCenter, true, false);
            txt.rectTransform.offsetMin = new Vector2(8f, 10f);
            txt.rectTransform.offsetMax = new Vector2(-8f, -4f);
            return new BtnRef { Btn = btn, Img = img, Txt = txt };
        }

        private static RectTransform MakeBar(string name, Transform parent, float x0, float y0, float x1, float y1, Color bgCol, Color fillCol, out Image fill, out Text label, float pad = 4f, int size = 20)
        {
            RectTransform bg = MakePanel(name, parent, x0, y0, x1, y1, bgCol, DarkInk, 2f);
            bg.GetComponent<Image>().raycastTarget = false;
            fill = MakeImg("Fill", bg, 0f, 0f, 1f, 1f, fillCol, ProceduralArt.GetComicBarFillSprite());
            StretchFill(fill.rectTransform, pad);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = (int)Image.OriginHorizontal.Left; fill.fillAmount = 1f;
            label = size > 0 ? MakeTxt("Label", bg, 0f, 0f, 1f, 1f, "", size, Color.white, TextAnchor.MiddleCenter, true, true) : null;
            return bg;
        }

        private static Image MakeRadial(string name, Transform parent, Color col, float pad, bool cw)
        {
            Image img = MakeImg(name, parent, 0f, 0f, 1f, 1f, col, ProceduralArt.GetCircleSprite());
            if (pad != 0f) StretchFill(img.rectTransform, pad);
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Top; img.fillClockwise = cw; img.fillAmount = 0f;
            return img;
        }

        private static TouchControlButton MakeCircleTouchBtn(string name, Transform parent, string label, Vector2 pos, float size, Color bg, Color fg, int fontSize)
        {
            Image img = MakeImg(name, parent, 1f, 0f, 1f, 0f, bg, ProceduralArt.GetCircleSprite());
            img.raycastTarget = true;
            RectTransform rt = img.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(size, size);
            AddOutline(img.gameObject, DarkInk, 4f);
            MakeTxt("Label", rt, 0f, 0f, 1f, 1f, label, fontSize, fg, TextAnchor.MiddleCenter, true, (fg.r + fg.g + fg.b) > 0.6f, false, 10f);
            return img.gameObject.AddComponent<TouchControlButton>();
        }

        private static VirtualJoystick CreateVirtualJoystick(Transform parent, Vector2 pos, float outer, float knobSize)
        {
            Image bImg = MakeImg("VirtualJoystick", parent, 0f, 0f, 0f, 0f, new Color(0.10f, 0.14f, 0.24f, 0.52f), ProceduralArt.GetCircleSprite());
            bImg.raycastTarget = true;
            RectTransform rt = bImg.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(outer, outer);
            MakeImg("OuterRing", rt, 0f, 0f, 1f, 1f, new Color(0.24f, 0.90f, 1f, 0.85f), ProceduralArt.GetRingSprite());

            Image kImg = MakeImg("HandleKnob", rt, 0.5f, 0.5f, 0.5f, 0.5f, new Color(0.95f, 0.98f, 1f, 0.94f), ProceduralArt.GetCircleSprite());
            kImg.rectTransform.pivot = new Vector2(0.5f, 0.5f); kImg.rectTransform.sizeDelta = new Vector2(knobSize, knobSize);
            AddOutline(kImg.gameObject, AccentCyan, 3f);

            Text hint = MakeTxt("JoystickHint", rt, 0.5f, 0f, 0.5f, 0f, "拖动走位 / WASD", 20, new Color(0.86f, 0.94f, 1f, 0.90f), TextAnchor.MiddleCenter, true, true);
            hint.rectTransform.pivot = new Vector2(0.5f, 1f); hint.rectTransform.anchoredPosition = new Vector2(0f, -6f); hint.rectTransform.sizeDelta = new Vector2(260f, 34f);

            VirtualJoystick js = bImg.gameObject.AddComponent<VirtualJoystick>();
            js.Configure(rt, kImg.rectTransform, (outer - knobSize) * 0.52f);
            return js;
        }

        private static void AddOutline(GameObject go, Color col, float d, bool shadow = false)
        {
            Outline ol = go.AddComponent<Outline>(); ol.effectColor = col; ol.effectDistance = new Vector2(d, -d);
            if (!shadow) return;
            Shadow sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0.02f, 0.02f, 0.06f, 0.85f); sh.effectDistance = new Vector2(2.5f, -3.5f);
        }

        private static void SetAnchors(RectTransform rt, float x0, float y0, float x1, float y1) { rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = rt.offsetMax = Vector2.zero; }
        private static void StretchFill(RectTransform rt, float pad = 0f) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad); }
        private static string FormatTime(float s) { int t = Mathf.Max(0, Mathf.FloorToInt(s)); return $"{t / 60:00}:{t % 60:00}"; }
    }
}
