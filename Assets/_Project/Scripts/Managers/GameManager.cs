using Dustland.Audio;
using Dustland.Core;
using Dustland.Input;
using Dustland.Localization;
using Dustland.SaveSystem;
using UnityEngine;

namespace Dustland.Managers
{
    /// <summary>
    /// Persistent root service locator & lifecycle coordinator for DUSTLAND.
    /// Survives scene transitions via DontDestroyOnLoad and exposes modular services.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Configuration")]
        [SerializeField] private GameSettingsSO gameSettings;

        public GameSettingsSO SettingsConfig => gameSettings;
        public SettingsManager Settings { get; private set; }
        public AudioManager Audio { get; private set; }
        public SceneLoader Scenes { get; private set; }
        public LocalizationService Localization { get; private set; }
        public InputService Input { get; private set; }
        public ISaveService SaveService { get; private set; }
        public ILevelCodeService LevelCodeService { get; private set; }
        public GitHubUpdateManager Updater { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (gameSettings == null)
            {
                gameSettings = Resources.Load<GameSettingsSO>("GameSettings");
            }

            PlatformService.ApplyPlatformDefaults(gameSettings);
            InitializeServices();
        }

        private void InitializeServices()
        {
            Settings = GetOrCreateChildService<SettingsManager>("SettingsManager");
            Settings.Initialize(gameSettings);

            Scenes = GetOrCreateChildService<SceneLoader>("SceneLoader");

            Audio = GetOrCreateChildService<AudioManager>("AudioManager");
            Audio.Initialize(Settings, gameSettings);

            Localization = GetOrCreateChildService<LocalizationService>("LocalizationService");
            Localization.Initialize(gameSettings != null ? gameSettings.fallbackLocaleCode : "fr");

            Input = GetOrCreateChildService<InputService>("InputService");
            Input.Initialize();

            SaveService = new LocalSaveService();
            LevelCodeService = new DustlandLevelCodeService();
            Updater = GetOrCreateChildService<GitHubUpdateManager>("GitHubUpdateManager");
        }

        private T GetOrCreateChildService<T>(string childName) where T : Component
        {
            T existing = GetComponentInChildren<T>();
            if (existing != null) return existing;

            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        public void NavigateToMainMenu()
        {
            Audio?.StopMusic(0.35f);
            string target = gameSettings != null ? gameSettings.mainMenuSceneName : "01_MainMenu";
            Scenes.LoadSceneSmooth(target, 0.5f);
        }

        public void NavigateToLevel1()
        {
            // Stop menu music immediately as requested when starting a game
            Audio?.StopMusic(0.30f);
            string target = gameSettings != null && !string.IsNullOrEmpty(gameSettings.level1SceneName)
                ? gameSettings.level1SceneName
                : "02_Level1";
            Scenes.LoadSceneSmooth(target, 0.45f);
        }

        public void NavigateToLevel2()
        {
            Audio?.StopMusic(0.30f);
            string target = gameSettings != null && !string.IsNullOrEmpty(gameSettings.level2SceneName)
                ? gameSettings.level2SceneName
                : "03_Level2";
            Scenes.LoadSceneSmooth(target, 0.45f);
        }

        public void NavigateToLevel3()
        {
            Audio?.StopMusic(0.30f);
            string target = gameSettings != null && !string.IsNullOrEmpty(gameSettings.level3SceneName)
                ? gameSettings.level3SceneName
                : "04_Level3";
            Scenes.LoadSceneSmooth(target, 0.45f);
        }

        public bool NavigateToLevel(int levelIndex)
        {
            if (levelIndex == 1)
            {
                NavigateToLevel1();
                return true;
            }
            if (levelIndex == 2)
            {
                NavigateToLevel2();
                return true;
            }
            if (levelIndex == 3)
            {
                NavigateToLevel3();
                return true;
            }
            return false;
        }

        public void NavigateToGameplayPlaceholder()
        {
            NavigateToLevel1();
        }
    }
}
