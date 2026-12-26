using UnityEngine;
using UnityEngine.EventSystems;

namespace CartoonSurvivor
{
    /// <summary>
    /// Single-component runtime bootstrap assembling the 16:9 landscape side-scrolling cartoon survivor game.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Optional ScriptableObject Catalog (auto-generated in memory if empty)")]
        [SerializeField] private GameCatalog gameCatalog;

        [Header("Camera Settings")]
        [SerializeField] private float fieldOfView = 34f;

        private bool _bootstrapped;

        public GameCatalog Catalog { get => gameCatalog; set => gameCatalog = value; }

        private void Awake() => BootstrapGame();
        private void Start() { if (!_bootstrapped) BootstrapGame(); }

        public void BootstrapGame()
        {
            if (_bootstrapped) return;
            _bootstrapped = true;

#if !UNITY_WEBGL && (UNITY_ANDROID || UNITY_IOS)
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
#endif
            Application.targetFrameRate = 60;

            FindOrCreate<PoolManager>("[PoolManager]");
            FindOrCreate<SoundManager>("[SoundManager]");
            FindOrCreate<VfxManager>("[VfxManager]");

            CameraFollow2D cameraRig = EnsureMainCamera();
            UrbanParallaxBg parallaxBg = FindOrCreate<UrbanParallaxBg>("[UrbanParallaxBg]");

            SideScrollerPlayer player = FindOrCreate<SideScrollerPlayer>("[Player]");
            AutoWeaponSystem weapons = player.GetComponent<AutoWeaponSystem>() ?? player.gameObject.AddComponent<AutoWeaponSystem>();
            if (cameraRig != null) cameraRig.SetTarget(player.transform);

            LaneEnemySpawner spawner = FindOrCreate<LaneEnemySpawner>("[LaneEnemySpawner]");
            GameManager gm = FindOrCreate<GameManager>("[GameManager]");
            if (gameCatalog != null) gm.Catalog = gameCatalog;
            gm.Player = player;
            gm.Weapons = weapons;
            gm.Spawner = spawner;
            gm.CameraRig = cameraRig;
            gm.ParallaxBg = parallaxBg;
            gm.EnsureCatalog();

            if (parallaxBg != null && gm.Catalog != null && gm.Catalog.stages != null && gm.Catalog.stages.Count > 0)
                parallaxBg.ApplyTheme(gm.Catalog.stages[0]);

            EventSystem es = FindOrCreate<EventSystem>("[EventSystem]");
            if (es.GetComponent<StandaloneInputModule>() == null && es.GetComponent<BaseInputModule>() == null)
                es.gameObject.AddComponent<StandaloneInputModule>();

            FindOrCreate<GameUIController>("[GameUI]").Initialize(gm);
        }

        private CameraFollow2D EnsureMainCamera()
        {
            Camera cam = Camera.main ?? FindObjectOfType<Camera>();
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.orthographic = false;
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.14f, 0.28f, 1f);
            cam.transform.SetPositionAndRotation(new Vector3(0f, -7.65f, -14.8f), Quaternion.Euler(CameraFollow2D.StandeeTiltX, 0f, 0f));

            if (FindObjectOfType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            return cam.GetComponent<CameraFollow2D>() ?? cam.gameObject.AddComponent<CameraFollow2D>();
        }

        private static T FindOrCreate<T>(string name) where T : Component =>
            FindObjectOfType<T>() ?? new GameObject(name).AddComponent<T>();
    }
}
