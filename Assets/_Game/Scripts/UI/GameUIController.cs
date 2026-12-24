using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CartoonSurvivor
{
    /// <summary>
    /// Programmatically builds and drives the entire 16:9 landscape cartoon UI
    /// (Main Menu, SafeArea HUD + Touch Controls, Boss Warning, LevelUp IAA Modal, Result Panel).
    /// Uses built-in UnityEngine.UI.Text + LegacyRuntime/Arial font to avoid TMP CJK atlas bloat on WeChat WebGL.
    /// </summary>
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

        private static Font _cachedFont;

        private GameManager _gm;
        private bool _built;
        private bool _eventsBound;

        // Root panels
        private Canvas _canvas;
        private GameObject _mainMenuPanel;
        private GameObject _hudPanel;
        private GameObject _pauseOverlay;
        private GameObject _levelUpModal;
        private GameObject _bossWarningBanner;
        private GameObject _resultPanel;
        private GameObject _leaderboardModal;
        private GameObject _talentModal;
        private GameObject _armoryModal;

        // Main menu widgets (Modern Hero Lobby)
        private Text _menuGoldText;
        private Text _menuCloudStatusText;
        private Text _heroNameplateText;
        private Text _talentModalGoldText;
        private Button _talentResetBtn;
        private Image _talentResetBtnImage;
        private Text _talentResetBtnText;
        private Button _talentCloseBtn;
        private GameObject _talentBadgeRoot;
        private Text _armoryModalTitleText;
        private Text _armoryModalGoldText;
        private Button _armoryWeaponsTabBtn;
        private Image _armoryWeaponsTabBg;
        private Text _armoryWeaponsTabText;
        private Button _armorySkillsTabBtn;
        private Image _armorySkillsTabBg;
        private Text _armorySkillsTabText;
        private GameObject _armoryWeaponsRowObj;
        private GameObject _armorySkillsRowObj;
        private int _armoryTabIndex;
        private readonly List<ArmoryCardWidgets> _armoryCards = new List<ArmoryCardWidgets>();
        private readonly List<SkillCardWidgets> _skillCards = new List<SkillCardWidgets>();
        private Image _lobbyHeroImage;
        private RectTransform _lobbyHeroRect;
        private Vector2 _lobbyHeroBaseAnchoredPos;
        private int _lastLobbyHeroWeaponId = -1;
        private float _lobbyHeroPopTimer;
        private RectTransform _lobbySpotRingRect;
        private int _selectedStageIdx;
        private bool _stageSelectionInitialized;
        private Image _showcaseBgImg;
        private Image _showcaseBossImg;
        private Image _showcaseAccentStripe;
        private Text _showcaseIndexText;
        private Text _showcaseTitleText;
        private Text _showcaseSubText;
        private Text _showcaseRewardText;
        private Button _showcasePrevBtn;
        private Button _showcaseNextBtn;
        private Button _lobbyPlayBtn;
        private Image _lobbyPlayBtnImage;
        private Text _lobbyPlayBtnText;
        private bool _lobbyPlayUnlocked;
        private Text _leaderboardBodyText;
        private Text _leaderboardMyRankText;
        private readonly List<LeaderboardRowWidgets> _leaderboardRows = new List<LeaderboardRowWidgets>();
        private readonly List<TalentCardWidgets> _talentCards = new List<TalentCardWidgets>();

        // HUD widgets
        private Image _hpFill;
        private Text _hpText;
        private Image _expFill;
        private Text _expText;
        private Text _loadoutText;
        private Text _stageWaveText;
        private Image _waveProgressFill;
        private GameObject _bossBarRoot;
        private Image _bossHpFill;
        private Text _bossHpText;
        private Text _killsGoldText;
        private GameObject _rapidFireBadge;
        private Text _rapidFireText;
        private GameObject _comboBadgeRoot;
        private Image _comboBadgeBg;
        private Text _comboBadgeText;
        private GameObject _firstRunTrialBanner;
        private GameObject _toastRoot;
        private Text _toastText;
        private float _toastTimer;

        // Touch controls & audio toggle
        private VirtualJoystick _joystick;
        private Vector2 _joystickDir;
        private TouchControlButton _dashBtn;
        private Image _dashCooldownOverlay;
        private Text _dashLabel;
        private TouchControlButton _skillBtn;
        private Image _skillIconImage;
        private Image _skillOuterRing;
        private Image _skillCooldownOverlay;
        private Text _skillCooldownText;
        private Text _skillNameText;
        private int _lastHudSkillId = -1;
        private TouchControlButton _ultBtn;
        private Image _ultChargeFill;
        private Image _ultOuterRing;
        private Text _ultLabel;
        private Image _ultComboBg;
        private Text _ultComboText;
        private Button _ammoReloadBtn;
        private Image _ammoFill;
        private Text _ammoText;
        private Image _muteBtnImage;
        private Text _muteBtnText;
        private bool _isPaused;

        // Boss warning widgets
        private CanvasGroup _bossWarningGroup;
        private Text _bossWarningSubText;

        // LevelUp modal widgets
        private Text _levelUpTitleText;
        private readonly List<ChoiceCardWidgets> _choiceCards = new List<ChoiceCardWidgets>();
        private Button _refreshChoicesBtn;
        private Text _refreshChoicesText;
        private Button _takeAllBtn;
        private Image _takeAllBtnImage;
        private Text _takeAllBtnText;
        private List<UpgradeChoice> _currentChoices = new List<UpgradeChoice>();
        private bool _refreshedThisModal;

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
        private GameObject _gmPanel;
        private Button _gmGodModeBtn;
        private Image _gmGodModeBtnImage;
        private Text _gmGodModeBtnText;
        private readonly Button[] _gmWeaponBtns = new Button[SaveData.PrimaryWeaponCount];
        private readonly Image[] _gmWeaponBtnImages = new Image[SaveData.PrimaryWeaponCount];
        private readonly Text[] _gmWeaponBtnTexts = new Text[SaveData.PrimaryWeaponCount];
#endif

        // Result panel widgets
        private Text _resultHeaderText;
        private Text _resultStatsText;
        private Button _reviveBtn;
        private Button _doubleGoldBtn;
        private Text _doubleGoldBtnText;

        private class TalentCardWidgets
        {
            public TalentType Type;
            public Text NameText;
            public Text LevelText;
            public Image LevelFill;
            public Text DescText;
            public Button UpgradeButton;
            public Image UpgradeButtonImage;
            public Text UpgradeButtonText;
        }

        private class ArmoryCardWidgets
        {
            public int WeaponId;
            public GameObject PromoBadgeRoot;
            public Text StatusTagText;
            public Text NameText;
            public Text DescText;
            public Button PrimaryButton;
            public Image PrimaryButtonImage;
            public Text PrimaryButtonText;
            public Button TrialButton;
            public Image TrialButtonImage;
            public Text TrialButtonText;
        }

        private class SkillCardWidgets
        {
            public int SkillId;
            public Text StatusTagText;
            public Text CooldownTagText;
            public Text NameText;
            public Text SynergyTagText;
            public Text DescText;
            public Button ActionButton;
            public Image ActionButtonImage;
            public Text ActionButtonText;
            public Button UpgradeButton;
            public Image UpgradeButtonImage;
            public Text UpgradeButtonText;
        }

        private class ChoiceCardWidgets
        {
            public GameObject Root;
            public Button Button;
            public Image BadgeImage;
            public Text BadgeText;
            public Image IconBg;
            public Image IconImage;
            public Text TitleText;
            public Text DescText;
            public UpgradeChoice BoundChoice;
        }

        private class LeaderboardRowWidgets
        {
            public GameObject Root;
            public Image RowBg;
            public Image RankBadge;
            public Text RankText;
            public Text NameText;
            public Text StageText;
            public Text KillsText;
            public Text TimeText;
        }

        public static Font GetBuiltinFont()
        {
            if (_cachedFont != null)
            {
                return _cachedFont;
            }

            _cachedFont = Resources.Load<Font>("Fonts/CartoonCN");
            if (_cachedFont == null)
            {
                _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (_cachedFont == null)
            {
                _cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            if (_cachedFont == null)
            {
                try
                {
                    _cachedFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "PingFang SC", "Microsoft YaHei", "Arial" }, 24);
                }
                catch
                {
                    // WebGL fallback already attempted via built-in resources.
                }
            }

            return _cachedFont;
        }

        public void Initialize(GameManager manager)
        {
            if (manager != null)
            {
                _gm = manager;
            }
            EnsureBuiltAndBound();
        }

        private void Start()
        {
            EnsureBuiltAndBound();
        }

        private void OnDestroy()
        {
            if (_isPaused)
            {
                Time.timeScale = 1f;
                _isPaused = false;
            }

            if (_gm != null && _eventsBound)
            {
                _gm.OnStateChanged -= HandleStateChanged;
                _gm.OnLevelUpRequested -= HandleLevelUpRequested;
                _gm.OnToastMessage -= HandleToastMessage;
                _gm.OnSaveUpdated -= HandleSaveUpdated;
                _eventsBound = false;
            }
        }

        private void EnsureBuiltAndBound()
        {
            if (_gm == null)
            {
                _gm = GameManager.Instance != null ? GameManager.Instance : FindObjectOfType<GameManager>();
            }

            if (!_built)
            {
                BuildUI();
                _built = true;
            }

            if (_gm != null && !_eventsBound)
            {
                _gm.EnsureCatalog();
                _gm.OnStateChanged += HandleStateChanged;
                _gm.OnLevelUpRequested += HandleLevelUpRequested;
                _gm.OnToastMessage += HandleToastMessage;
                _gm.OnSaveUpdated += HandleSaveUpdated;
                _eventsBound = true;

                SelectDefaultUnlockedStage();
                HandleStateChanged(_gm.State);
            }
        }

        private void Update()
        {
            if (!_eventsBound)
            {
                EnsureBuiltAndBound();
                if (!_eventsBound)
                {
                    return;
                }
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastRoot != null)
                {
                    _toastRoot.SetActive(false);
                }
            }

            if (_gm.State == GameState.MainMenu)
            {
                UpdateLobbyAnimations();
            }

            if (_gm.State == GameState.BossWarning && _bossWarningGroup != null)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 11f);
                _bossWarningGroup.alpha = pulse;
            }

            if (_gm.State == GameState.Playing || _gm.State == GameState.BossWarning)
            {
                UpdateHudValues();
                PushTouchMoveInput();
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            if (Input.GetKeyDown(KeyCode.F9))
            {
                ToggleGmPanel();
            }
#endif
        }

        private void HandleStateChanged(GameState state)
        {
            if (_isPaused && state != GameState.Playing)
            {
                SetPaused(false);
            }

            if (state != GameState.Playing && state != GameState.BossWarning)
            {
                ResetTouchControls();
            }

            if (state != GameState.MainMenu)
            {
                if (_talentModal != null) _talentModal.SetActive(false);
                if (_armoryModal != null) _armoryModal.SetActive(false);
                if (_leaderboardModal != null) _leaderboardModal.SetActive(false);
            }

            _mainMenuPanel.SetActive(state == GameState.MainMenu);
            bool inCombat = state == GameState.Playing || state == GameState.BossWarning || state == GameState.LevelUp;
            _hudPanel.SetActive(inCombat);
            _bossWarningBanner.SetActive(state == GameState.BossWarning);
            _levelUpModal.SetActive(state == GameState.LevelUp);
            _resultPanel.SetActive(state == GameState.Victory || state == GameState.Defeat);

            if (state == GameState.MainMenu)
            {
                if (!_stageSelectionInitialized)
                {
                    SelectDefaultUnlockedStage();
                }
                RefreshMainMenu();
            }
            else if (state == GameState.BossWarning)
            {
                string bossName = _gm.CurrentStage != null && _gm.CurrentStage.bossEnemy != null
                    ? _gm.CurrentStage.bossEnemy.displayName
                    : "街区霸主";
                _bossWarningSubText.text = $"「{bossName}」正在切入主干道，注意红框预警!";
            }
            else if (state == GameState.Victory || state == GameState.Defeat)
            {
                RefreshResultPanel();
            }
        }

        private void HandleLevelUpRequested(List<UpgradeChoice> choices, bool fromBlindBox)
        {
            _refreshedThisModal = false;
            _levelUpTitleText.text = fromBlindBox
                ? "幸运盲盒 · 免费技能三选一!"
                : $"升至 Lv.{_gm.PlayerLevel} · 选择强化";
            PopulateLevelUpChoices(choices);
            _levelUpModal.SetActive(true);
            ResetTouchControls();
        }

        private void HandleToastMessage(string message)
        {
            if (string.IsNullOrEmpty(message) || _toastRoot == null)
            {
                return;
            }

            _toastText.text = message;
            _toastRoot.SetActive(true);
            _toastTimer = 2.4f;
        }

        private void HandleSaveUpdated()
        {
            if (_gm == null) return;
            if (_gm.State == GameState.MainMenu)
            {
                RefreshMainMenu();
            }
            else if (_gm.State == GameState.Victory || _gm.State == GameState.Defeat)
            {
                RefreshResultPanel();
            }
        }

        // ==================== UI Construction ====================

        private void BuildUI()
        {
            _canvas = gameObject.GetComponent<Canvas>();
            if (_canvas == null)
            {
                _canvas = gameObject.AddComponent<Canvas>();
            }
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = gameObject.AddComponent<CanvasScaler>();
            }
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (gameObject.GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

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
            _mainMenuPanel = CreateStretchObject("MainMenuPanel", transform);
            Image bg = _mainMenuPanel.AddComponent<Image>();
            Sprite lobbyBg = Resources.Load<Sprite>("Art/lobby_bg");
            if (lobbyBg == null)
            {
                lobbyBg = Resources.Load<Sprite>("Art/bg_stage1");
            }
            if (lobbyBg != null)
            {
                bg.sprite = lobbyBg;
                bg.color = new Color(0.94f, 0.95f, 1f, 1f);
            }
            else
            {
                bg.sprite = ProceduralArt.GetRectSprite();
                bg.color = new Color(0.08f, 0.10f, 0.18f, 0.96f);
            }

            // Very subtle halftone tint so the neon street alley backdrop shines through
            AddHalftoneOverlay(_mainMenuPanel.transform, new Color(1f, 1f, 1f, 0.16f));

            // Sleek top & bottom neon edge trim
            Image topTrim = CreateImage("TopNeonTrim", _mainMenuPanel.transform, AccentYellow);
            SetAnchors(topTrim.rectTransform, new Vector2(0f, 0.993f), new Vector2(1f, 1f));
            topTrim.raycastTarget = false;
            Image botTrim = CreateImage("BotNeonTrim", _mainMenuPanel.transform, AccentCyan);
            SetAnchors(botTrim.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.007f));
            botTrim.raycastTarget = false;

            GameObject safeRoot = CreateStretchObject("SafeRoot", _mainMenuPanel.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            // ---- Top-Left Floating Comic Title + Compact Subtitle Pill (NO giant dark header box) ----
            Text title = CreateText("GameTitle", safeRoot.transform, "都市割草大作战", 56, AccentYellow, TextAnchor.MiddleLeft, true, true);
            SetAnchors(title.rectTransform, new Vector2(0.035f, 0.855f), new Vector2(0.54f, 0.97f));
            Outline titleOl = title.GetComponent<Outline>();
            if (titleOl != null)
            {
                titleOl.effectColor = DarkInk;
                titleOl.effectDistance = new Vector2(3.5f, -3.5f);
            }
            Shadow titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            titleShadow.effectDistance = new Vector2(5f, -5f);

            RectTransform subPill = CreatePanel("SubPill", safeRoot.transform, new Color(0.07f, 0.11f, 0.21f, 0.88f), AccentCyan, 2f);
            SetAnchors(subPill, new Vector2(0.035f, 0.79f), new Vector2(0.38f, 0.845f));
            Text subtitle = CreateText("GameSubtitle", subPill, "360° 街头割草 · 武器组合大招", 20, AccentCyan, TextAnchor.MiddleCenter, true, false);
            StretchFill(subtitle.rectTransform, 4f);

            // ---- Top-Right Sleek Floating Pills (Cloud Status + Gold + optional GM corner button) ----
            RectTransform cloudPill = CreatePanel("CloudStatusPill", safeRoot.transform, new Color(0.08f, 0.11f, 0.20f, 0.88f), DarkInk, 2f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            SetAnchors(cloudPill, new Vector2(0.575f, 0.878f), new Vector2(0.745f, 0.954f));
#else
            SetAnchors(cloudPill, new Vector2(0.61f, 0.878f), new Vector2(0.785f, 0.954f));
#endif
            _menuCloudStatusText = CreateText("CloudStatus", cloudPill, "本地模式", 21, new Color(0.80f, 0.88f, 0.96f), TextAnchor.MiddleCenter, true, false);
            StretchFill(_menuCloudStatusText.rectTransform, 4f);

            RectTransform goldPill = CreatePanel("GoldPill", safeRoot.transform, new Color(0.09f, 0.11f, 0.20f, 0.94f), AccentYellow, 3f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            SetAnchors(goldPill, new Vector2(0.758f, 0.87f), new Vector2(0.916f, 0.96f));
#else
            SetAnchors(goldPill, new Vector2(0.798f, 0.87f), new Vector2(0.965f, 0.96f));
#endif
            _menuGoldText = CreateText("GoldText", goldPill, "金币: 0", 30, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_menuGoldText.rectTransform, 4f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            Button menuGmBtn = CreateButton("MenuGmBtn", safeRoot.transform, "GM", new Color(0.32f, 0.16f, 0.42f, 0.92f), AccentYellow, 20, ToggleGmPanel);
            SetAnchors(menuGmBtn.GetComponent<RectTransform>(), new Vector2(0.928f, 0.880f), new Vector2(0.985f, 0.952f));
#endif

            // ---- Left-Center HERO SPOTLIGHT STAGE (0.08..0.54, 0.16..0.78) ----
            GameObject spotRoot = CreateStretchObject("HeroSpotlightStage", safeRoot.transform);
            SetAnchors(spotRoot.GetComponent<RectTransform>(), new Vector2(0.08f, 0.16f), new Vector2(0.54f, 0.78f));

            // Ground neon spotlight halo + perspective-squashed slowly rotating ink brush ring
            Image floorGlow = CreateImage("FloorGlow", spotRoot.transform, new Color(0.14f, 0.90f, 1f, 0.40f), ProceduralArt.GetGlowSprite());
            SetAnchors(floorGlow.rectTransform, new Vector2(0.10f, 0.05f), new Vector2(0.90f, 0.34f));
            floorGlow.raycastTarget = false;

            GameObject ringSquash = CreateStretchObject("FloorRingSquash", spotRoot.transform);
            RectTransform ringSquashRt = ringSquash.GetComponent<RectTransform>();
            SetAnchors(ringSquashRt, new Vector2(0.14f, 0.04f), new Vector2(0.86f, 0.36f));
            ringSquashRt.localScale = new Vector3(1f, 0.44f, 1f);

            Image spotRing = CreateImage("FloorInkRing", ringSquashRt, new Color(1f, 0.84f, 0.14f, 0.78f), ProceduralArt.GetInkBrushRingSprite());
            StretchFill(spotRing.rectTransform);
            spotRing.preserveAspect = true;
            spotRing.raycastTarget = false;
            _lobbySpotRingRect = spotRing.rectTransform;

            // Large animated Hero Rooster standing tall on spotlight
            GameObject heroSlot = CreateStretchObject("HeroPortraitSlot", safeRoot.transform);
            SetAnchors(heroSlot.GetComponent<RectTransform>(), new Vector2(0.13f, 0.24f), new Vector2(0.49f, 0.77f));

            Sprite heroArt = Resources.Load<Sprite>("Art/hero_player");
            _lobbyHeroImage = CreateImage("LobbyHeroArt", heroSlot.transform, Color.white, heroArt != null ? heroArt : ProceduralArt.GetStarSprite());
            StretchFill(_lobbyHeroImage.rectTransform);
            _lobbyHeroImage.preserveAspect = true;
            _lobbyHeroImage.raycastTarget = false;
            _lobbyHeroRect = _lobbyHeroImage.rectTransform;
            _lobbyHeroBaseAnchoredPos = _lobbyHeroRect.anchoredPosition;

            // Compact hero nameplate below feet (shows equipped weapon + tactical skill level)
            RectTransform heroTag = CreatePanel("HeroNameplate", safeRoot.transform, new Color(0.08f, 0.10f, 0.18f, 0.90f), AccentCyan, 2f);
            SetAnchors(heroTag, new Vector2(0.045f, 0.172f), new Vector2(0.560f, 0.236f));
            _heroNameplateText = CreateText("HeroNameText", heroTag, "墨影暴走潮鸡 · 战术手枪 · 急救医疗包Lv.1", 19, Color.white, TextAnchor.MiddleCenter, true, true);
            StretchFill(_heroNameplateText.rectTransform, 6f);

            // ---- Right Side Sleek Single-Stage Showcase Carousel (0.58..0.965, 0.27..0.82) ----
            RectTransform showcase = CreatePanel("StageShowcaseCard", safeRoot.transform, new Color(0.12f, 0.14f, 0.23f, 0.92f), DarkInk, 4f);
            SetAnchors(showcase, new Vector2(0.58f, 0.27f), new Vector2(0.965f, 0.82f));

            // Top stage switcher row: [<]  [第 1 关 / 3]  [>]
            GameObject navRow = CreateStretchObject("StageNavRow", showcase);
            SetAnchors(navRow.GetComponent<RectTransform>(), new Vector2(0.04f, 0.835f), new Vector2(0.96f, 0.96f));

            _showcasePrevBtn = CreateButton("PrevStageBtn", navRow.transform, "<", new Color(0.22f, 0.27f, 0.42f, 1f), AccentYellow, 32, () => StepSelectedStage(-1));
            SetAnchors(_showcasePrevBtn.GetComponent<RectTransform>(), new Vector2(0.00f, 0.04f), new Vector2(0.16f, 0.96f));

            _showcaseAccentStripe = CreateImage("StageBadgePill", navRow.transform, AccentYellow, ProceduralArt.GetComicButtonSprite());
            _showcaseAccentStripe.type = Image.Type.Sliced;
            SetAnchors(_showcaseAccentStripe.rectTransform, new Vector2(0.19f, 0.04f), new Vector2(0.81f, 0.96f));
            _showcaseAccentStripe.raycastTarget = false;
            _showcaseIndexText = CreateText("StageIdxText", _showcaseAccentStripe.rectTransform, "第 1 关 / 3", 27, DarkInk, TextAnchor.MiddleCenter, true, false);
            StretchFill(_showcaseIndexText.rectTransform, 2f);

            _showcaseNextBtn = CreateButton("NextStageBtn", navRow.transform, ">", new Color(0.22f, 0.27f, 0.42f, 1f), AccentYellow, 32, () => StepSelectedStage(1));
            SetAnchors(_showcaseNextBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.04f), new Vector2(1.00f, 0.96f));

            // Large crisp 16:9 map preview + prominent Boss portrait
            RectTransform previewFrame = CreatePanel("ShowcasePreview", showcase, new Color(0.07f, 0.09f, 0.15f, 1f), DarkInk, 3f);
            SetAnchors(previewFrame, new Vector2(0.04f, 0.34f), new Vector2(0.96f, 0.805f));

            _showcaseBgImg = CreateImage("MapPreview", previewFrame, new Color(0.90f, 0.92f, 0.98f, 1f), ProceduralArt.GetRectSprite());
            StretchFill(_showcaseBgImg.rectTransform, 4f);
            _showcaseBgImg.raycastTarget = false;

            Image previewScrim = CreateImage("Scrim", previewFrame, new Color(0.04f, 0.05f, 0.11f, 0.56f));
            SetAnchors(previewScrim.rectTransform, new Vector2(0.01f, 0.01f), new Vector2(0.99f, 0.38f));
            previewScrim.raycastTarget = false;

            _showcaseBossImg = CreateImage("BossPreview", previewFrame, Color.white, ProceduralArt.GetStarSprite());
            SetAnchors(_showcaseBossImg.rectTransform, new Vector2(0.55f, 0.04f), new Vector2(0.98f, 0.97f));
            _showcaseBossImg.preserveAspect = true;
            _showcaseBossImg.raycastTarget = false;

            _showcaseTitleText = CreateText("StageTitle", previewFrame, "深夜便利店夜市街", 30, Color.white, TextAnchor.MiddleLeft, true, true);
            SetAnchors(_showcaseTitleText.rectTransform, new Vector2(0.04f, 0.03f), new Vector2(0.62f, 0.37f));

            _showcaseSubText = CreateText("StageSub", showcase, "暖黄路灯与失控街区", 21, new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleCenter, true, false);
            SetAnchors(_showcaseSubText.rectTransform, new Vector2(0.05f, 0.205f), new Vector2(0.95f, 0.325f));

            RectTransform rewardPill = CreatePanel("RewardPill", showcase, new Color(0.09f, 0.11f, 0.19f, 0.95f), AccentYellow, 2f);
            SetAnchors(rewardPill, new Vector2(0.14f, 0.055f), new Vector2(0.86f, 0.19f));
            _showcaseRewardText = CreateText("StageReward", rewardPill, "通关奖励: +120 金币", 23, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_showcaseRewardText.rectTransform, 4f);

            // ---- ONE MASSIVE Brawl-Stars Style PLAY BUTTON (0.58..0.965, 0.06..0.24) ----
            _lobbyPlayBtn = CreateButton("LobbyPlayBtn", safeRoot.transform, "开始出击!", AccentGreen, DarkInk, 40, OnClickLobbyPlay);
            RectTransform playRt = _lobbyPlayBtn.GetComponent<RectTransform>();
            SetAnchors(playRt, new Vector2(0.58f, 0.06f), new Vector2(0.965f, 0.24f));
            _lobbyPlayBtnImage = _lobbyPlayBtn.GetComponent<Image>();
            _lobbyPlayBtnText = _lobbyPlayBtn.GetComponentInChildren<Text>();

            // ---- Bottom-Left Clean Floating Action Buttons (局外天赋 + 军械库 + 局外技能 + 排行榜) ----
            Button talentBtn = CreateButton("OpenTalentBtn", safeRoot.transform, "局外天赋", AccentOrange, DarkInk, 23, OpenTalentModal);
            RectTransform talentBtnRt = talentBtn.GetComponent<RectTransform>();
            SetAnchors(talentBtnRt, new Vector2(0.030f, 0.05f), new Vector2(0.155f, 0.145f));

            // Auto-toggled red/yellow "可升级!" badge pill on top-right corner of Talent button
            RectTransform badgeRt = CreatePanel("UpgradeableBadge", talentBtnRt, AccentRed, AccentYellow, 2f);
            badgeRt.anchorMin = new Vector2(0.45f, 0.75f);
            badgeRt.anchorMax = new Vector2(1.04f, 1.25f);
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;
            badgeRt.GetComponent<Image>().raycastTarget = false;
            Text badgeTxt = CreateText("BadgeTxt", badgeRt, "可升级!", 16, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(badgeTxt.rectTransform, 2f);
            _talentBadgeRoot = badgeRt.gameObject;
            _talentBadgeRoot.SetActive(false);

            Button armoryBtn = CreateButton("OpenArmoryBtn", safeRoot.transform, "军械库", AccentYellow, DarkInk, 23, () => OpenArmoryModal(0));
            SetAnchors(armoryBtn.GetComponent<RectTransform>(), new Vector2(0.165f, 0.05f), new Vector2(0.290f, 0.145f));

            Button skillBtn = CreateButton("OpenSkillBtn", safeRoot.transform, "局外技能", AccentMagenta, Color.white, 23, () => OpenArmoryModal(1));
            SetAnchors(skillBtn.GetComponent<RectTransform>(), new Vector2(0.300f, 0.05f), new Vector2(0.425f, 0.145f));

            Button rankBtn = CreateButton("LeaderboardBtn", safeRoot.transform, "排行榜", AccentCyan, DarkInk, 23, OpenLeaderboardModal);
            SetAnchors(rankBtn.GetComponent<RectTransform>(), new Vector2(0.435f, 0.05f), new Vector2(0.555f, 0.145f));
        }

        private void BuildTalentModal()
        {
            _talentModal = CreateStretchObject("TalentModal", transform);
            Image dim = _talentModal.AddComponent<Image>();
            dim.sprite = ProceduralArt.GetRectSprite();
            dim.color = new Color(0.04f, 0.05f, 0.10f, 0.84f);
            AddHalftoneOverlay(_talentModal.transform, new Color(0.22f, 0.90f, 0.44f, 0.24f));

            GameObject safeRoot = CreateStretchObject("TalentModalSafe", _talentModal.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            RectTransform frame = CreatePanel("TalentModalFrame", safeRoot.transform, PanelBg, AccentGreen, 5f);
            SetAnchors(frame, new Vector2(0.045f, 0.06f), new Vector2(0.955f, 0.94f));

            Text title = CreateText("TalentModalTitle", frame, "局外永久天赋 · 金币强化", 36, AccentYellow, TextAnchor.MiddleLeft, true, true);
            SetAnchors(title.rectTransform, new Vector2(0.03f, 0.88f), new Vector2(0.64f, 0.97f));

            RectTransform goldPill = CreatePanel("TalentGoldPill", frame, new Color(0.09f, 0.11f, 0.19f, 1f), AccentYellow, 3f);
            SetAnchors(goldPill, new Vector2(0.71f, 0.885f), new Vector2(0.97f, 0.965f));
            _talentModalGoldText = CreateText("TalentGoldText", goldPill, "金币: 0", 26, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_talentModalGoldText.rectTransform, 4f);

            // 2-row x 4-column grid using two HorizontalLayoutGroup rows (rock-solid with ScaleWithScreenSize)
            TalentType[] row1Talents =
            {
                TalentType.Attack,
                TalentType.MaxHp,
                TalentType.MoveSpeed,
                TalentType.GoldGain
            };
            TalentType[] row2Talents =
            {
                TalentType.Magnet,
                TalentType.Radar,
                TalentType.DashMine,
                TalentType.Airdrop
            };

            _talentCards.Clear();
            BuildTalentRow(frame, "TalentCardsRow1", new Vector2(0.03f, 0.525f), new Vector2(0.97f, 0.86f), row1Talents);
            BuildTalentRow(frame, "TalentCardsRow2", new Vector2(0.03f, 0.175f), new Vector2(0.97f, 0.51f), row2Talents);

            _talentResetBtn = CreateButton("AdResetTalentBtn", frame, "看广告重置 (退还 0 金币)", AccentMagenta, Color.white, 24, () =>
            {
                if (_gm != null)
                {
                    _gm.TryAdResetTalents(RefreshMainMenu);
                }
            });
            SetAnchors(_talentResetBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.04f), new Vector2(0.58f, 0.145f));
            _talentResetBtnImage = _talentResetBtn.GetComponent<Image>();
            _talentResetBtnText = _talentResetBtn.GetComponentInChildren<Text>();

            _talentCloseBtn = CreateButton("CloseTalentBtn", frame, "关闭", AccentYellow, DarkInk, 26, () =>
            {
                if (_talentModal != null) _talentModal.SetActive(false);
            });
            SetAnchors(_talentCloseBtn.GetComponent<RectTransform>(), new Vector2(0.62f, 0.04f), new Vector2(0.86f, 0.145f));

            _talentModal.SetActive(false);
        }

        private void BuildTalentRow(Transform parent, string rowName, Vector2 anchorMin, Vector2 anchorMax, TalentType[] talents)
        {
            GameObject rowObj = CreateStretchObject(rowName, parent);
            RectTransform rowRt = rowObj.GetComponent<RectTransform>();
            SetAnchors(rowRt, anchorMin, anchorMax);
            HorizontalLayoutGroup layout = rowObj.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            for (int i = 0; i < talents.Length; i++)
            {
                _talentCards.Add(BuildTalentCard(rowRt, talents[i]));
            }
        }

        private void OpenTalentModal()
        {
            if (_talentModal == null) return;
            _talentModal.SetActive(true);
            RefreshMainMenu();
        }

        private void BuildArmoryModal()
        {
            _armoryModal = CreateStretchObject("ArmoryModal", transform);
            Image dim = _armoryModal.AddComponent<Image>();
            dim.sprite = ProceduralArt.GetRectSprite();
            dim.color = new Color(0.04f, 0.05f, 0.10f, 0.86f);
            AddHalftoneOverlay(_armoryModal.transform, new Color(1f, 0.84f, 0.14f, 0.22f));

            GameObject safeRoot = CreateStretchObject("ArmoryModalSafe", _armoryModal.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            RectTransform frame = CreatePanel("ArmoryModalFrame", safeRoot.transform, PanelBg, AccentYellow, 5f);
            SetAnchors(frame, new Vector2(0.045f, 0.08f), new Vector2(0.955f, 0.92f));

            _armoryModalTitleText = CreateText("ArmoryModalTitle", frame, "街头军械库 · 主武器", 32, AccentYellow, TextAnchor.MiddleLeft, true, true);
            SetAnchors(_armoryModalTitleText.rectTransform, new Vector2(0.035f, 0.865f), new Vector2(0.385f, 0.965f));

            // 2-Tab switcher: 主武器 | 局外技能
            _armoryWeaponsTabBtn = CreateButton("ArmoryTabWeapons", frame, "主武器", AccentYellow, DarkInk, 23, () => SetArmoryTab(0));
            SetAnchors(_armoryWeaponsTabBtn.GetComponent<RectTransform>(), new Vector2(0.395f, 0.872f), new Vector2(0.535f, 0.955f));
            _armoryWeaponsTabBg = _armoryWeaponsTabBtn.GetComponent<Image>();
            _armoryWeaponsTabText = _armoryWeaponsTabBtn.GetComponentInChildren<Text>();

            _armorySkillsTabBtn = CreateButton("ArmoryTabSkills", frame, "局外技能", DisabledGray, Color.white, 23, () => SetArmoryTab(1));
            SetAnchors(_armorySkillsTabBtn.GetComponent<RectTransform>(), new Vector2(0.548f, 0.872f), new Vector2(0.688f, 0.955f));
            _armorySkillsTabBg = _armorySkillsTabBtn.GetComponent<Image>();
            _armorySkillsTabText = _armorySkillsTabBtn.GetComponentInChildren<Text>();

            RectTransform goldPill = CreatePanel("ArmoryGoldPill", frame, new Color(0.09f, 0.11f, 0.19f, 1f), AccentYellow, 3f);
            SetAnchors(goldPill, new Vector2(0.71f, 0.87f), new Vector2(0.965f, 0.955f));
            _armoryModalGoldText = CreateText("ArmoryGoldText", goldPill, "金币: 0", 26, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_armoryModalGoldText.rectTransform, 4f);

            // Tab 0: 4 Primary Weapons
            _armoryWeaponsRowObj = CreateStretchObject("ArmoryCardsRow", frame);
            RectTransform rowRt = _armoryWeaponsRowObj.GetComponent<RectTransform>();
            SetAnchors(rowRt, new Vector2(0.035f, 0.185f), new Vector2(0.965f, 0.84f));
            HorizontalLayoutGroup layout = _armoryWeaponsRowObj.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 18f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            _armoryCards.Clear();
            for (int weaponId = 0; weaponId < SaveData.PrimaryWeaponCount; weaponId++)
            {
                _armoryCards.Add(BuildArmoryCard(rowRt, weaponId));
            }

            // Tab 1: 4 Tactical Active Skills
            _armorySkillsRowObj = CreateStretchObject("SkillCardsRow", frame);
            RectTransform skillsRt = _armorySkillsRowObj.GetComponent<RectTransform>();
            SetAnchors(skillsRt, new Vector2(0.035f, 0.185f), new Vector2(0.965f, 0.84f));
            HorizontalLayoutGroup skillsLayout = _armorySkillsRowObj.AddComponent<HorizontalLayoutGroup>();
            skillsLayout.spacing = 18f;
            skillsLayout.childControlWidth = true;
            skillsLayout.childControlHeight = true;
            skillsLayout.childForceExpandWidth = true;
            skillsLayout.childForceExpandHeight = true;

            _skillCards.Clear();
            for (int skillId = 0; skillId < SaveData.TacticalSkillCount; skillId++)
            {
                _skillCards.Add(BuildSkillCard(skillsRt, skillId));
            }
            _armorySkillsRowObj.SetActive(false);

            Button closeBtn = CreateButton("CloseArmoryBtn", frame, "关闭", AccentYellow, DarkInk, 26, () =>
            {
                if (_armoryModal != null) _armoryModal.SetActive(false);
            });
            SetAnchors(closeBtn.GetComponent<RectTransform>(), new Vector2(0.36f, 0.045f), new Vector2(0.64f, 0.15f));

            _armoryModal.SetActive(false);
        }

        private ArmoryCardWidgets BuildArmoryCard(Transform parent, int weaponId)
        {
            Color accent = GetPrimaryWeaponAccentColor(weaponId);
            RectTransform card = CreatePanel($"ArmoryCard_{weaponId}", parent, CardBg, DarkInk, 4f);

            Image topBar = CreateImage("TopBar", card, accent);
            SetAnchors(topBar.rectTransform, new Vector2(0.03f, 0.935f), new Vector2(0.97f, 0.975f));
            topBar.raycastTarget = false;

            // Status / Price badge
            RectTransform tagPill = CreatePanel("StatusPill", card, new Color(0.09f, 0.11f, 0.19f, 0.95f), DarkInk, 2f);
            SetAnchors(tagPill, new Vector2(0.08f, 0.825f), new Vector2(0.92f, 0.915f));
            Text statusTagText = CreateText("StatusTag", tagPill, "售价: 0 金币", 19, AccentYellow, TextAnchor.MiddleCenter, true, false);
            StretchFill(statusTagText.rectTransform, 4f);

            // Weapon icon medallion
            Image iconMedallion = CreateImage("WeaponIconBg", card,
                new Color(accent.r * 0.28f + 0.08f, accent.g * 0.28f + 0.08f, accent.b * 0.28f + 0.14f, 1f),
                ProceduralArt.GetCircleSprite());
            SetAnchors(iconMedallion.rectTransform, new Vector2(0.24f, 0.575f), new Vector2(0.76f, 0.805f));
            iconMedallion.preserveAspect = true;
            iconMedallion.raycastTarget = false;
            Outline iconOl = iconMedallion.gameObject.AddComponent<Outline>();
            iconOl.effectColor = DarkInk;
            iconOl.effectDistance = new Vector2(3f, -3f);

            Sprite weaponSprite = Resources.Load<Sprite>(SaveData.GetPrimaryWeaponArtPath(weaponId));
            Image iconArt = CreateImage("WeaponIconArt", iconMedallion.rectTransform,
                weaponSprite != null ? Color.white : accent,
                weaponSprite != null ? weaponSprite : ProceduralArt.GetStarSprite());
            StretchFill(iconArt.rectTransform, 10f);
            iconArt.preserveAspect = true;
            iconArt.raycastTarget = false;

            // Vibrant badge for Minigun first-run free trial promo
            RectTransform promoRt = CreatePanel("FirstRunPromoBadge", card, AccentMagenta, AccentYellow, 2f);
            SetAnchors(promoRt, new Vector2(0.08f, 0.745f), new Vector2(0.92f, 0.825f));
            promoRt.GetComponent<Image>().raycastTarget = false;
            Text promoTxt = CreateText("PromoText", promoRt, "新号首局免费爽玩!", 17, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(promoTxt.rectTransform, 2f);
            promoRt.gameObject.SetActive(false);

            Text nameText = CreateText("WeaponName", card, SaveData.GetPrimaryWeaponName(weaponId), 25, AccentYellow, TextAnchor.MiddleCenter, true, true);
            SetAnchors(nameText.rectTransform, new Vector2(0.05f, 0.490f), new Vector2(0.95f, 0.570f));

            // Weapon exclusive ultimate badge
            GetPrimaryWeaponUltimateColors(weaponId, out Color ultPrimary, out Color ultSecondary);
            RectTransform ultPill = CreatePanel("WeaponUltPill", card,
                new Color(ultPrimary.r * 0.24f + 0.06f, ultPrimary.g * 0.24f + 0.06f, ultPrimary.b * 0.24f + 0.10f, 0.96f),
                ultPrimary, 1.5f);
            SetAnchors(ultPill, new Vector2(0.06f, 0.425f), new Vector2(0.94f, 0.486f));
            ultPill.GetComponent<Image>().raycastTarget = false;
            Text ultTagText = CreateText("WeaponUltTag", ultPill, $"专属大招：{SaveData.GetPrimaryWeaponUltimateName(weaponId)}", 16, ultSecondary, TextAnchor.MiddleCenter, true, false);
            ultTagText.resizeTextForBestFit = true;
            ultTagText.resizeTextMinSize = 13;
            ultTagText.resizeTextMaxSize = 16;
            StretchFill(ultTagText.rectTransform, 4f);

            Text descText = CreateText("WeaponDesc", card, SaveData.GetPrimaryWeaponDesc(weaponId), 16, new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleCenter, false, false);
            descText.horizontalOverflow = HorizontalWrapMode.Wrap;
            descText.verticalOverflow = VerticalWrapMode.Truncate;
            descText.lineSpacing = 1.12f;
            SetAnchors(descText.rectTransform, new Vector2(0.065f, 0.265f), new Vector2(0.935f, 0.420f));

            int capturedId = weaponId;
            Button primaryBtn = CreateButton("PrimaryActionBtn", card, "装备", AccentCyan, DarkInk, 22, () =>
            {
                if (_gm == null || _gm.Save == null) return;
                if (_gm.Save.OwnsWeapon(capturedId))
                {
                    _gm.TryEquipPrimaryWeapon(capturedId);
                }
                else
                {
                    _gm.TryBuyPrimaryWeapon(capturedId);
                }
                RefreshMainMenu();
            });
            SetAnchors(primaryBtn.GetComponent<RectTransform>(), new Vector2(0.07f, 0.145f), new Vector2(0.93f, 0.255f));

            Button trialBtn = CreateButton("AdTrialBtn", card, "看广告试用一局", AccentMagenta, Color.white, 19, () =>
            {
                if (_gm != null)
                {
                    _gm.TryAdWeaponTrial(capturedId, () =>
                    {
                        if (_armoryModal != null) _armoryModal.SetActive(false);
                        RefreshMainMenu();
                    });
                }
            });
            SetAnchors(trialBtn.GetComponent<RectTransform>(), new Vector2(0.07f, 0.03f), new Vector2(0.93f, 0.13f));

            return new ArmoryCardWidgets
            {
                WeaponId = weaponId,
                PromoBadgeRoot = promoRt.gameObject,
                StatusTagText = statusTagText,
                NameText = nameText,
                DescText = descText,
                PrimaryButton = primaryBtn,
                PrimaryButtonImage = primaryBtn.GetComponent<Image>(),
                PrimaryButtonText = primaryBtn.GetComponentInChildren<Text>(),
                TrialButton = trialBtn,
                TrialButtonImage = trialBtn.GetComponent<Image>(),
                TrialButtonText = trialBtn.GetComponentInChildren<Text>()
            };
        }

        private SkillCardWidgets BuildSkillCard(Transform parent, int skillId)
        {
            Color accent = GetTacticalSkillAccentColor(skillId);
            RectTransform card = CreatePanel($"SkillCard_{skillId}", parent, CardBg, DarkInk, 4f);

            Image topBar = CreateImage("TopBar", card, accent);
            SetAnchors(topBar.rectTransform, new Vector2(0.03f, 0.945f), new Vector2(0.97f, 0.980f));
            topBar.raycastTarget = false;

            RectTransform tagPill = CreatePanel("StatusPill", card, new Color(0.09f, 0.11f, 0.19f, 0.95f), DarkInk, 2f);
            SetAnchors(tagPill, new Vector2(0.07f, 0.855f), new Vector2(0.93f, 0.935f));
            Text statusTagText = CreateText("StatusTag", tagPill, "未解锁", 18, AccentYellow, TextAnchor.MiddleCenter, true, false);
            StretchFill(statusTagText.rectTransform, 4f);

            RectTransform cdPill = CreatePanel("CooldownPill", card, new Color(0.10f, 0.16f, 0.26f, 0.95f), accent, 2f);
            SetAnchors(cdPill, new Vector2(0.22f, 0.785f), new Vector2(0.78f, 0.848f));
            Text cdTagText = CreateText("CooldownTag", cdPill, $"CD {Mathf.RoundToInt(SaveData.GetTacticalSkillCooldownAtLevel(skillId, 1))}秒", 16, accent, TextAnchor.MiddleCenter, true, false);
            StretchFill(cdTagText.rectTransform, 2f);

            Image iconMedallion = CreateImage("SkillIconBg", card,
                new Color(accent.r * 0.28f + 0.08f, accent.g * 0.28f + 0.08f, accent.b * 0.28f + 0.14f, 1f),
                ProceduralArt.GetCircleSprite());
            SetAnchors(iconMedallion.rectTransform, new Vector2(0.28f, 0.575f), new Vector2(0.72f, 0.775f));
            iconMedallion.preserveAspect = true;
            iconMedallion.raycastTarget = false;
            Outline iconOl = iconMedallion.gameObject.AddComponent<Outline>();
            iconOl.effectColor = DarkInk;
            iconOl.effectDistance = new Vector2(3f, -3f);

            Sprite skillSprite = Resources.Load<Sprite>(SaveData.GetTacticalSkillArtPath(skillId));
            Image iconArt = CreateImage("SkillIconArt", iconMedallion.rectTransform,
                skillSprite != null ? Color.white : accent,
                skillSprite != null ? skillSprite : ProceduralArt.GetStarSprite());
            StretchFill(iconArt.rectTransform, 10f);
            iconArt.preserveAspect = true;
            iconArt.raycastTarget = false;

            Text nameText = CreateText("SkillName", card, SaveData.GetTacticalSkillName(skillId), 24, AccentYellow, TextAnchor.MiddleCenter, true, true);
            SetAnchors(nameText.rectTransform, new Vector2(0.05f, 0.495f), new Vector2(0.95f, 0.570f));

            RectTransform synPill = CreatePanel("SynergyTagPill", card, new Color(0.09f, 0.15f, 0.24f, 0.92f), DarkInk, 1f);
            SetAnchors(synPill, new Vector2(0.055f, 0.433f), new Vector2(0.945f, 0.493f));
            synPill.GetComponent<Image>().raycastTarget = false;
            Text synergyTagText = CreateText("SkillSynergyTag", synPill, SaveData.GetTacticalSkillSynergyTag(skillId), 15, AccentCyan, TextAnchor.MiddleCenter, true, false);
            synergyTagText.resizeTextForBestFit = true;
            synergyTagText.resizeTextMinSize = 12;
            synergyTagText.resizeTextMaxSize = 15;
            StretchFill(synergyTagText.rectTransform, 4f);

            Text descText = CreateText("SkillDesc", card, SaveData.GetTacticalSkillDescAtLevel(skillId, 1), 16, new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleCenter, false, false);
            descText.horizontalOverflow = HorizontalWrapMode.Wrap;
            descText.verticalOverflow = VerticalWrapMode.Truncate;
            descText.lineSpacing = 1.12f;
            SetAnchors(descText.rectTransform, new Vector2(0.055f, 0.248f), new Vector2(0.945f, 0.428f));

            int capturedId = skillId;
            Button actionBtn = CreateButton("SkillActionBtn", card, "装备", AccentCyan, DarkInk, 20, () =>
            {
                if (_gm == null || _gm.Save == null) return;
                if (_gm.Save.OwnsSkill(capturedId))
                {
                    _gm.SelectTacticalSkill(capturedId);
                }
                else
                {
                    _gm.TryBuyTacticalSkill(capturedId);
                }
                RefreshMainMenu();
            });
            SetAnchors(actionBtn.GetComponent<RectTransform>(), new Vector2(0.07f, 0.138f), new Vector2(0.93f, 0.236f));

            Button upgradeBtn = CreateButton("SkillUpgradeBtn", card, "升级", AccentYellow, DarkInk, 20, () =>
            {
                if (_gm != null && _gm.TryUpgradeTacticalSkill(capturedId))
                {
                    RefreshMainMenu();
                }
            });
            SetAnchors(upgradeBtn.GetComponent<RectTransform>(), new Vector2(0.07f, 0.030f), new Vector2(0.93f, 0.126f));

            return new SkillCardWidgets
            {
                SkillId = skillId,
                StatusTagText = statusTagText,
                CooldownTagText = cdTagText,
                NameText = nameText,
                SynergyTagText = synergyTagText,
                DescText = descText,
                ActionButton = actionBtn,
                ActionButtonImage = actionBtn.GetComponent<Image>(),
                ActionButtonText = actionBtn.GetComponentInChildren<Text>(),
                UpgradeButton = upgradeBtn,
                UpgradeButtonImage = upgradeBtn.GetComponent<Image>(),
                UpgradeButtonText = upgradeBtn.GetComponentInChildren<Text>()
            };
        }

        private void OpenArmoryModal(int tabIndex = 0)
        {
            if (_armoryModal == null) return;
            _armoryModal.SetActive(true);
            SetArmoryTab(tabIndex);
            RefreshMainMenu();
        }

        private void SetArmoryTab(int tabIndex)
        {
            _armoryTabIndex = tabIndex == 1 ? 1 : 0;
            bool isSkills = _armoryTabIndex == 1;
            if (_armoryWeaponsRowObj != null) _armoryWeaponsRowObj.SetActive(!isSkills);
            if (_armorySkillsRowObj != null) _armorySkillsRowObj.SetActive(isSkills);
            if (_armoryModalTitleText != null)
            {
                _armoryModalTitleText.text = isSkills ? "街头军械库 · 局外技能" : "街头军械库 · 主武器";
            }
            if (_armoryWeaponsTabBg != null) _armoryWeaponsTabBg.color = !isSkills ? AccentYellow : DisabledGray;
            if (_armoryWeaponsTabText != null) _armoryWeaponsTabText.color = !isSkills ? DarkInk : Color.white;
            if (_armorySkillsTabBg != null) _armorySkillsTabBg.color = isSkills ? AccentMagenta : DisabledGray;
            if (_armorySkillsTabText != null) _armorySkillsTabText.color = Color.white;
        }

        private static Color GetPrimaryWeaponAccentColor(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return AccentCyan;
                case 1: return AccentGreen;
                case 2: return AccentOrange;
                case 3: return AccentMagenta;
                default: return AccentYellow;
            }
        }

        private static void GetPrimaryWeaponUltimateColors(int weaponId, out Color primary, out Color secondary)
        {
            switch (weaponId)
            {
                case 0: // Pistol: cyan-gold
                    primary = AccentCyan;
                    secondary = AccentYellow;
                    break;
                case 1: // Rifle: fiery orange-red
                    primary = AccentOrange;
                    secondary = AccentRed;
                    break;
                case 2: // Minigun: neon-magenta
                    primary = AccentMagenta;
                    secondary = AccentYellow;
                    break;
                case 3: // Barrett: crimson-gold
                    primary = AccentRed;
                    secondary = AccentYellow;
                    break;
                default:
                    primary = AccentYellow;
                    secondary = AccentMagenta;
                    break;
            }
        }

        private static Color GetTacticalSkillAccentColor(int skillId)
        {
            switch (skillId)
            {
                case 0: return AccentGreen;
                case 1: return AccentCyan;
                case 2: return AccentOrange;
                case 3: return new Color(0.42f, 0.74f, 1.00f, 1f);
                default: return AccentYellow;
            }
        }

        private static string GetTacticalSkillShortName(int skillId)
        {
            switch (skillId)
            {
                case 0: return "急救包";
                case 1: return "震撼弹";
                case 2: return "肾上腺";
                case 3: return "力场盾";
                default: return "技能";
            }
        }

        private void SelectDefaultUnlockedStage()
        {
            if (_gm == null || _gm.Catalog == null || _gm.Catalog.stages == null || _gm.Catalog.stages.Count == 0)
            {
                _selectedStageIdx = 0;
                return;
            }

            int unlocked = _gm.Save != null ? _gm.Save.unlockedStage : 1;
            int bestIdx = 0;
            for (int i = 0; i < _gm.Catalog.stages.Count; i++)
            {
                StageConfig s = _gm.Catalog.stages[i];
                if (s == null) continue;
                int num = s.stageIndex > 0 ? s.stageIndex : i + 1;
                if (num <= unlocked)
                {
                    bestIdx = i;
                }
            }
            _selectedStageIdx = bestIdx;
            _stageSelectionInitialized = true;
        }

        private void StepSelectedStage(int delta)
        {
            if (_gm == null || _gm.Catalog == null || _gm.Catalog.stages == null || _gm.Catalog.stages.Count == 0)
            {
                return;
            }

            int count = _gm.Catalog.stages.Count;
            _selectedStageIdx = (_selectedStageIdx + delta % count + count) % count;
            RefreshStageShowcase();
        }

        private void OnClickLobbyPlay()
        {
            if (_gm == null || !_lobbyPlayUnlocked)
            {
                return;
            }

            StageConfig stage = GetSelectedStage();
            int stageNum = stage != null && stage.stageIndex > 0 ? stage.stageIndex : (_selectedStageIdx + 1);
            _gm.StartStage(stageNum);
        }

        private StageConfig GetSelectedStage()
        {
            if (_gm == null || _gm.Catalog == null || _gm.Catalog.stages == null || _gm.Catalog.stages.Count == 0)
            {
                return null;
            }

            _selectedStageIdx = Mathf.Clamp(_selectedStageIdx, 0, _gm.Catalog.stages.Count - 1);
            return _gm.Catalog.stages[_selectedStageIdx];
        }

        private void UpdateLobbyAnimations()
        {
            float t = Time.unscaledTime;

            if (_lobbyHeroRect != null)
            {
                float pop = 0f;
                if (_lobbyHeroPopTimer > 0f)
                {
                    _lobbyHeroPopTimer = Mathf.Max(0f, _lobbyHeroPopTimer - Time.unscaledDeltaTime);
                    float norm = _lobbyHeroPopTimer / 0.28f;
                    pop = Mathf.Sin(norm * Mathf.PI) * 0.18f;
                }
                float breathe = 1f + 0.025f * Mathf.Sin(t * 2.6f) + pop;
                _lobbyHeroRect.localScale = new Vector3(breathe, breathe, 1f);
                _lobbyHeroRect.anchoredPosition = _lobbyHeroBaseAnchoredPos + new Vector2(0f, 7f * Mathf.Sin(t * 2.2f) + pop * 36f);
            }

            if (_lobbySpotRingRect != null)
            {
                _lobbySpotRingRect.localEulerAngles = new Vector3(0f, 0f, t * 18f);
            }

            if (_lobbyPlayBtn != null)
            {
                bool modalOpen = (_talentModal != null && _talentModal.activeSelf) ||
                                 (_armoryModal != null && _armoryModal.activeSelf) ||
                                 (_leaderboardModal != null && _leaderboardModal.activeSelf);
                float playScale = (_lobbyPlayUnlocked && !modalOpen)
                    ? (1f + 0.024f * Mathf.Sin(t * 4.5f))
                    : 1f;
                _lobbyPlayBtn.transform.localScale = new Vector3(playScale, playScale, 1f);
            }
        }

        private TalentCardWidgets BuildTalentCard(Transform parent, TalentType type)
        {
            Color accent = GetTalentAccentColor(type);
            RectTransform card = CreatePanel($"Talent_{type}", parent, CardBg, DarkInk, 4f);

            // Colored top street accent bar
            Image topBar = CreateImage("TopBar", card, accent);
            SetAnchors(topBar.rectTransform, new Vector2(0.03f, 0.93f), new Vector2(0.97f, 0.975f));
            topBar.raycastTarget = false;

            // Circular street-comic talent icon medallion on left of header row
            Image iconMedallion = CreateImage("TalentIconBg", card,
                new Color(accent.r * 0.30f + 0.08f, accent.g * 0.30f + 0.08f, accent.b * 0.30f + 0.14f, 1f),
                ProceduralArt.GetCircleSprite());
            SetAnchors(iconMedallion.rectTransform, new Vector2(0.04f, 0.705f), new Vector2(0.22f, 0.915f));
            iconMedallion.preserveAspect = true;
            iconMedallion.raycastTarget = false;
            Outline iconOl = iconMedallion.gameObject.AddComponent<Outline>();
            iconOl.effectColor = DarkInk;
            iconOl.effectDistance = new Vector2(2f, -2f);

            Sprite talentSprite = LoadTalentIconSprite(type);
            Image iconArt = CreateImage("TalentIconArt", iconMedallion.rectTransform,
                talentSprite != null ? Color.white : accent,
                talentSprite != null ? talentSprite : ProceduralArt.GetStarSprite());
            StretchFill(iconArt.rectTransform, 4f);
            iconArt.preserveAspect = true;
            iconArt.raycastTarget = false;

            Text nameText = CreateText("Name", card, type.ToString(), 22, AccentYellow, TextAnchor.MiddleLeft, true, true);
            SetAnchors(nameText.rectTransform, new Vector2(0.23f, 0.705f), new Vector2(0.67f, 0.915f));

            Text lvText = CreateText("Level", card, "Lv.0", 20, accent, TextAnchor.MiddleRight, true, true);
            SetAnchors(lvText.rectTransform, new Vector2(0.67f, 0.705f), new Vector2(0.95f, 0.915f));

            // Mini level progress bar
            RectTransform lvTrack = CreatePanel("LevelTrack", card, new Color(0.08f, 0.10f, 0.16f, 1f), DarkInk, 2f);
            SetAnchors(lvTrack, new Vector2(0.06f, 0.605f), new Vector2(0.94f, 0.685f));
            Image lvFill = CreateImage("LevelFill", lvTrack, accent, ProceduralArt.GetComicBarFillSprite());
            StretchFill(lvFill.rectTransform, 3f);
            lvFill.type = Image.Type.Filled;
            lvFill.fillMethod = Image.FillMethod.Horizontal;
            lvFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            lvFill.fillAmount = 0f;
            lvFill.raycastTarget = false;

            Text descText = CreateText("Desc", card, "", 16, new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleLeft, true, false);
            descText.horizontalOverflow = HorizontalWrapMode.Wrap;
            descText.verticalOverflow = VerticalWrapMode.Truncate;
            descText.lineSpacing = 1.12f;
            SetAnchors(descText.rectTransform, new Vector2(0.055f, 0.285f), new Vector2(0.945f, 0.595f));

            TalentType captured = type;
            Button btn = CreateButton("UpgradeBtn", card, "升级", AccentYellow, DarkInk, 20, () =>
            {
                if (_gm != null && _gm.TryUpgradeTalent(captured))
                {
                    RefreshMainMenu();
                }
            });
            SetAnchors(btn.GetComponent<RectTransform>(), new Vector2(0.06f, 0.045f), new Vector2(0.94f, 0.265f));

            return new TalentCardWidgets
            {
                Type = type,
                NameText = nameText,
                LevelText = lvText,
                LevelFill = lvFill,
                DescText = descText,
                UpgradeButton = btn,
                UpgradeButtonImage = btn.GetComponent<Image>(),
                UpgradeButtonText = btn.GetComponentInChildren<Text>()
            };
        }

        private static Color GetTalentAccentColor(TalentType type)
        {
            switch (type)
            {
                case TalentType.Attack: return AccentOrange;
                case TalentType.MaxHp: return AccentGreen;
                case TalentType.MoveSpeed: return AccentCyan;
                case TalentType.GoldGain: return AccentYellow;
                case TalentType.Magnet: return new Color(0.62f, 0.44f, 1.00f, 1f);
                case TalentType.Radar: return AccentCyan;
                case TalentType.DashMine: return AccentMagenta;
                case TalentType.Airdrop: return AccentRed;
                default: return AccentYellow;
            }
        }

        private static Sprite LoadTalentIconSprite(TalentType type)
        {
            switch (type)
            {
                case TalentType.Attack: return Resources.Load<Sprite>("Art/icon_talent_wrench");
                case TalentType.MaxHp: return Resources.Load<Sprite>("Art/icon_talent_hoodie");
                case TalentType.MoveSpeed: return Resources.Load<Sprite>("Art/icon_talent_sneaker");
                case TalentType.GoldGain: return Resources.Load<Sprite>("Art/icon_talent_overtime");
                case TalentType.Magnet: return Resources.Load<Sprite>("Art/icon_talent_magnet");
                case TalentType.Radar: return Resources.Load<Sprite>("Art/icon_talent_radar");
                case TalentType.DashMine: return Resources.Load<Sprite>("Art/icon_talent_dashmine");
                case TalentType.Airdrop: return Resources.Load<Sprite>("Art/icon_talent_airdrop");
                default: return null;
            }
        }

        private void BuildHudPanel()
        {
            _hudPanel = CreateStretchObject("HudPanel", transform);

            GameObject safeRoot = CreateStretchObject("HudSafeArea", _hudPanel.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            // Top-Left: Hero Portrait Medallion + HP + EXP + Weapon Loadout
            RectTransform topLeft = CreatePanel("TopLeftBox", safeRoot.transform, new Color(0.09f, 0.11f, 0.19f, 0.88f), DarkInk, 3f);
            SetAnchors(topLeft, new Vector2(0.015f, 0.77f), new Vector2(0.325f, 0.985f));

            Image hudHeroBg = CreateImage("HudHeroAvatarBg", topLeft, AccentYellow, ProceduralArt.GetCircleSprite());
            SetAnchors(hudHeroBg.rectTransform, new Vector2(0.025f, 0.14f), new Vector2(0.225f, 0.88f));
            hudHeroBg.preserveAspect = true;
            hudHeroBg.raycastTarget = false;
            Outline hudHeroOl = hudHeroBg.gameObject.AddComponent<Outline>();
            hudHeroOl.effectColor = DarkInk;
            hudHeroOl.effectDistance = new Vector2(2.5f, -2.5f);

            Sprite hudHeroSpr = Resources.Load<Sprite>("Art/hero_player");
            if (hudHeroSpr != null)
            {
                Image hudHeroImg = CreateImage("HudHeroAvatar", hudHeroBg.rectTransform, Color.white, hudHeroSpr);
                StretchFill(hudHeroImg.rectTransform, 4f);
                hudHeroImg.preserveAspect = true;
                hudHeroImg.raycastTarget = false;
            }

            RectTransform hpBar = CreateBar("HpBar", topLeft, new Color(0.22f, 0.08f, 0.12f, 1f), AccentRed, out _hpFill, out _hpText);
            SetAnchors(hpBar, new Vector2(0.245f, 0.66f), new Vector2(0.965f, 0.92f));

            RectTransform expBar = CreateBar("ExpBar", topLeft, new Color(0.08f, 0.16f, 0.26f, 1f), AccentCyan, out _expFill, out _expText);
            SetAnchors(expBar, new Vector2(0.245f, 0.39f), new Vector2(0.965f, 0.61f));

            _loadoutText = CreateText("LoadoutText", topLeft, "装备: 战术手枪", 19, new Color(0.96f, 0.96f, 0.90f), TextAnchor.MiddleLeft, true, false);
            _loadoutText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _loadoutText.verticalOverflow = VerticalWrapMode.Truncate;
            SetAnchors(_loadoutText.rectTransform, new Vector2(0.245f, 0.05f), new Vector2(0.965f, 0.35f));

            // Compact Street Combo Badge below TopLeftBox (zero overlap with HP/Boss/RapidFire/Joystick)
            RectTransform comboPanel = CreatePanel("StreetComboBadge", safeRoot.transform, new Color(0.14f, 0.24f, 0.38f, 0.94f), AccentCyan, 2f);
            SetAnchors(comboPanel, new Vector2(0.015f, 0.705f), new Vector2(0.325f, 0.760f));
            _comboBadgeBg = comboPanel.GetComponent<Image>();
            _comboBadgeBg.raycastTarget = false;
            _comboBadgeText = CreateText("StreetComboBadgeText", comboPanel, "", 19, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_comboBadgeText.rectTransform, 6f);
            _comboBadgeRoot = comboPanel.gameObject;
            _comboBadgeRoot.SetActive(false);

            // Compact First-Run Minigun Trial pill below Street Combo Badge
            RectTransform trialPill = CreatePanel("FirstRunTrialBanner", safeRoot.transform, new Color(0.86f, 0.34f, 0.08f, 0.94f), AccentYellow, 2f);
            SetAnchors(trialPill, new Vector2(0.015f, 0.648f), new Vector2(0.325f, 0.698f));
            trialPill.GetComponent<Image>().raycastTarget = false;
            Text trialPillText = CreateText("TrialBannerText", trialPill, "首局福利: 暴走机枪免费体验中", 18, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(trialPillText.rectTransform, 6f);
            _firstRunTrialBanner = trialPill.gameObject;
            _firstRunTrialBanner.SetActive(false);

            // Top-Center: Wave Counter + Wave Progress Bar + Boss HP + RapidFire (replaces countdown timer)
            RectTransform waveBox = CreatePanel("WaveCounterBox", safeRoot.transform, new Color(0.09f, 0.11f, 0.19f, 0.92f), AccentYellow, 3f);
            SetAnchors(waveBox, new Vector2(0.335f, 0.885f), new Vector2(0.630f, 0.985f));
            _stageWaveText = CreateText("StageWaveText", waveBox, "第 1/15 波 · 剩余 8 敌", 25, Color.white, TextAnchor.MiddleCenter, true, true);
            _stageWaveText.resizeTextForBestFit = true;
            _stageWaveText.resizeTextMinSize = 18;
            _stageWaveText.resizeTextMaxSize = 25;
            SetAnchors(_stageWaveText.rectTransform, new Vector2(0.03f, 0.28f), new Vector2(0.97f, 0.94f));

            RectTransform waveTrack = CreatePanel("WaveProgressTrack", waveBox, new Color(0.05f, 0.07f, 0.13f, 1f), DarkInk, 1f);
            SetAnchors(waveTrack, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.25f));
            _waveProgressFill = CreateImage("WaveProgressFill", waveTrack, AccentCyan, ProceduralArt.GetComicBarFillSprite());
            StretchFill(_waveProgressFill.rectTransform, 2f);
            _waveProgressFill.type = Image.Type.Filled;
            _waveProgressFill.fillMethod = Image.FillMethod.Horizontal;
            _waveProgressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _waveProgressFill.fillAmount = 0.2f;
            _waveProgressFill.raycastTarget = false;

            // Boss HP bar
            RectTransform bossPanel = CreatePanel("BossHpPanel", safeRoot.transform, new Color(0.18f, 0.05f, 0.09f, 0.94f), AccentRed, 4f);
            SetAnchors(bossPanel, new Vector2(0.33f, 0.80f), new Vector2(0.67f, 0.878f));
            RectTransform bossBar = CreateBar("BossBar", bossPanel, new Color(0.24f, 0.06f, 0.08f, 1f), new Color(1f, 0.34f, 0.16f, 1f), out _bossHpFill, out _bossHpText);
            SetAnchors(bossBar, new Vector2(0.02f, 0.12f), new Vector2(0.98f, 0.88f));
            _bossBarRoot = bossPanel.gameObject;
            _bossBarRoot.SetActive(false);

            // RapidFire indicator
            RectTransform rfPanel = CreatePanel("RapidFireBadge", safeRoot.transform, new Color(0.98f, 0.45f, 0.12f, 0.96f), AccentYellow, 2f);
            SetAnchors(rfPanel, new Vector2(0.40f, 0.73f), new Vector2(0.60f, 0.79f));
            _rapidFireText = CreateText("RapidFireText", rfPanel, "双倍火力 10.0s", 23, Color.white, TextAnchor.MiddleCenter, true, true);
            StretchFill(_rapidFireText.rectTransform);
            _rapidFireBadge = rfPanel.gameObject;
            _rapidFireBadge.SetActive(false);

            // Top-Right: Kills + Gold + Audio Toggle + Pause button
            RectTransform topRight = CreatePanel("TopRightBox", safeRoot.transform, new Color(0.09f, 0.11f, 0.19f, 0.88f), DarkInk, 3f);
            SetAnchors(topRight, new Vector2(0.64f, 0.885f), new Vector2(0.985f, 0.985f));

            _killsGoldText = CreateText("KillsGoldText", topRight, "击杀 0  |  金币 0", 25, AccentYellow, TextAnchor.MiddleLeft, true, true);
            SetAnchors(_killsGoldText.rectTransform, new Vector2(0.04f, 0.08f), new Vector2(0.55f, 0.92f));

            Button muteBtn = CreateButton("MuteBtn", topRight, "音效: 开", AccentGreen, DarkInk, 21, OnClickToggleMute, false);
            SetAnchors(muteBtn.GetComponent<RectTransform>(), new Vector2(0.56f, 0.14f), new Vector2(0.77f, 0.86f));
            _muteBtnImage = muteBtn.GetComponent<Image>();
            _muteBtnText = muteBtn.GetComponentInChildren<Text>();

            Button pauseBtn = CreateButton("PauseBtn", topRight, "暂停", new Color(0.28f, 0.34f, 0.48f, 1f), Color.white, 22, () =>
            {
                if (_gm != null && _gm.State == GameState.Playing)
                {
                    SetPaused(!_isPaused);
                }
            });
            SetAnchors(pauseBtn.GetComponent<RectTransform>(), new Vector2(0.79f, 0.14f), new Vector2(0.97f, 0.86f));

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
            Button hudGmBtn = CreateButton("HudGmBtn", safeRoot.transform, "GM", new Color(0.32f, 0.16f, 0.42f, 0.88f), AccentYellow, 19, ToggleGmPanel);
            SetAnchors(hudGmBtn.GetComponent<RectTransform>(), new Vector2(0.928f, 0.814f), new Vector2(0.985f, 0.874f));
#endif

            // Bottom-Left: 360-degree Cartoon Virtual Joystick
            _joystick = CreateVirtualJoystick(safeRoot.transform, new Vector2(170f, 165f), 220f, 84f);
            _joystick.OnDirectionChanged += dir =>
            {
                _joystickDir = dir;
                PushTouchMoveInput();
            };

            // Bottom-Right: Large Cartoon Dash Button with Radial Cooldown Overlay
            _dashBtn = CreateTouchCircleButton("TouchDashBtn", safeRoot.transform, "闪避\nDASH",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-146f, 130f), new Vector2(196f, 196f),
                AccentCyan, DarkInk, 34);
            _dashLabel = _dashBtn.GetComponentInChildren<Text>();

            Image cdImg = CreateImage("CooldownOverlay", _dashBtn.transform, new Color(0.06f, 0.08f, 0.14f, 0.72f), ProceduralArt.GetCircleSprite());
            StretchFill(cdImg.rectTransform);
            cdImg.type = Image.Type.Filled;
            cdImg.fillMethod = Image.FillMethod.Radial360;
            cdImg.fillOrigin = (int)Image.Origin360.Top;
            cdImg.fillClockwise = false;
            cdImg.fillAmount = 0f;
            cdImg.raycastTarget = false;
            _dashCooldownOverlay = cdImg;

            _dashBtn.OnPressed += () =>
            {
                if (!_isPaused && _gm != null && _gm.Player != null &&
                    (_gm.State == GameState.Playing || _gm.State == GameState.BossWarning))
                {
                    _gm.Player.TriggerDash();
                }
            };

            // Bottom-Right (above Ult, left of Tactical Skill): Clickable Ammo / Reload Pill [R]
            BuildAmmoReloadPill(safeRoot.transform);

            // Bottom-Right (above Dash): Circular Active Tactical Skill Button [F]
            BuildTacticalSkillButton(safeRoot.transform);

            // Bottom-Right (left of Dash): Big Golden Active Ultimate / Combo Ultimate Button
            BuildUltimateButton(safeRoot.transform);

            BuildPauseOverlay(safeRoot.transform);
        }

        private void BuildAmmoReloadPill(Transform parent)
        {
            RectTransform pill = CreatePanel("HudAmmoReloadPill", parent, new Color(0.09f, 0.12f, 0.21f, 0.94f), AccentCyan, 2.5f);
            pill.anchorMin = new Vector2(1f, 0f);
            pill.anchorMax = new Vector2(1f, 0f);
            pill.pivot = new Vector2(0.5f, 0.5f);
            pill.anchoredPosition = new Vector2(-366f, 318f);
            pill.sizeDelta = new Vector2(196f, 64f);

            _ammoReloadBtn = pill.gameObject.AddComponent<Button>();
            _ammoReloadBtn.targetGraphic = pill.GetComponent<Image>();
            _ammoReloadBtn.onClick.AddListener(() =>
            {
                if (!_isPaused && _gm != null &&
                    (_gm.State == GameState.Playing || _gm.State == GameState.BossWarning))
                {
                    _gm.TryManualReload();
                }
            });

            _ammoText = CreateText("AmmoText", pill, "10/10  [R]", 22, Color.white, TextAnchor.MiddleCenter, true, true);
            SetAnchors(_ammoText.rectTransform, new Vector2(0.05f, 0.34f), new Vector2(0.95f, 0.94f));

            RectTransform barTrack = CreatePanel("AmmoBarTrack", pill, new Color(0.04f, 0.06f, 0.11f, 1f), DarkInk, 1f);
            barTrack.GetComponent<Image>().raycastTarget = false;
            SetAnchors(barTrack, new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.31f));

            _ammoFill = CreateImage("AmmoFill", barTrack, Color.white, ProceduralArt.GetComicBarFillSprite());
            StretchFill(_ammoFill.rectTransform, 2f);
            _ammoFill.type = Image.Type.Filled;
            _ammoFill.fillMethod = Image.FillMethod.Horizontal;
            _ammoFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _ammoFill.fillAmount = 1f;
            _ammoFill.raycastTarget = false;
        }

        private void BuildTacticalSkillButton(Transform parent)
        {
            _skillBtn = CreateTouchCircleButton("TouchTacticalSkillBtn", parent, "",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-146f, 360f), new Vector2(150f, 150f),
                new Color(0.11f, 0.22f, 0.28f, 0.94f), Color.white, 26);

            _skillIconImage = CreateImage("SkillIcon", _skillBtn.transform, Color.white, ProceduralArt.GetStarSprite());
            StretchFill(_skillIconImage.rectTransform, 22f);
            _skillIconImage.preserveAspect = true;
            _skillIconImage.raycastTarget = false;

            _skillOuterRing = CreateImage("SkillOuterRing", _skillBtn.transform, AccentGreen, ProceduralArt.GetRingSprite());
            StretchFill(_skillOuterRing.rectTransform, -4f);
            _skillOuterRing.raycastTarget = false;

            _skillCooldownOverlay = CreateImage("SkillCooldownOverlay", _skillBtn.transform, new Color(0.05f, 0.07f, 0.13f, 0.78f), ProceduralArt.GetCircleSprite());
            StretchFill(_skillCooldownOverlay.rectTransform);
            _skillCooldownOverlay.type = Image.Type.Filled;
            _skillCooldownOverlay.fillMethod = Image.FillMethod.Radial360;
            _skillCooldownOverlay.fillOrigin = (int)Image.Origin360.Top;
            _skillCooldownOverlay.fillClockwise = false;
            _skillCooldownOverlay.fillAmount = 0f;
            _skillCooldownOverlay.raycastTarget = false;

            _skillCooldownText = CreateText("SkillCooldownText", _skillBtn.transform, "", 32, Color.white, TextAnchor.MiddleCenter, true, true);
            StretchFill(_skillCooldownText.rectTransform, 8f);
            _skillCooldownText.gameObject.SetActive(false);

            RectTransform namePill = CreatePanel("SkillNamePill", _skillBtn.transform, new Color(0.09f, 0.12f, 0.20f, 0.94f), AccentCyan, 2f);
            namePill.anchorMin = new Vector2(0.5f, 0f);
            namePill.anchorMax = new Vector2(0.5f, 0f);
            namePill.pivot = new Vector2(0.5f, 1f);
            namePill.anchoredPosition = new Vector2(0f, -4f);
            namePill.sizeDelta = new Vector2(174f, 32f);
            namePill.GetComponent<Image>().raycastTarget = false;

            _skillNameText = CreateText("SkillNameText", namePill, "急救包 [F]", 17, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_skillNameText.rectTransform, 4f);

            _lastHudSkillId = -1;

            _skillBtn.OnPressed += () =>
            {
                if (!_isPaused && _gm != null &&
                    (_gm.State == GameState.Playing || _gm.State == GameState.BossWarning))
                {
                    _gm.TryUseTacticalSkill();
                }
            };
        }

        private void BuildUltimateButton(Transform parent)
        {
            _ultBtn = CreateTouchCircleButton("TouchUltimateBtn", parent, "大招\n0%",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-366f, 136f), new Vector2(180f, 180f),
                new Color(0.22f, 0.16f, 0.08f, 0.92f), Color.white, 30);
            _ultLabel = _ultBtn.GetComponentInChildren<Text>();
            if (_ultLabel != null)
            {
                _ultLabel.resizeTextForBestFit = true;
                _ultLabel.resizeTextMinSize = 18;
                _ultLabel.resizeTextMaxSize = 32;
            }

            Image fillImg = CreateImage("ChargeFill", _ultBtn.transform, new Color(1.0f, 0.72f, 0.14f, 0.92f), ProceduralArt.GetCircleSprite());
            StretchFill(fillImg.rectTransform, 6f);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Radial360;
            fillImg.fillOrigin = (int)Image.Origin360.Top;
            fillImg.fillClockwise = true;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;
            fillImg.transform.SetSiblingIndex(0);
            _ultChargeFill = fillImg;

            Image ringImg = CreateImage("UltOuterRing", _ultBtn.transform, AccentYellow, ProceduralArt.GetRingSprite());
            StretchFill(ringImg.rectTransform, -4f);
            ringImg.raycastTarget = false;
            _ultOuterRing = ringImg;

            RectTransform badge = CreatePanel("UltComboBadge", _ultBtn.transform, new Color(0.14f, 0.10f, 0.22f, 0.92f), AccentYellow, 2f);
            badge.anchorMin = new Vector2(0.5f, 0f);
            badge.anchorMax = new Vector2(0.5f, 0f);
            badge.pivot = new Vector2(0.5f, 1f);
            badge.anchoredPosition = new Vector2(0f, -8f);
            badge.sizeDelta = new Vector2(228f, 36f);
            _ultComboBg = badge.GetComponent<Image>();
            _ultComboBg.raycastTarget = false;

            _ultComboText = CreateText("UltComboText", badge, "基础: 霓虹冲击波", 19, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_ultComboText.rectTransform, 4f);

            _ultBtn.OnPressed += () =>
            {
                if (!_isPaused && _gm != null &&
                    (_gm.State == GameState.Playing || _gm.State == GameState.BossWarning))
                {
                    _gm.TryCastUltimate();
                }
            };
        }

        private void BuildPauseOverlay(Transform parent)
        {
            _pauseOverlay = CreateStretchObject("PauseOverlay", parent);
            Image dim = _pauseOverlay.AddComponent<Image>();
            dim.sprite = ProceduralArt.GetRectSprite();
            dim.color = new Color(0.04f, 0.05f, 0.10f, 0.72f);

            RectTransform box = CreatePanel("PauseBox", _pauseOverlay.transform, PanelBg, AccentYellow, 5f);
            SetAnchors(box, new Vector2(0.35f, 0.32f), new Vector2(0.65f, 0.68f));

            Text title = CreateText("PauseTitle", box, "战斗已暂停", 42, AccentYellow, TextAnchor.MiddleCenter, true, true);
            SetAnchors(title.rectTransform, new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.90f));

            Button resumeBtn = CreateButton("ResumeBtn", box, "继续战斗", AccentGreen, DarkInk, 30, () => SetPaused(false));
            SetAnchors(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.39f), new Vector2(0.86f, 0.60f));

            Button menuBtn = CreateButton("BackMenuBtn", box, "返回主界面", AccentRed, Color.white, 28, () =>
            {
                SetPaused(false);
                if (_gm != null)
                {
                    _gm.ReturnToMainMenu();
                }
            });
            SetAnchors(menuBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.12f), new Vector2(0.86f, 0.33f));

            _pauseOverlay.SetActive(false);
        }

        private void BuildBossWarningBanner()
        {
            _bossWarningBanner = CreateStretchObject("BossWarningBanner", transform);
            _bossWarningGroup = _bossWarningBanner.AddComponent<CanvasGroup>();
            _bossWarningGroup.blocksRaycasts = false;

            RectTransform strip = CreatePanel("WarningStrip", _bossWarningBanner.transform, new Color(0.78f, 0.08f, 0.14f, 0.92f), AccentYellow, 6f);
            SetAnchors(strip, new Vector2(0f, 0.40f), new Vector2(1f, 0.62f));

            Text mainWarn = CreateText("WarnTitle", strip, "【高能警报】街区霸主来袭!", 56, AccentYellow, TextAnchor.MiddleCenter, true, true);
            SetAnchors(mainWarn.rectTransform, new Vector2(0.05f, 0.45f), new Vector2(0.95f, 0.92f));

            _bossWarningSubText = CreateText("WarnSub", strip, "注意地面红框与冲锋路线!", 30, Color.white, TextAnchor.MiddleCenter, true, true);
            SetAnchors(_bossWarningSubText.rectTransform, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.44f));

            _bossWarningBanner.SetActive(false);
        }

        private void BuildLevelUpModal()
        {
            _levelUpModal = CreateStretchObject("LevelUpModal", transform);
            Image dim = _levelUpModal.AddComponent<Image>();
            dim.sprite = ProceduralArt.GetRectSprite();
            dim.color = new Color(0.04f, 0.05f, 0.10f, 0.80f);

            GameObject safeRoot = CreateStretchObject("LevelUpSafe", _levelUpModal.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            RectTransform frame = CreatePanel("ModalFrame", safeRoot.transform, PanelBg, AccentYellow, 6f);
            SetAnchors(frame, new Vector2(0.08f, 0.09f), new Vector2(0.92f, 0.91f));

            _levelUpTitleText = CreateText("Title", frame, "升级强化 · 选择技能", 44, AccentYellow, TextAnchor.MiddleCenter, true, true);
            SetAnchors(_levelUpTitleText.rectTransform, new Vector2(0.04f, 0.85f), new Vector2(0.96f, 0.96f));

            GameObject cardsRowObj = CreateStretchObject("ChoicesRow", frame);
            RectTransform cardsRow = cardsRowObj.GetComponent<RectTransform>();
            SetAnchors(cardsRow, new Vector2(0.04f, 0.24f), new Vector2(0.96f, 0.82f));
            HorizontalLayoutGroup layout = cardsRowObj.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 26f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            _choiceCards.Clear();
            for (int i = 0; i < 3; i++)
            {
                _choiceCards.Add(BuildChoiceCard(cardsRow, i));
            }

            // IAA buttons row
            _refreshChoicesBtn = CreateButton("AdRefreshBtn", frame, "看广告刷新 (1/1)", AccentCyan, DarkInk, 28, OnClickAdRefresh);
            SetAnchors(_refreshChoicesBtn.GetComponent<RectTransform>(), new Vector2(0.10f, 0.06f), new Vector2(0.46f, 0.19f));
            _refreshChoicesText = _refreshChoicesBtn.GetComponentInChildren<Text>();

            _takeAllBtn = CreateButton("AdTakeAllBtn", frame, "看广告全都要 (剩余 2/2)", AccentMagenta, Color.white, 26, OnClickAdTakeAll);
            SetAnchors(_takeAllBtn.GetComponent<RectTransform>(), new Vector2(0.54f, 0.06f), new Vector2(0.90f, 0.19f));
            _takeAllBtnImage = _takeAllBtn.GetComponent<Image>();
            _takeAllBtnText = _takeAllBtn.GetComponentInChildren<Text>();

            _levelUpModal.SetActive(false);
        }

        private ChoiceCardWidgets BuildChoiceCard(Transform parent, int index)
        {
            RectTransform card = CreatePanel($"ChoiceCard_{index}", parent, CardBg, DarkInk, 4f);
            Button btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card.GetComponent<Image>();

            Image badge = CreateImage("TagBadge", card, AccentYellow, ProceduralArt.GetComicButtonSprite());
            badge.type = Image.Type.Sliced;
            SetAnchors(badge.rectTransform, new Vector2(0.14f, 0.84f), new Vector2(0.86f, 0.955f));
            Text badgeText = CreateText("TagText", badge.rectTransform, "技能", 23, DarkInk, TextAnchor.MiddleCenter, true, false);
            StretchFill(badgeText.rectTransform, 2f);

            // Comic circular icon medallion showing real weapon/prop art
            Image iconBg = CreateImage("IconMedallion", card, new Color(0.10f, 0.13f, 0.22f, 1f), ProceduralArt.GetCircleSprite());
            SetAnchors(iconBg.rectTransform, new Vector2(0.28f, 0.56f), new Vector2(0.72f, 0.81f));
            iconBg.preserveAspect = true;
            iconBg.raycastTarget = false;
            Outline iconOl = iconBg.gameObject.AddComponent<Outline>();
            iconOl.effectColor = DarkInk;
            iconOl.effectDistance = new Vector2(3f, -3f);

            Image iconImg = CreateImage("IconArt", iconBg.rectTransform, Color.white, ProceduralArt.GetStarSprite());
            StretchFill(iconImg.rectTransform, 12f);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            Text title = CreateText("ChoiceTitle", card, "强化名称", 32, Color.white, TextAnchor.MiddleCenter, true, true);
            SetAnchors(title.rectTransform, new Vector2(0.05f, 0.425f), new Vector2(0.95f, 0.55f));

            Text desc = CreateText("ChoiceDesc", card, "技能效果说明", 22, new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleCenter, false, false);
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            desc.verticalOverflow = VerticalWrapMode.Overflow;
            SetAnchors(desc.rectTransform, new Vector2(0.08f, 0.20f), new Vector2(0.92f, 0.42f));

            Image pickBar = CreateImage("PickBar", card, AccentGreen, ProceduralArt.GetComicButtonSprite());
            pickBar.type = Image.Type.Sliced;
            SetAnchors(pickBar.rectTransform, new Vector2(0.10f, 0.045f), new Vector2(0.90f, 0.18f));
            Text pickText = CreateText("PickText", pickBar.rectTransform, "点击选择", 25, DarkInk, TextAnchor.MiddleCenter, true, false);
            StretchFill(pickText.rectTransform, 4f);

            ChoiceCardWidgets widgets = new ChoiceCardWidgets
            {
                Root = card.gameObject,
                Button = btn,
                BadgeImage = badge,
                BadgeText = badgeText,
                IconBg = iconBg,
                IconImage = iconImg,
                TitleText = title,
                DescText = desc
            };

            btn.onClick.AddListener(() =>
            {
                SoundManager.Instance?.PlayButtonClick();
                if (_gm != null && widgets.BoundChoice != null)
                {
                    _gm.ApplyUpgradeChoice(widgets.BoundChoice, true);
                }
            });

            return widgets;
        }

        private void BuildResultPanel()
        {
            _resultPanel = CreateStretchObject("ResultPanel", transform);
            Image dim = _resultPanel.AddComponent<Image>();
            dim.sprite = ProceduralArt.GetRectSprite();
            dim.color = new Color(0.04f, 0.05f, 0.10f, 0.86f);
            AddHalftoneOverlay(_resultPanel.transform, new Color(1f, 0.84f, 0.2f, 0.30f));

            GameObject safeRoot = CreateStretchObject("ResultSafe", _resultPanel.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            RectTransform box = CreatePanel("ResultBox", safeRoot.transform, PanelBg, AccentYellow, 5f);
            SetAnchors(box, new Vector2(0.19f, 0.10f), new Vector2(0.81f, 0.90f));

            // Hero portrait badge in result header
            Image resHeroBg = CreateImage("ResultHeroBg", box, AccentYellow, ProceduralArt.GetCircleSprite());
            SetAnchors(resHeroBg.rectTransform, new Vector2(0.05f, 0.77f), new Vector2(0.20f, 0.95f));
            resHeroBg.preserveAspect = true;
            resHeroBg.raycastTarget = false;
            Sprite resHeroArt = Resources.Load<Sprite>("Art/hero_player");
            if (resHeroArt != null)
            {
                Image resHeroImg = CreateImage("ResultHeroArt", resHeroBg.rectTransform, Color.white, resHeroArt);
                StretchFill(resHeroImg.rectTransform, 6f);
                resHeroImg.preserveAspect = true;
                resHeroImg.raycastTarget = false;
            }

            _resultHeaderText = CreateText("Header", box, "街区清空 · 胜利!", 48, AccentYellow, TextAnchor.MiddleLeft, true, true);
            SetAnchors(_resultHeaderText.rectTransform, new Vector2(0.22f, 0.78f), new Vector2(0.95f, 0.94f));

            RectTransform statsBox = CreatePanel("StatsBox", box, CardBg, DarkInk, 4f);
            SetAnchors(statsBox, new Vector2(0.06f, 0.43f), new Vector2(0.94f, 0.74f));
            _resultStatsText = CreateText("StatsText", statsBox, "", 29, Color.white, TextAnchor.MiddleCenter, true, true);
            _resultStatsText.lineSpacing = 1.25f;
            StretchFill(_resultStatsText.rectTransform, 22f);

            // IAA buttons row
            _reviveBtn = CreateButton("AdReviveBtn", box, "看广告复活 (满血+清屏)", AccentGreen, DarkInk, 26, () =>
            {
                if (_gm != null)
                {
                    _gm.TryAdRevive();
                }
            });
            SetAnchors(_reviveBtn.GetComponent<RectTransform>(), new Vector2(0.08f, 0.26f), new Vector2(0.48f, 0.39f));

            _doubleGoldBtn = CreateButton("AdDoubleGoldBtn", box, "看广告双倍金币", AccentYellow, DarkInk, 26, () =>
            {
                if (_gm != null)
                {
                    _gm.TryAdDoubleGold(RefreshResultPanel);
                }
            });
            SetAnchors(_doubleGoldBtn.GetComponent<RectTransform>(), new Vector2(0.52f, 0.26f), new Vector2(0.92f, 0.39f));
            _doubleGoldBtnText = _doubleGoldBtn.GetComponentInChildren<Text>();

            // Replay / Menu buttons
            Button retryBtn = CreateButton("RetryBtn", box, "重新挑战", AccentCyan, DarkInk, 28, () =>
            {
                if (_gm != null)
                {
                    int idx = _gm.CurrentStage != null ? _gm.CurrentStage.stageIndex : 1;
                    _gm.StartStage(idx);
                }
            });
            SetAnchors(retryBtn.GetComponent<RectTransform>(), new Vector2(0.08f, 0.08f), new Vector2(0.48f, 0.21f));

            Button menuBtn = CreateButton("MenuBtn", box, "返回主界面", new Color(0.32f, 0.38f, 0.52f, 1f), Color.white, 28, () =>
            {
                if (_gm != null)
                {
                    _gm.ReturnToMainMenu();
                }
            });
            SetAnchors(menuBtn.GetComponent<RectTransform>(), new Vector2(0.52f, 0.08f), new Vector2(0.92f, 0.21f));

            _resultPanel.SetActive(false);
        }

        private void BuildLeaderboardModal()
        {
            _leaderboardModal = CreateStretchObject("LeaderboardModal", transform);
            Image dim = _leaderboardModal.AddComponent<Image>();
            dim.sprite = ProceduralArt.GetRectSprite();
            dim.color = new Color(0.04f, 0.05f, 0.10f, 0.86f);
            AddHalftoneOverlay(_leaderboardModal.transform, new Color(0.14f, 0.90f, 1f, 0.30f));

            GameObject safeRoot = CreateStretchObject("LeaderboardSafe", _leaderboardModal.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            RectTransform frame = CreatePanel("LeaderboardFrame", safeRoot.transform, PanelBg, AccentCyan, 5f);
            SetAnchors(frame, new Vector2(0.13f, 0.08f), new Vector2(0.87f, 0.92f));

            Text title = CreateText("LeaderboardTitle", frame, "都市割草 · 街头排行榜", 42, AccentYellow, TextAnchor.MiddleCenter, true, true);
            SetAnchors(title.rectTransform, new Vector2(0.05f, 0.865f), new Vector2(0.95f, 0.965f));

            // Column header strip
            RectTransform colBar = CreatePanel("ColHeader", frame, new Color(0.08f, 0.10f, 0.17f, 1f), DarkInk, 2f);
            SetAnchors(colBar, new Vector2(0.045f, 0.79f), new Vector2(0.955f, 0.855f));
            SetAnchors(CreateText("ColRank", colBar, "排名", 21, AccentCyan, TextAnchor.MiddleCenter, true, false).rectTransform, new Vector2(0.01f, 0f), new Vector2(0.14f, 1f));
            SetAnchors(CreateText("ColName", colBar, "街头玩家", 21, AccentCyan, TextAnchor.MiddleLeft, true, false).rectTransform, new Vector2(0.16f, 0f), new Vector2(0.50f, 1f));
            SetAnchors(CreateText("ColStage", colBar, "最高关卡", 21, AccentCyan, TextAnchor.MiddleCenter, true, false).rectTransform, new Vector2(0.50f, 0f), new Vector2(0.67f, 1f));
            SetAnchors(CreateText("ColKills", colBar, "总击杀", 21, AccentCyan, TextAnchor.MiddleCenter, true, false).rectTransform, new Vector2(0.67f, 0f), new Vector2(0.83f, 1f));
            SetAnchors(CreateText("ColTime", colBar, "最快通关", 21, AccentCyan, TextAnchor.MiddleCenter, true, false).rectTransform, new Vector2(0.83f, 0f), new Vector2(0.99f, 1f));

            RectTransform listBg = CreatePanel("ListBg", frame, new Color(0.09f, 0.11f, 0.18f, 0.95f), DarkInk, 3f);
            SetAnchors(listBg, new Vector2(0.045f, 0.255f), new Vector2(0.955f, 0.78f));

            _leaderboardRows.Clear();
            const int maxRows = 7;
            float rowStep = 0.94f / maxRows;
            for (int i = 0; i < maxRows; i++)
            {
                float yMax = 0.97f - i * rowStep;
                float yMin = yMax - rowStep + 0.014f;
                RectTransform rowRt = CreatePanel($"RankRow_{i}", listBg, CardBg, DarkInk, 2f);
                SetAnchors(rowRt, new Vector2(0.018f, yMin), new Vector2(0.982f, yMax));

                Image badgeImg = CreateImage("Badge", rowRt, AccentYellow, ProceduralArt.GetComicButtonSprite());
                badgeImg.type = Image.Type.Sliced;
                SetAnchors(badgeImg.rectTransform, new Vector2(0.015f, 0.12f), new Vector2(0.125f, 0.88f));
                Text rankTxt = CreateText("Rank", badgeImg.rectTransform, $"#{i + 1}", 21, DarkInk, TextAnchor.MiddleCenter, true, false);
                StretchFill(rankTxt.rectTransform, 2f);

                Text nameTxt = CreateText("Name", rowRt, "", 22, Color.white, TextAnchor.MiddleLeft, true, false);
                SetAnchors(nameTxt.rectTransform, new Vector2(0.15f, 0.05f), new Vector2(0.49f, 0.95f));

                Text stageTxt = CreateText("Stage", rowRt, "", 21, AccentYellow, TextAnchor.MiddleCenter, true, false);
                SetAnchors(stageTxt.rectTransform, new Vector2(0.50f, 0.05f), new Vector2(0.67f, 0.95f));

                Text killsTxt = CreateText("Kills", rowRt, "", 21, AccentGreen, TextAnchor.MiddleCenter, true, false);
                SetAnchors(killsTxt.rectTransform, new Vector2(0.67f, 0.05f), new Vector2(0.83f, 0.95f));

                Text timeTxt = CreateText("Time", rowRt, "", 21, AccentCyan, TextAnchor.MiddleCenter, true, false);
                SetAnchors(timeTxt.rectTransform, new Vector2(0.83f, 0.05f), new Vector2(0.985f, 0.95f));

                rowRt.gameObject.SetActive(false);
                _leaderboardRows.Add(new LeaderboardRowWidgets
                {
                    Root = rowRt.gameObject,
                    RowBg = rowRt.GetComponent<Image>(),
                    RankBadge = badgeImg,
                    RankText = rankTxt,
                    NameText = nameTxt,
                    StageText = stageTxt,
                    KillsText = killsTxt,
                    TimeText = timeTxt
                });
            }

            _leaderboardBodyText = CreateText("LeaderboardBody", listBg, "正在拉取榜单数据...", 26, new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleCenter, true, false);
            StretchFill(_leaderboardBodyText.rectTransform, 22f);

            RectTransform myRankBox = CreatePanel("MyRankBox", frame, new Color(0.11f, 0.17f, 0.24f, 0.98f), AccentGreen, 3f);
            SetAnchors(myRankBox, new Vector2(0.045f, 0.16f), new Vector2(0.955f, 0.24f));
            _leaderboardMyRankText = CreateText("MyRankText", myRankBox, "我的排名: --", 25, AccentGreen, TextAnchor.MiddleCenter, true, true);
            StretchFill(_leaderboardMyRankText.rectTransform, 6f);

            Button refreshBtn = CreateButton("RefreshRankBtn", frame, "刷新榜单", AccentCyan, DarkInk, 26, RefreshLeaderboard);
            SetAnchors(refreshBtn.GetComponent<RectTransform>(), new Vector2(0.16f, 0.04f), new Vector2(0.46f, 0.14f));

            Button closeBtn = CreateButton("CloseRankBtn", frame, "关闭", AccentYellow, DarkInk, 26, () =>
            {
                if (_leaderboardModal != null) _leaderboardModal.SetActive(false);
            });
            SetAnchors(closeBtn.GetComponent<RectTransform>(), new Vector2(0.54f, 0.04f), new Vector2(0.84f, 0.14f));

            _leaderboardModal.SetActive(false);
        }

        private void OpenLeaderboardModal()
        {
            if (_leaderboardModal == null) return;
            _leaderboardModal.SetActive(true);
            RefreshLeaderboard();
        }

        private void SetLeaderboardStatusText(string message)
        {
            for (int i = 0; i < _leaderboardRows.Count; i++)
            {
                _leaderboardRows[i].Root.SetActive(false);
            }
            if (_leaderboardBodyText != null)
            {
                _leaderboardBodyText.gameObject.SetActive(true);
                _leaderboardBodyText.text = message;
            }
        }

        private void RefreshLeaderboard()
        {
            if (_leaderboardBodyText == null || _leaderboardMyRankText == null) return;

            if (_gm == null || _gm.Backend == null || !_gm.Backend.IsLoggedIn)
            {
                SetLeaderboardStatusText("当前为本地离线模式，暂未连接云端排行榜服务器。");
                _leaderboardMyRankText.text = "我的排名: 离线";
                return;
            }

            SetLeaderboardStatusText("正在加载榜单数据...");
            _gm.Backend.FetchLeaderboard(10, res =>
            {
                if (_leaderboardBodyText == null) return;
                if (res == null || res.code != 0 || res.data == null)
                {
                    SetLeaderboardStatusText("排行榜加载失败，请稍后点击刷新。");
                    _leaderboardMyRankText.text = "我的排名: --";
                    return;
                }

                if (res.data.entries != null && res.data.entries.Length > 0)
                {
                    _leaderboardBodyText.gameObject.SetActive(false);
                    int showCount = Mathf.Min(_leaderboardRows.Count, res.data.entries.Length);
                    for (int i = 0; i < _leaderboardRows.Count; i++)
                    {
                        LeaderboardRowWidgets row = _leaderboardRows[i];
                        if (i >= showCount)
                        {
                            row.Root.SetActive(false);
                            continue;
                        }

                        LeaderboardEntryDto e = res.data.entries[i];
                        row.Root.SetActive(true);
                        row.RowBg.color = e.isMe
                            ? new Color(0.16f, 0.30f, 0.42f, 1f)
                            : ((i % 2 == 0) ? CardBg : new Color(0.15f, 0.18f, 0.29f, 1f));

                        Color badgeCol = e.rank == 1 ? AccentYellow
                            : (e.rank == 2 ? new Color(0.84f, 0.88f, 0.96f, 1f)
                            : (e.rank == 3 ? AccentOrange : new Color(0.32f, 0.38f, 0.52f, 1f)));
                        row.RankBadge.color = badgeCol;
                        row.RankText.text = $"#{e.rank}";
                        row.RankText.color = e.rank <= 3 ? DarkInk : Color.white;
                        row.NameText.text = e.isMe ? $"{e.nickname} (我)" : e.nickname;
                        row.NameText.color = e.isMe ? AccentYellow : Color.white;
                        row.StageText.text = $"第{e.unlockedStage}关";
                        row.KillsText.text = $"{e.totalKills} 杀";
                        row.TimeText.text = e.bestClearSeconds > 0 ? FormatTime(e.bestClearSeconds) : "--";
                    }
                }
                else
                {
                    SetLeaderboardStatusText("暂无上榜玩家，快去打一局吧!");
                }

                if (res.data.me != null && res.data.myRank > 0)
                {
                    string myClear = res.data.me.bestClearSeconds > 0 ? FormatTime(res.data.me.bestClearSeconds) : "--";
                    _leaderboardMyRankText.text = $"我的排名: 第 {res.data.myRank} 名  |  第{res.data.me.unlockedStage}关  |  总击杀 {res.data.me.totalKills}  |  最快 {myClear}";
                }
                else
                {
                    _leaderboardMyRankText.text = "我的排名: 暂未上榜";
                }
            });
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !WEIXINMINIGAME
        private void BuildGmPanel()
        {
            _gmPanel = CreateStretchObject("GmOverlayRoot", transform);
            GameObject safeRoot = CreateStretchObject("GmSafeArea", _gmPanel.transform);
            safeRoot.AddComponent<SafeAreaFitter>();

            RectTransform box = CreatePanel("GmPanelBox", safeRoot.transform, new Color(0.10f, 0.11f, 0.20f, 0.96f), AccentMagenta, 4f);
            SetAnchors(box, new Vector2(0.62f, 0.22f), new Vector2(0.98f, 0.80f));

            Text title = CreateText("GmTitle", box, "GM 调试面板 [F9]", 26, AccentYellow, TextAnchor.MiddleCenter, true, true);
            SetAnchors(title.rectTransform, new Vector2(0.04f, 0.855f), new Vector2(0.96f, 0.965f));

            // Row 1: Unlock All 5 Stages | Unlock All Skills | +100,000 Gold
            GameObject topRowObj = CreateStretchObject("GmTopRow", box);
            RectTransform topRowRt = topRowObj.GetComponent<RectTransform>();
            SetAnchors(topRowRt, new Vector2(0.04f, 0.695f), new Vector2(0.96f, 0.83f));
            HorizontalLayoutGroup topRowLayout = topRowObj.AddComponent<HorizontalLayoutGroup>();
            topRowLayout.spacing = 8f;
            topRowLayout.childControlWidth = true;
            topRowLayout.childControlHeight = true;
            topRowLayout.childForceExpandWidth = true;
            topRowLayout.childForceExpandHeight = true;

            CreateButton("GmUnlockStagesBtn", topRowRt, "解锁全部5关", AccentCyan, DarkInk, 19, () =>
            {
                if (_gm != null)
                {
                    _gm.GmUnlockAllStages();
                    RefreshMainMenu();
                }
            });

            CreateButton("GmUnlockSkillsBtn", topRowRt, "解锁全技能", AccentMagenta, Color.white, 19, () =>
            {
                if (_gm != null)
                {
                    _gm.GmUnlockAllSkills();
                    RefreshMainMenu();
                }
            });

            CreateButton("GmAddGoldBtn", topRowRt, "+100,000 金币", AccentYellow, DarkInk, 18, () =>
            {
                if (_gm != null)
                {
                    _gm.GmAddGold(100000);
                    RefreshMainMenu();
                }
            });

            // Row 2: 4 Primary Weapon Quick-Switch Buttons
            Text weaponRowLabel = CreateText("GmWeaponLabel", box, "切换主武器:", 19, new Color(0.86f, 0.90f, 0.98f), TextAnchor.MiddleLeft, true, false);
            SetAnchors(weaponRowLabel.rectTransform, new Vector2(0.05f, 0.595f), new Vector2(0.95f, 0.675f));

            GameObject weaponRowObj = CreateStretchObject("GmWeaponRow", box);
            RectTransform weaponRowRt = weaponRowObj.GetComponent<RectTransform>();
            SetAnchors(weaponRowRt, new Vector2(0.04f, 0.445f), new Vector2(0.96f, 0.59f));
            HorizontalLayoutGroup weaponLayout = weaponRowObj.AddComponent<HorizontalLayoutGroup>();
            weaponLayout.spacing = 8f;
            weaponLayout.childControlWidth = true;
            weaponLayout.childControlHeight = true;
            weaponLayout.childForceExpandWidth = true;
            weaponLayout.childForceExpandHeight = true;

            string[] shortNames = { "手枪", "步枪", "机枪", "巴雷特" };
            for (int i = 0; i < SaveData.PrimaryWeaponCount; i++)
            {
                int capturedId = i;
                string label = i < shortNames.Length ? shortNames[i] : SaveData.GetPrimaryWeaponName(i);
                Button wBtn = CreateButton($"GmWeaponBtn_{i}", weaponRowRt, label, new Color(0.24f, 0.28f, 0.40f, 1f), Color.white, 20, () =>
                {
                    if (_gm != null)
                    {
                        _gm.GmSwitchPrimaryWeapon(capturedId);
                        RefreshGmPanel();
                        RefreshMainMenu();
                    }
                });
                _gmWeaponBtns[i] = wBtn;
                _gmWeaponBtnImages[i] = wBtn.GetComponent<Image>();
                _gmWeaponBtnTexts[i] = wBtn.GetComponentInChildren<Text>();
            }

            // Row 3: Summon Current Stage Boss | God Mode Toggle
            Button bossBtn = CreateButton("GmSummonBossBtn", box, "召唤当前关Boss", AccentOrange, DarkInk, 20, () =>
            {
                if (_gm != null)
                {
                    _gm.GmSummonBossNow();
                }
            });
            SetAnchors(bossBtn.GetComponent<RectTransform>(), new Vector2(0.04f, 0.265f), new Vector2(0.485f, 0.405f));

            _gmGodModeBtn = CreateButton("GmGodModeBtn", box, "无敌开关: 关", DisabledGray, Color.white, 20, () =>
            {
                if (_gm != null)
                {
                    _gm.GmToggleGodMode();
                    RefreshGmPanel();
                }
            });
            SetAnchors(_gmGodModeBtn.GetComponent<RectTransform>(), new Vector2(0.515f, 0.265f), new Vector2(0.96f, 0.405f));
            _gmGodModeBtnImage = _gmGodModeBtn.GetComponent<Image>();
            _gmGodModeBtnText = _gmGodModeBtn.GetComponentInChildren<Text>();

            // Row 4: Close
            Button closeBtn = CreateButton("GmCloseBtn", box, "关闭", AccentRed, Color.white, 22, () =>
            {
                if (_gmPanel != null) _gmPanel.SetActive(false);
            });
            SetAnchors(closeBtn.GetComponent<RectTransform>(), new Vector2(0.24f, 0.065f), new Vector2(0.76f, 0.21f));

            _gmPanel.SetActive(false);
        }

        private void ToggleGmPanel()
        {
            if (_gmPanel == null) return;
            bool next = !_gmPanel.activeSelf;
            _gmPanel.SetActive(next);
            if (next)
            {
                RefreshGmPanel();
            }
        }

        private void RefreshGmPanel()
        {
            if (_gm == null) return;

            bool godOn = _gm.GmGodMode;
            if (_gmGodModeBtnText != null)
            {
                _gmGodModeBtnText.text = godOn ? "无敌开关: 开" : "无敌开关: 关";
                _gmGodModeBtnText.color = godOn ? DarkInk : Color.white;
            }
            if (_gmGodModeBtnImage != null)
            {
                _gmGodModeBtnImage.color = godOn ? AccentGreen : DisabledGray;
            }

            int activeWeapon = (int)_gm.ActivePrimaryWeapon;
            for (int i = 0; i < _gmWeaponBtns.Length; i++)
            {
                bool isActive = (i == activeWeapon);
                if (_gmWeaponBtnImages[i] != null)
                {
                    _gmWeaponBtnImages[i].color = isActive ? AccentYellow : new Color(0.24f, 0.28f, 0.40f, 1f);
                }
                if (_gmWeaponBtnTexts[i] != null)
                {
                    _gmWeaponBtnTexts[i].color = isActive ? DarkInk : Color.white;
                }
            }
        }
#endif

        private void BuildGlobalToastBanner()
        {
            GameObject toastSafe = CreateStretchObject("GlobalToastSafe", transform);
            toastSafe.AddComponent<SafeAreaFitter>();
            CanvasGroup cg = toastSafe.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            // Anchored at bottom-center so toasts never overlap top HUD, Boss HP, or LevelUp modal cards.
            RectTransform toastPanel = CreatePanel("ToastBanner", toastSafe.transform, new Color(0.10f, 0.12f, 0.20f, 0.94f), AccentCyan, 3f);
            SetAnchors(toastPanel, new Vector2(0.27f, 0.018f), new Vector2(0.73f, 0.084f));
            _toastText = CreateText("ToastText", toastPanel, "", 25, AccentYellow, TextAnchor.MiddleCenter, true, true);
            StretchFill(_toastText.rectTransform, 12f);
            _toastRoot = toastPanel.gameObject;
            _toastRoot.SetActive(false);
        }

        // ==================== Refresh & Runtime Updates ====================

        private void RefreshMainMenu()
        {
            if (_gm == null || _gm.Save == null)
            {
                return;
            }

            SaveData save = _gm.Save;
            string goldStr = $"金币: {save.gold}";
            if (_menuGoldText != null) _menuGoldText.text = goldStr;
            if (_talentModalGoldText != null) _talentModalGoldText.text = goldStr;
            if (_armoryModalGoldText != null) _armoryModalGoldText.text = goldStr;

            if (_heroNameplateText != null)
            {
                int eqSkillId = save.equippedSkill;
                string skillName = SaveData.GetTacticalSkillName(eqSkillId);
                int skillLv = Mathf.Max(1, save.GetTacticalSkillLevel(eqSkillId));
                string skillTag = $"{skillName}Lv.{skillLv}";
                if (_gm.PendingAdTrialWeapon.HasValue)
                {
                    string wName = SaveData.GetPrimaryWeaponName((int)_gm.PendingAdTrialWeapon.Value);
                    _heroNameplateText.text = $"墨影暴走潮鸡 · 试用{wName} · {skillTag}";
                }
                else if (!save.firstRunTrialDone && save.equippedWeapon == 0)
                {
                    _heroNameplateText.text = $"墨影暴走潮鸡 · 首局暴走机枪 · {skillTag}";
                }
                else
                {
                    string wName = SaveData.GetPrimaryWeaponName(save.equippedWeapon);
                    _heroNameplateText.text = $"墨影暴走潮鸡 · {wName} · {skillTag}";
                }
            }

            RefreshLobbyHeroSpotlight(save);

            if (_menuCloudStatusText != null)
            {
                bool online = _gm.IsBackendOnline;
                _menuCloudStatusText.text = online ? $"云端已连 (v{save.version})" : "本地模式";
                _menuCloudStatusText.color = online ? AccentGreen : new Color(0.80f, 0.86f, 0.94f);
            }

            RefreshStageShowcase();
            RefreshArmoryCards(save);
            RefreshSkillCards(save);

            bool anyTalentUpgradeable = false;
            for (int i = 0; i < _talentCards.Count; i++)
            {
                TalentCardWidgets card = _talentCards[i];
                int lv = save.GetTalentLevel(card.Type);
                int maxLv = save.GetTalentMaxLevel(card.Type);
                int cost = save.GetTalentUpgradeCost(card.Type);
                bool isMax = lv >= maxLv;
                bool canAfford = !isMax && save.gold >= cost;
                if (canAfford) anyTalentUpgradeable = true;

                card.NameText.text = save.GetTalentName(card.Type);
                card.LevelText.text = $"Lv.{lv}/{maxLv}";
                if (card.LevelFill != null)
                {
                    card.LevelFill.fillAmount = maxLv > 0 ? Mathf.Clamp01((float)lv / maxLv) : 0f;
                }
                card.DescText.text = save.GetTalentDesc(card.Type);
                card.UpgradeButton.interactable = canAfford;
                card.UpgradeButtonImage.color = isMax ? DisabledGray : (canAfford ? AccentYellow : new Color(0.45f, 0.42f, 0.34f, 1f));
                card.UpgradeButtonText.text = isMax ? "已满级" : $"升级 ({cost} 金币)";
                card.UpgradeButtonText.color = canAfford ? DarkInk : Color.white;
            }

            bool adsOn = _gm.AdsEnabled;
            if (_talentResetBtn != null)
            {
                _talentResetBtn.gameObject.SetActive(adsOn);
                if (adsOn)
                {
                    int refund = save.GetTotalTalentGoldSpent();
                    bool hasSpent = refund > 0;
                    _talentResetBtn.interactable = hasSpent;
                    if (_talentResetBtnImage != null)
                    {
                        _talentResetBtnImage.color = hasSpent ? AccentMagenta : DisabledGray;
                    }
                    if (_talentResetBtnText != null)
                    {
                        _talentResetBtnText.text = hasSpent
                            ? $"看广告重置 (退还 {refund} 金币)"
                            : "看广告重置 (暂无可退金币)";
                        _talentResetBtnText.color = hasSpent ? Color.white : new Color(0.84f, 0.86f, 0.92f, 1f);
                    }
                }
            }
            if (_talentCloseBtn != null)
            {
                RectTransform closeRt = _talentCloseBtn.GetComponent<RectTransform>();
                SetAnchors(closeRt, adsOn ? new Vector2(0.62f, 0.04f) : new Vector2(0.36f, 0.04f),
                    adsOn ? new Vector2(0.86f, 0.145f) : new Vector2(0.64f, 0.145f));
            }

            if (_talentBadgeRoot != null)
            {
                _talentBadgeRoot.SetActive(anyTalentUpgradeable);
            }
        }

        private void RefreshLobbyHeroSpotlight(SaveData save)
        {
            if (_lobbyHeroImage == null || _gm == null || save == null) return;

            int displayWeaponId = _gm.PendingAdTrialWeapon.HasValue
                ? (int)_gm.PendingAdTrialWeapon.Value
                : ((!save.firstRunTrialDone && save.equippedWeapon == 0)
                    ? (int)PrimaryWeaponType.Minigun
                    : save.equippedWeapon);

            if (displayWeaponId != _lastLobbyHeroWeaponId)
            {
                if (_lastLobbyHeroWeaponId >= 0)
                {
                    _lobbyHeroPopTimer = 0.28f;
                }
                _lastLobbyHeroWeaponId = displayWeaponId;

                Sprite poseSprite = Resources.Load<Sprite>(SaveData.GetPrimaryWeaponHeroArtPath(displayWeaponId));
                if (poseSprite == null)
                {
                    poseSprite = Resources.Load<Sprite>("Art/hero_player");
                }
                _lobbyHeroImage.sprite = poseSprite != null ? poseSprite : ProceduralArt.GetStarSprite();
            }
        }

        private void RefreshSkillCards(SaveData save)
        {
            if (_gm == null || save == null) return;

            for (int i = 0; i < _skillCards.Count; i++)
            {
                SkillCardWidgets card = _skillCards[i];
                int id = card.SkillId;
                bool owned = save.OwnsSkill(id);
                bool equipped = owned && save.equippedSkill == id;
                int lv = save.GetTacticalSkillLevel(id);
                int displayLv = Mathf.Max(1, lv);
                int price = SaveData.GetTacticalSkillPrice(id);
                int upgCost = save.GetTacticalSkillUpgradeCost(id);

                if (card.CooldownTagText != null)
                {
                    card.CooldownTagText.text = $"CD {Mathf.RoundToInt(SaveData.GetTacticalSkillCooldownAtLevel(id, displayLv))}秒";
                }
                if (card.SynergyTagText != null)
                {
                    card.SynergyTagText.text = SaveData.GetTacticalSkillSynergyTag(id);
                }
                if (card.DescText != null)
                {
                    card.DescText.text = SaveData.GetTacticalSkillDescAtLevel(id, displayLv);
                }

                if (card.StatusTagText != null)
                {
                    if (owned)
                    {
                        card.StatusTagText.text = equipped
                            ? $"Lv.{lv}/{SaveData.TacticalSkillMaxLevel} · 当前装备中"
                            : $"Lv.{lv}/{SaveData.TacticalSkillMaxLevel}";
                        card.StatusTagText.color = equipped ? AccentGreen : AccentCyan;
                    }
                    else
                    {
                        card.StatusTagText.text = "未解锁";
                        card.StatusTagText.color = AccentYellow;
                    }
                }

                RectTransform actionRt = card.ActionButton.GetComponent<RectTransform>();
                if (card.UpgradeButton != null)
                {
                    card.UpgradeButton.gameObject.SetActive(owned);
                }

                if (owned)
                {
                    SetAnchors(actionRt, new Vector2(0.07f, 0.138f), new Vector2(0.93f, 0.236f));
                    if (equipped)
                    {
                        card.ActionButton.interactable = false;
                        card.ActionButtonImage.color = AccentGreen;
                        card.ActionButtonText.text = "已装备";
                        card.ActionButtonText.color = DarkInk;
                    }
                    else
                    {
                        card.ActionButton.interactable = true;
                        card.ActionButtonImage.color = AccentCyan;
                        card.ActionButtonText.text = "装备";
                        card.ActionButtonText.color = DarkInk;
                    }

                    if (card.UpgradeButton != null)
                    {
                        bool isMax = lv >= SaveData.TacticalSkillMaxLevel;
                        bool canUpgrade = !isMax && upgCost > 0 && save.gold >= upgCost;
                        card.UpgradeButton.interactable = canUpgrade;
                        card.UpgradeButtonImage.color = isMax
                            ? DisabledGray
                            : (canUpgrade ? AccentYellow : new Color(0.45f, 0.42f, 0.34f, 1f));
                        card.UpgradeButtonText.text = isMax ? "已满级" : $"升级 ({upgCost}金)";
                        card.UpgradeButtonText.color = isMax
                            ? new Color(0.94f, 0.86f, 0.56f, 1f)
                            : (canUpgrade ? DarkInk : Color.white);
                    }
                }
                else
                {
                    SetAnchors(actionRt, new Vector2(0.07f, 0.06f), new Vector2(0.93f, 0.21f));
                    bool canAfford = save.gold >= price;
                    card.ActionButton.interactable = canAfford;
                    card.ActionButtonImage.color = canAfford ? AccentYellow : new Color(0.45f, 0.42f, 0.34f, 1f);
                    card.ActionButtonText.text = $"解锁 ({price}金)";
                    card.ActionButtonText.color = canAfford ? DarkInk : Color.white;
                }
            }
        }

        private void RefreshArmoryCards(SaveData save)
        {
            if (_gm == null || save == null) return;

            bool adsOn = _gm.AdsEnabled;
            int activeWeaponId = (int)_gm.ActivePrimaryWeapon;

            for (int i = 0; i < _armoryCards.Count; i++)
            {
                ArmoryCardWidgets card = _armoryCards[i];
                int id = card.WeaponId;
                bool owned = save.OwnsWeapon(id);
                bool equipped = owned && save.equippedWeapon == id;
                bool isTrialActive = !owned && ((_gm.PendingAdTrialWeapon.HasValue && (int)_gm.PendingAdTrialWeapon.Value == id) || activeWeaponId == id);
                int price = SaveData.GetPrimaryWeaponPrice(id);

                if (card.PromoBadgeRoot != null)
                {
                    bool showPromo = id == (int)PrimaryWeaponType.Minigun && !save.firstRunTrialDone && !owned;
                    card.PromoBadgeRoot.SetActive(showPromo);
                }

                if (card.StatusTagText != null)
                {
                    if (owned)
                    {
                        card.StatusTagText.text = equipped ? "当前装备中" : "已拥有";
                        card.StatusTagText.color = equipped ? AccentGreen : AccentCyan;
                    }
                    else if (isTrialActive)
                    {
                        card.StatusTagText.text = "已开启本局试用";
                        card.StatusTagText.color = AccentMagenta;
                    }
                    else
                    {
                        card.StatusTagText.text = $"售价: {price} 金币";
                        card.StatusTagText.color = AccentYellow;
                    }
                }

                RectTransform primaryRt = card.PrimaryButton.GetComponent<RectTransform>();
                bool showTrialBtn = !owned && adsOn;
                if (card.TrialButton != null)
                {
                    card.TrialButton.gameObject.SetActive(showTrialBtn);
                }

                if (showTrialBtn)
                {
                    SetAnchors(primaryRt, new Vector2(0.07f, 0.145f), new Vector2(0.93f, 0.255f));
                }
                else
                {
                    SetAnchors(primaryRt, new Vector2(0.07f, 0.06f), new Vector2(0.93f, 0.22f));
                }

                if (owned)
                {
                    if (equipped)
                    {
                        card.PrimaryButton.interactable = false;
                        card.PrimaryButtonImage.color = AccentGreen;
                        card.PrimaryButtonText.text = "已装备";
                        card.PrimaryButtonText.color = DarkInk;
                    }
                    else
                    {
                        card.PrimaryButton.interactable = true;
                        card.PrimaryButtonImage.color = AccentCyan;
                        card.PrimaryButtonText.text = "装备";
                        card.PrimaryButtonText.color = DarkInk;
                    }
                }
                else
                {
                    bool canAfford = save.gold >= price;
                    card.PrimaryButton.interactable = canAfford;
                    card.PrimaryButtonImage.color = canAfford ? AccentYellow : new Color(0.45f, 0.42f, 0.34f, 1f);
                    card.PrimaryButtonText.text = $"购买 ({price} 金币)";
                    card.PrimaryButtonText.color = canAfford ? DarkInk : Color.white;

                    if (card.TrialButton != null && showTrialBtn)
                    {
                        card.TrialButton.interactable = true;
                        card.TrialButtonImage.color = AccentMagenta;
                        card.TrialButtonText.text = isTrialActive ? "试用已就绪" : "看广告试用一局";
                        card.TrialButtonText.color = Color.white;
                    }
                }
            }
        }

        private void RefreshStageShowcase()
        {
            if (_gm == null || _gm.Catalog == null || _gm.Catalog.stages == null || _gm.Catalog.stages.Count == 0)
            {
                return;
            }

            int totalStages = _gm.Catalog.stages.Count;
            StageConfig stage = GetSelectedStage();
            if (stage == null)
            {
                return;
            }

            int stageNumber = stage.stageIndex > 0 ? stage.stageIndex : (_selectedStageIdx + 1);
            int unlockedStage = _gm.Save != null ? _gm.Save.unlockedStage : 1;
            bool unlocked = stageNumber <= unlockedStage;
            _lobbyPlayUnlocked = unlocked;

            if (_showcaseAccentStripe != null) _showcaseAccentStripe.color = stage.shopAccentColor;
            if (_showcaseIndexText != null) _showcaseIndexText.text = $"第 {stageNumber} 关 / {totalStages}";
            if (_showcaseTitleText != null) _showcaseTitleText.text = stage.stageName;
            if (_showcaseSubText != null) _showcaseSubText.text = stage.subtitle;
            if (_showcaseRewardText != null) _showcaseRewardText.text = $"通关奖励: +{stage.clearGoldReward} 金币";

            if (_showcaseBgImg != null)
            {
                Sprite bgPreview = Resources.Load<Sprite>($"Art/bg_stage{stageNumber}");
                if (bgPreview == null)
                {
                    bgPreview = Resources.Load<Sprite>("Art/bg_stage1");
                }
                _showcaseBgImg.sprite = bgPreview != null ? bgPreview : ProceduralArt.GetRectSprite();
                _showcaseBgImg.color = unlocked ? new Color(0.90f, 0.92f, 0.98f, 1f) : new Color(0.42f, 0.45f, 0.54f, 1f);
            }

            if (_showcaseBossImg != null)
            {
                Sprite bossArt = ResolveStageBossPreviewSprite(stage, stageNumber);
                _showcaseBossImg.gameObject.SetActive(bossArt != null);
                if (bossArt != null)
                {
                    _showcaseBossImg.sprite = bossArt;
                    _showcaseBossImg.color = unlocked ? Color.white : new Color(0.45f, 0.48f, 0.56f, 0.92f);
                }
            }

            if (_showcasePrevBtn != null) _showcasePrevBtn.interactable = totalStages > 1;
            if (_showcaseNextBtn != null) _showcaseNextBtn.interactable = totalStages > 1;

            if (_lobbyPlayBtn != null)
            {
                _lobbyPlayBtn.interactable = unlocked;
                if (_lobbyPlayBtnImage != null) _lobbyPlayBtnImage.color = unlocked ? AccentGreen : DisabledGray;
                if (_lobbyPlayBtnText != null)
                {
                    _lobbyPlayBtnText.text = unlocked ? "开始出击!" : "通关前序解锁";
                    _lobbyPlayBtnText.color = unlocked ? DarkInk : Color.white;
                }
            }
        }

        private static Sprite ResolveStageBossPreviewSprite(StageConfig stage, int stageNumber)
        {
            if (stage != null && stage.bossEnemy != null)
            {
                if (stage.bossEnemy.customSprite != null)
                {
                    return stage.bossEnemy.customSprite;
                }

                if (!string.IsNullOrEmpty(stage.bossEnemy.id))
                {
                    Sprite byId = Resources.Load<Sprite>($"Art/{stage.bossEnemy.id}");
                    if (byId != null) return byId;
                }
            }

            string[] bossArtPaths =
            {
                "Art/boss_claw_machine",
                "Art/boss_sightseeing_bus",
                "Art/boss_neon_dj_mech",
                "Art/boss_sightseeing_bus",
                "Art/boss_neon_dj_mech"
            };
            if (stageNumber >= 1 && stageNumber <= bossArtPaths.Length)
            {
                Sprite byStage = Resources.Load<Sprite>(bossArtPaths[stageNumber - 1]);
                if (byStage != null) return byStage;
            }

            if (stage != null && stage.bossEnemy != null)
            {
                switch (stage.bossEnemy.bossPattern)
                {
                    case BossPatternType.ClawMachine: return Resources.Load<Sprite>("Art/boss_claw_machine");
                    case BossPatternType.SightseeingBus: return Resources.Load<Sprite>("Art/boss_sightseeing_bus");
                    case BossPatternType.NeonDjMech: return Resources.Load<Sprite>("Art/boss_neon_dj_mech");
                }
            }

            return null;
        }

        private void UpdateHudValues()
        {
            if (_gm == null)
            {
                return;
            }

            if (_gm.Player != null && _gm.Player.Stats != null)
            {
                float maxHp = Mathf.Max(1f, _gm.Player.Stats.MaxHp);
                float hp = Mathf.Clamp(_gm.Player.CurrentHp, 0f, maxHp);
                _hpFill.fillAmount = hp / maxHp;
                _hpText.text = $"HP {Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(maxHp)}";

                float dashCd = Mathf.Clamp01(_gm.Player.DashCooldownNormalized);
                _dashCooldownOverlay.fillAmount = dashCd;
                _dashLabel.text = dashCd > 0.01f ? "冷却中" : "闪避\nDASH";
            }

            int expNeed = Mathf.Max(1, _gm.ExpToNextLevel);
            _expFill.fillAmount = Mathf.Clamp01((float)_gm.CurrentExp / expNeed);
            _expText.text = $"Lv.{_gm.PlayerLevel}  ({Mathf.Min(_gm.CurrentExp, expNeed)}/{expNeed})";

            if (_gm.Weapons != null)
            {
                _loadoutText.text = _gm.Weapons.GetLoadoutSummary();
            }

            BossController boss = _gm.Spawner != null ? _gm.Spawner.ActiveBoss : null;
            bool bossAlive = boss != null && !boss.IsDead;

            if (_gm.IsBossWave || bossAlive)
            {
                _stageWaveText.text = "最终波 · BOSS 激战";
                _stageWaveText.color = AccentYellow;
                if (_waveProgressFill != null)
                {
                    _waveProgressFill.fillAmount = 1f;
                    _waveProgressFill.color = AccentRed;
                }
            }
            else
            {
                int curWave = Mathf.Max(1, _gm.CurrentWaveNumber);
                int totalWaves = Mathf.Max(1, _gm.TotalWaves);
                int remEnemies = Mathf.Max(0, _gm.CurrentWaveRemainingEnemies);
                _stageWaveText.text = $"第 {curWave}/{totalWaves} 波 · 剩余 {remEnemies} 敌";
                _stageWaveText.color = Color.white;
                if (_waveProgressFill != null)
                {
                    _waveProgressFill.fillAmount = Mathf.Clamp01((float)curWave / totalWaves);
                    _waveProgressFill.color = AccentCyan;
                }
            }

            if (bossAlive)
            {
                _bossBarRoot.SetActive(true);
                float bossMax = Mathf.Max(1f, boss.MaxHp);
                _bossHpFill.fillAmount = Mathf.Clamp01(boss.CurrentHp / bossMax);
                string bossTitle = boss.Config != null ? boss.Config.displayName : "街区霸主";
                _bossHpText.text = $"{bossTitle}  {Mathf.CeilToInt(boss.CurrentHp)} / {Mathf.CeilToInt(bossMax)}";
            }
            else
            {
                _bossBarRoot.SetActive(false);
            }

            _killsGoldText.text = $"击杀 {_gm.KillCount}  |  金币 {_gm.RunGold}";
            RefreshMuteButtonVisual();
            UpdateAmmoReloadVisual();
            UpdateTacticalSkillButtonVisual();
            UpdateUltimateButtonVisual();

            if (_gm.RapidFireRemaining > 0f)
            {
                _rapidFireBadge.SetActive(true);
                _rapidFireText.text = $"双倍火力 {_gm.RapidFireRemaining:0.0}s";
            }
            else if (_rapidFireBadge.activeSelf)
            {
                _rapidFireBadge.SetActive(false);
            }

            if (_comboBadgeRoot != null)
            {
                string badgeText = _gm.ActiveComboTimer > 0f && !string.IsNullOrEmpty(_gm.ActiveComboBadge)
                    ? _gm.ActiveComboBadge
                    : (_gm.Weapons != null ? _gm.Weapons.GetActiveSynergyBadgeText() : null);

                bool hasCombo = !string.IsNullOrEmpty(badgeText);
                _comboBadgeRoot.SetActive(hasCombo);
                if (hasCombo)
                {
                    _comboBadgeText.text = badgeText;
                    if (_gm.ActiveComboTimer > 0f)
                    {
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
                        _comboBadgeBg.color = Color.Lerp(new Color(0.56f, 0.14f, 0.44f, 0.96f), AccentMagenta, pulse);
                        _comboBadgeText.color = Color.Lerp(AccentYellow, Color.white, pulse);
                    }
                    else
                    {
                        _comboBadgeBg.color = new Color(0.14f, 0.24f, 0.38f, 0.94f);
                        _comboBadgeText.color = AccentCyan;
                    }
                }
            }

            if (_firstRunTrialBanner != null)
            {
                _firstRunTrialBanner.SetActive(_gm.IsFirstRunMinigunTrialActive);
            }
        }

        private void UpdateAmmoReloadVisual()
        {
            if (_ammoText == null || _ammoFill == null || _gm == null) return;

            if (_gm.IsPrimaryReloading)
            {
                float prog = Mathf.Clamp01(_gm.PrimaryReloadProgress);
                _ammoFill.fillAmount = prog;
                _ammoFill.color = Color.Lerp(AccentCyan, AccentYellow, prog);
                _ammoText.text = "换弹中...";
                _ammoText.color = AccentYellow;
                return;
            }

            int maxAmmo = Mathf.Max(1, _gm.PrimaryMaxAmmo);
            int curAmmo = Mathf.Clamp(_gm.PrimaryCurrentAmmo, 0, maxAmmo);
            float ratio = (float)curAmmo / maxAmmo;
            bool lowAmmo = ratio < 0.25f;

            _ammoFill.fillAmount = ratio;
            _ammoFill.color = lowAmmo ? AccentOrange : Color.white;
            _ammoText.text = $"{curAmmo}/{maxAmmo}  [R]";
            _ammoText.color = lowAmmo ? AccentOrange : Color.white;
        }

        private void UpdateTacticalSkillButtonVisual()
        {
            if (_skillBtn == null || _gm == null) return;

            int skillId = (int)_gm.ActiveTacticalSkill;
            if (skillId != _lastHudSkillId)
            {
                _lastHudSkillId = skillId;
                Color accent = GetTacticalSkillAccentColor(skillId);
                if (_skillIconImage != null)
                {
                    Sprite icon = Resources.Load<Sprite>(SaveData.GetTacticalSkillArtPath(skillId));
                    _skillIconImage.sprite = icon != null ? icon : ProceduralArt.GetStarSprite();
                    _skillIconImage.color = icon != null ? Color.white : accent;
                }
                if (_skillNameText != null)
                {
                    _skillNameText.text = $"{GetTacticalSkillShortName(skillId)} [F]";
                }
            }

            bool ready = _gm.IsTacticalSkillReady;
            float cdNorm = Mathf.Clamp01(_gm.TacticalSkillCooldownNormalized);

            if (_skillCooldownOverlay != null)
            {
                _skillCooldownOverlay.fillAmount = ready ? 0f : cdNorm;
            }
            if (_skillCooldownText != null)
            {
                _skillCooldownText.gameObject.SetActive(!ready);
                if (!ready)
                {
                    _skillCooldownText.text = $"{Mathf.CeilToInt(_gm.TacticalSkillCooldownRemaining)}s";
                }
            }
            if (_skillOuterRing != null)
            {
                Color accent = GetTacticalSkillAccentColor(skillId);
                if (ready)
                {
                    float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 8f);
                    accent.a = pulse;
                    _skillOuterRing.color = accent;
                }
                else
                {
                    _skillOuterRing.color = new Color(0.45f, 0.50f, 0.62f, 0.55f);
                }
            }
            if (!_skillBtn.IsHeld)
            {
                float scale = ready ? (1f + 0.035f * Mathf.Sin(Time.unscaledTime * 7f)) : 1f;
                _skillBtn.transform.localScale = Vector3.one * scale;
            }
        }

        private void PopulateLevelUpChoices(List<UpgradeChoice> choices)
        {
            _currentChoices = choices ?? new List<UpgradeChoice>();

            for (int i = 0; i < _choiceCards.Count; i++)
            {
                ChoiceCardWidgets card = _choiceCards[i];
                if (i < _currentChoices.Count && _currentChoices[i] != null)
                {
                    UpgradeChoice c = _currentChoices[i];
                    card.Root.SetActive(true);
                    card.BoundChoice = c;
                    Color badgeCol = c.BadgeColor.a > 0.01f ? c.BadgeColor : AccentYellow;
                    card.BadgeImage.color = badgeCol;
                    card.BadgeText.text = string.IsNullOrEmpty(c.Tag) ? "强化" : c.Tag;
                    card.TitleText.text = c.Title;
                    card.DescText.text = c.Description;
                    BindChoiceCardIcon(card, c, badgeCol);
                }
                else
                {
                    card.BoundChoice = null;
                    card.Root.SetActive(false);
                }
            }

            bool adsOn = _gm == null || _gm.AdsEnabled;
            _refreshChoicesBtn.gameObject.SetActive(adsOn);
            _takeAllBtn.gameObject.SetActive(adsOn);
            _refreshChoicesBtn.interactable = adsOn && !_refreshedThisModal;
            _refreshChoicesBtn.GetComponent<Image>().color = _refreshedThisModal ? DisabledGray : AccentCyan;
            _refreshChoicesText.text = _refreshedThisModal ? "本轮已刷新 (0/1)" : "看广告刷新 (1/1)";

            int takeAllRem = _gm != null ? _gm.TakeAllAdsRemaining : GameManager.MaxTakeAllAdsPerRun;
            bool canTakeAll = adsOn && _currentChoices.Count > 0 && takeAllRem > 0;
            _takeAllBtn.interactable = canTakeAll;
            if (_takeAllBtnImage != null)
            {
                _takeAllBtnImage.color = canTakeAll ? AccentMagenta : DisabledGray;
            }
            if (_takeAllBtnText != null)
            {
                _takeAllBtnText.text = takeAllRem > 0
                    ? $"看广告全都要 (剩余 {takeAllRem}/{GameManager.MaxTakeAllAdsPerRun})"
                    : $"本局全都要次数已用完 (0/{GameManager.MaxTakeAllAdsPerRun})";
                _takeAllBtnText.color = canTakeAll ? Color.white : new Color(0.84f, 0.86f, 0.92f, 1f);
            }
        }

        private void OnClickAdRefresh()
        {
            if (_gm == null || _refreshedThisModal)
            {
                return;
            }

            _gm.RequestRefreshChoices(newChoices =>
            {
                _refreshedThisModal = true;
                PopulateLevelUpChoices(newChoices);
            });
        }

        private void OnClickAdTakeAll()
        {
            if (_gm == null || _gm.Ads == null || _currentChoices == null || _currentChoices.Count == 0 || _gm.TakeAllAdsRemaining <= 0)
            {
                return;
            }

            List<UpgradeChoice> snapshot = new List<UpgradeChoice>(_currentChoices);
            _gm.Ads.ShowRewardedAd("levelup_take_all", ok =>
            {
                if (ok && _gm != null)
                {
                    _gm.ApplyAllPendingChoices(snapshot);
                }
            });
        }

        private void RefreshResultPanel()
        {
            if (_gm == null)
            {
                return;
            }

            bool isVictory = _gm.State == GameState.Victory;
            _resultHeaderText.text = isVictory ? "街区清空 · 大获全胜!" : "挑战失败 · 差点就赢了!";
            _resultHeaderText.color = isVictory ? AccentYellow : AccentRed;

            string stageName = _gm.CurrentStage != null ? _gm.CurrentStage.stageName : "都市街区";
            int totalWaves = Mathf.Max(1, _gm.TotalWaves);
            int curWave = Mathf.Clamp(_gm.CurrentWaveNumber, 0, totalWaves);
            string waveSummary = isVictory ? $"{totalWaves}/{totalWaves} (全部清剿)" : $"{curWave}/{totalWaves}";
            _resultStatsText.text =
                $"关卡：{stageName}\n" +
                $"通关波数：{waveSummary}    |    击杀总数：{_gm.KillCount}\n" +
                $"本局金币：+{_gm.RunGold}    |    总金币：{(_gm.Save != null ? _gm.Save.gold : _gm.RunGold)}";

            bool adsOn = _gm.AdsEnabled;
            bool canRevive = adsOn && !isVictory && !_gm.HasRevivedThisRun;
            _reviveBtn.gameObject.SetActive(canRevive);

            _doubleGoldBtn.gameObject.SetActive(adsOn);
            bool canDoubleGold = adsOn && !_gm.HasDoubledGoldThisRun;
            _doubleGoldBtn.interactable = canDoubleGold;
            _doubleGoldBtn.GetComponent<Image>().color = canDoubleGold ? AccentYellow : DisabledGray;
            _doubleGoldBtnText.text = canDoubleGold ? "看广告双倍金币" : "已领取双倍金币";
            _doubleGoldBtnText.color = canDoubleGold ? DarkInk : Color.white;

            // Expand double gold button if revive button is hidden on Victory/post-revive.
            RectTransform dgRect = _doubleGoldBtn.GetComponent<RectTransform>();
            SetAnchors(dgRect, canRevive ? new Vector2(0.52f, 0.26f) : new Vector2(0.22f, 0.26f),
                canRevive ? new Vector2(0.92f, 0.39f) : new Vector2(0.78f, 0.39f));
        }

        private void UpdateUltimateButtonVisual()
        {
            if (_ultBtn == null || _gm == null)
            {
                return;
            }

            float norm = Mathf.Clamp01(_gm.UltimateNormalized);
            bool ready = _gm.IsUltimateReady;
            int weaponId = (int)_gm.ActivePrimaryWeapon;
            string ultName = SaveData.GetPrimaryWeaponUltimateName(weaponId);
            GetPrimaryWeaponUltimateColors(weaponId, out Color ultPrimary, out Color ultSecondary);

            if (_ultChargeFill != null)
            {
                _ultChargeFill.fillAmount = norm;
                _ultChargeFill.color = ready
                    ? Color.Lerp(ultPrimary, ultSecondary, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f))
                    : new Color(ultPrimary.r, ultPrimary.g, ultPrimary.b, 0.72f);
            }

            if (_ultOuterRing != null)
            {
                float ringAlpha = ready ? (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 10f)) : 0.45f;
                Color ringCol = ready ? ultSecondary : ultPrimary;
                ringCol.a = ringAlpha;
                _ultOuterRing.color = ringCol;
            }

            if (_ultLabel != null)
            {
                if (ready)
                {
                    _ultLabel.text = $"{ultName}\n[E]";
                    _ultLabel.color = DarkInk;
                }
                else
                {
                    int pct = Mathf.FloorToInt(norm * 100f);
                    _ultLabel.text = $"大招\n{pct}%";
                    _ultLabel.color = Color.white;
                }
            }

            if (!_ultBtn.IsHeld)
            {
                float pulseScale = ready ? (1.0f + 0.055f * Mathf.Sin(Time.unscaledTime * 9f)) : 1.0f;
                _ultBtn.transform.localScale = Vector3.one * pulseScale;
            }

            if (_ultComboText != null)
            {
                _ultComboText.text = ready ? $"【{ultName}】就绪!" : $"专属: {ultName}";
                _ultComboText.color = ready ? ultSecondary : new Color(0.90f, 0.95f, 1f);
                if (_ultComboBg != null)
                {
                    _ultComboBg.color = ready
                        ? new Color(ultPrimary.r * 0.42f + 0.08f, ultPrimary.g * 0.42f + 0.08f, ultPrimary.b * 0.42f + 0.12f, 0.96f)
                        : new Color(0.12f, 0.16f, 0.26f, 0.90f);
                }
            }
        }

        private void OnClickToggleMute()
        {
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.ToggleMute();
                if (!SoundManager.Instance.IsMuted)
                {
                    SoundManager.Instance.PlayButtonClick();
                }
            }
            RefreshMuteButtonVisual();
        }

        private void RefreshMuteButtonVisual()
        {
            if (_muteBtnText == null || _muteBtnImage == null)
            {
                return;
            }

            bool muted = SoundManager.Instance != null && SoundManager.Instance.IsMuted;
            _muteBtnText.text = muted ? "音效: 关" : "音效: 开";
            _muteBtnText.color = muted ? Color.white : DarkInk;
            _muteBtnImage.color = muted ? DisabledGray : AccentGreen;
        }

        private void PushTouchMoveInput()
        {
            if (_gm == null || _gm.Player == null)
            {
                return;
            }

            _gm.Player.SetMoveVector(_isPaused ? Vector2.zero : _joystickDir);
        }

        private void ResetTouchControls()
        {
            _joystickDir = Vector2.zero;
            if (_joystick != null) _joystick.ResetJoystick();
            if (_dashBtn != null) _dashBtn.ForceRelease();
            if (_skillBtn != null) _skillBtn.ForceRelease();
            if (_ultBtn != null) _ultBtn.ForceRelease();
            if (_gm != null && _gm.Player != null)
            {
                _gm.Player.SetMoveVector(Vector2.zero);
            }
        }

        private void SetPaused(bool paused)
        {
            _isPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (_pauseOverlay != null)
            {
                _pauseOverlay.SetActive(paused);
            }
            if (paused)
            {
                ResetTouchControls();
            }
        }

        // ==================== UI Factory Helpers ====================

        private static GameObject CreateStretchObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            StretchFill(go.GetComponent<RectTransform>());
            return go;
        }

        private static void BindChoiceCardIcon(ChoiceCardWidgets card, UpgradeChoice c, Color accent)
        {
            if (card == null || card.IconImage == null || card.IconBg == null) return;

            Sprite art = null;
            if (c.Weapon != null)
            {
                if (c.Weapon.projectileSprite != null)
                {
                    art = c.Weapon.projectileSprite;
                }
                else if (c.Weapon.weaponType == WeaponType.BobaGatling) art = Resources.Load<Sprite>("Art/proj_boba_bullet");
                else if (c.Weapon.weaponType == WeaponType.SodaGrenade) art = Resources.Load<Sprite>("Art/proj_soda_grenade");
                else if (c.Weapon.weaponType == WeaponType.NeonSkateboard) art = Resources.Load<Sprite>("Art/proj_neon_skateboard");
                else if (c.Weapon.weaponType == WeaponType.PowerBankBolt) art = Resources.Load<Sprite>("Art/icon_powerbank_bolt");
            }
            else if (c.Kind == UpgradeChoiceKind.PassiveLevel)
            {
                switch (c.Passive)
                {
                    case PassiveType.IcedAmericano: art = Resources.Load<Sprite>("Art/icon_iced_americano"); break;
                    case PassiveType.MegaPowerBank: art = Resources.Load<Sprite>("Art/icon_mega_powerbank"); break;
                    case PassiveType.LuckyKoi: art = Resources.Load<Sprite>("Art/icon_lucky_koi"); break;
                    case PassiveType.ShockproofCase: art = Resources.Load<Sprite>("Art/icon_shockproof_case"); break;
                }
            }
            else if (c.Kind == UpgradeChoiceKind.HealAndGold)
            {
                art = Resources.Load<Sprite>("Art/crate_blindbox");
            }

            if (art != null)
            {
                card.IconImage.sprite = art;
                card.IconImage.color = Color.white;
                card.IconBg.color = new Color(accent.r * 0.35f + 0.08f, accent.g * 0.35f + 0.08f, accent.b * 0.35f + 0.14f, 1f);
            }
            else
            {
                card.IconImage.sprite = ProceduralArt.GetStarSprite();
                card.IconImage.color = accent;
                card.IconBg.color = new Color(0.10f, 0.13f, 0.22f, 1f);
            }
        }

        private static void AddHalftoneOverlay(Transform parent, Color tint)
        {
            GameObject go = CreateStretchObject("HalftoneOverlay", parent);
            Image img = go.AddComponent<Image>();
            img.sprite = ProceduralArt.GetHalftoneTileSprite();
            img.type = Image.Type.Tiled;
            img.color = tint;
            img.raycastTarget = false;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Color bg, Color outlineColor, float outlineSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = ProceduralArt.GetComicPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = bg;

            // Baked 9-slice sprite already provides thick black comic ink outline + hard drop shadow;
            // only add Unity Outline for bright neon accent borders (Yellow/Cyan/Red/Green/Magenta).
            bool isColoredAccent = outlineSize > 0.5f && (outlineColor.r + outlineColor.g + outlineColor.b) > 0.45f;
            if (isColoredAccent)
            {
                Outline outline = go.AddComponent<Outline>();
                outline.effectColor = outlineColor;
                outline.effectDistance = new Vector2(Mathf.Min(outlineSize, 3.5f), -Mathf.Min(outlineSize, 3.5f));
            }

            return go.GetComponent<RectTransform>();
        }

        private static Image CreateImage(string name, Transform parent, Color color, Sprite sprite = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite != null ? sprite : ProceduralArt.GetRectSprite();
            img.color = color;
            return img;
        }

        private static Text CreateText(
            string name,
            Transform parent,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment,
            bool bold,
            bool outline)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text txt = go.GetComponent<Text>();
            txt.font = GetBuiltinFont();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            txt.raycastTarget = false;

            if (outline)
            {
                Outline ol = go.AddComponent<Outline>();
                ol.effectColor = DarkInk;
                ol.effectDistance = new Vector2(2f, -2f);

                Shadow sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0.02f, 0.02f, 0.06f, 0.85f);
                sh.effectDistance = new Vector2(2.5f, -3.5f);
            }

            return txt;
        }

        private static Button CreateButton(
            string name,
            Transform parent,
            string label,
            Color bg,
            Color textColor,
            int fontSize,
            Action onClick,
            bool playClickSfx = true)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = ProceduralArt.GetComicButtonSprite();
            img.type = Image.Type.Sliced;
            img.color = bg;

            RectTransform rt = go.GetComponent<RectTransform>();
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                if (playClickSfx)
                {
                    SoundManager.Instance?.PlayButtonClick();
                }
                onClick?.Invoke();
            });

            Text txt = CreateText("Label", rt, label, fontSize, textColor, TextAnchor.MiddleCenter, true, false);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(8f, 10f);
            txt.rectTransform.offsetMax = new Vector2(-8f, -4f);
            return btn;
        }

        private static VirtualJoystick CreateVirtualJoystick(Transform parent, Vector2 anchoredPos, float outerSize, float knobSize)
        {
            GameObject root = new GameObject("VirtualJoystick", typeof(RectTransform), typeof(Image), typeof(VirtualJoystick));
            root.transform.SetParent(parent, false);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.zero;
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = anchoredPos;
            rootRt.sizeDelta = new Vector2(outerSize, outerSize);

            Image baseCircle = root.GetComponent<Image>();
            baseCircle.sprite = ProceduralArt.GetCircleSprite();
            baseCircle.color = new Color(0.10f, 0.14f, 0.24f, 0.52f);

            Image neonRing = CreateImage("OuterRing", rootRt, new Color(0.24f, 0.90f, 1.0f, 0.85f), ProceduralArt.GetRingSprite());
            StretchFill(neonRing.rectTransform);
            neonRing.raycastTarget = false;

            GameObject knobGo = new GameObject("HandleKnob", typeof(RectTransform), typeof(Image), typeof(Outline));
            knobGo.transform.SetParent(rootRt, false);
            RectTransform knobRt = knobGo.GetComponent<RectTransform>();
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.pivot = new Vector2(0.5f, 0.5f);
            knobRt.anchoredPosition = Vector2.zero;
            knobRt.sizeDelta = new Vector2(knobSize, knobSize);

            Image knobImg = knobGo.GetComponent<Image>();
            knobImg.sprite = ProceduralArt.GetCircleSprite();
            knobImg.color = new Color(0.95f, 0.98f, 1.0f, 0.94f);
            knobImg.raycastTarget = false;

            Outline knobOutline = knobGo.GetComponent<Outline>();
            knobOutline.effectColor = AccentCyan;
            knobOutline.effectDistance = new Vector2(3f, -3f);

            Text hint = CreateText("JoystickHint", rootRt, "拖动走位 / WASD", 20, new Color(0.86f, 0.94f, 1f, 0.90f), TextAnchor.MiddleCenter, true, true);
            RectTransform hintRt = hint.rectTransform;
            hintRt.anchorMin = new Vector2(0.5f, 0f);
            hintRt.anchorMax = new Vector2(0.5f, 0f);
            hintRt.pivot = new Vector2(0.5f, 1f);
            hintRt.anchoredPosition = new Vector2(0f, -6f);
            hintRt.sizeDelta = new Vector2(260f, 34f);

            VirtualJoystick joystick = root.GetComponent<VirtualJoystick>();
            joystick.Configure(rootRt, knobRt, (outerSize - knobSize) * 0.52f);
            return joystick;
        }

        private static RectTransform CreateBar(
            string name,
            Transform parent,
            Color bgColor,
            Color fillColor,
            out Image fillImg,
            out Text labelText)
        {
            RectTransform bg = CreatePanel(name, parent, bgColor, DarkInk, 2f);

            fillImg = CreateImage("Fill", bg, fillColor, ProceduralArt.GetComicBarFillSprite());
            StretchFill(fillImg.rectTransform, 4f);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;

            labelText = CreateText("Label", bg, "", 20, Color.white, TextAnchor.MiddleCenter, true, true);
            StretchFill(labelText.rectTransform);

            return bg;
        }

        private static TouchControlButton CreateTouchCircleButton(
            string name,
            Transform parent,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            int fontSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(TouchControlButton));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.sprite = ProceduralArt.GetCircleSprite();
            img.color = bgColor;

            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = DarkInk;
            ol.effectDistance = new Vector2(4f, -4f);

            // Avoid double-thick dark ink outline when label text itself is already DarkInk (e.g. cyan Dash button).
            bool useOutline = (textColor.r + textColor.g + textColor.b) > 0.6f;
            Text txt = CreateText("Label", rt, label, fontSize, textColor, TextAnchor.MiddleCenter, true, useOutline);
            StretchFill(txt.rectTransform, 10f);

            return go.GetComponent<TouchControlButton>();
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchFill(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int m = total / 60;
            int s = total % 60;
            return $"{m:00}:{s:00}";
        }
    }
}
