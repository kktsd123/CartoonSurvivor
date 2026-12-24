using UnityEngine;
using UnityEngine.EventSystems;

namespace CartoonSurvivor
{
    /// <summary>
    /// Single-component runtime bootstrap. Drop onto an empty GameObject (or use the Editor setup menu)
    /// and press Play to assemble the full 16:9 landscape side-scrolling cartoon survivor game.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Optional ScriptableObject Catalog (auto-generated in memory if empty)")]
        [SerializeField] private GameCatalog gameCatalog;

        [Header("Camera Settings")]
        [SerializeField] private float fieldOfView = 34f;

        private bool _bootstrapped;

        public GameCatalog Catalog
        {
            get => gameCatalog;
            set => gameCatalog = value;
        }

        private void Awake()
        {
            BootstrapGame();
        }

        private void Start()
        {
            if (!_bootstrapped)
            {
                BootstrapGame();
            }
        }

        public void BootstrapGame()
        {
            if (_bootstrapped)
            {
                return;
            }
            _bootstrapped = true;

            ConfigureDisplayOrientation();

            PoolManager pool = FindOrCreate<PoolManager>("[PoolManager]");
            _ = pool;

            SoundManager sound = FindOrCreate<SoundManager>("[SoundManager]");
            _ = sound;

            VfxManager vfx = FindOrCreate<VfxManager>("[VfxManager]");
            _ = vfx;

            CameraFollow2D cameraRig = EnsureMainCamera();
            UrbanParallaxBg parallaxBg = FindOrCreate<UrbanParallaxBg>("[UrbanParallaxBg]");

            SideScrollerPlayer player = FindObjectOfType<SideScrollerPlayer>();
            if (player == null)
            {
                GameObject playerGo = new GameObject("[Player]");
                playerGo.transform.position = Vector3.zero;
                player = playerGo.AddComponent<SideScrollerPlayer>();
            }

            AutoWeaponSystem weapons = player.GetComponent<AutoWeaponSystem>();
            if (weapons == null)
            {
                weapons = player.gameObject.AddComponent<AutoWeaponSystem>();
            }

            if (cameraRig != null)
            {
                cameraRig.SetTarget(player.transform);
            }

            LaneEnemySpawner spawner = FindOrCreate<LaneEnemySpawner>("[LaneEnemySpawner]");

            GameManager gm = FindOrCreate<GameManager>("[GameManager]");
            if (gameCatalog != null)
            {
                gm.Catalog = gameCatalog;
            }
            gm.Player = player;
            gm.Weapons = weapons;
            gm.Spawner = spawner;
            gm.CameraRig = cameraRig;
            gm.ParallaxBg = parallaxBg;
            gm.EnsureCatalog();

            if (parallaxBg != null && gm.Catalog != null && gm.Catalog.stages != null && gm.Catalog.stages.Count > 0)
            {
                parallaxBg.ApplyTheme(gm.Catalog.stages[0]);
            }

            EnsureEventSystem();

            GameUIController ui = FindOrCreate<GameUIController>("[GameUI]");
            ui.Initialize(gm);
        }

        private void ConfigureDisplayOrientation()
        {
#if !UNITY_WEBGL && (UNITY_ANDROID || UNITY_IOS)
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
#endif
            Application.targetFrameRate = 60;
        }

        private CameraFollow2D EnsureMainCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                cam = FindObjectOfType<Camera>();
            }

            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            cam.orthographic = false;
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.14f, 0.28f, 1f);
            cam.transform.position = new Vector3(0f, -7.65f, -14.8f);
            cam.transform.rotation = Quaternion.Euler(CameraFollow2D.StandeeTiltX, 0f, 0f);

            if (FindObjectOfType<AudioListener>() == null)
            {
                cam.gameObject.AddComponent<AudioListener>();
            }

            CameraFollow2D follow = cam.GetComponent<CameraFollow2D>();
            if (follow == null)
            {
                follow = cam.gameObject.AddComponent<CameraFollow2D>();
            }

            return follow;
        }

        private void EnsureEventSystem()
        {
            EventSystem es = FindObjectOfType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("[EventSystem]");
                es = esGo.AddComponent<EventSystem>();
            }

            if (es.GetComponent<StandaloneInputModule>() == null && es.GetComponent<BaseInputModule>() == null)
            {
                es.gameObject.AddComponent<StandaloneInputModule>();
            }
        }

        private static T FindOrCreate<T>(string objectName) where T : Component
        {
            T existing = FindObjectOfType<T>();
            if (existing != null)
            {
                return existing;
            }

            GameObject go = new GameObject(objectName);
            return go.AddComponent<T>();
        }
    }
}
