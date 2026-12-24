using UnityEngine;

namespace Dustland.Core
{
    /// <summary>
    /// Centralized ScriptableObject holding global application, audio, scene, and platform defaults.
    /// </summary>
    [CreateAssetMenu(fileName = "GameSettings", menuName = "Dustland/Config/Game Settings")]
    public class GameSettingsSO : ScriptableObject
    {
        [Header("Scene Names")]
        public string introSceneName = "00_Intro";
        public string mainMenuSceneName = "01_MainMenu";
        public string level1SceneName = "02_Level1";
        public string level2SceneName = "03_Level2";
        public string level3SceneName = "04_Level3";
        public string gameplayPlaceholderSceneName = "02_GameplayPlaceholder";

        [Header("Audio Defaults")]
        [Range(0f, 1f)] public float defaultMasterVolume = 1.0f;
        [Range(0f, 1f)] public float defaultMusicVolume = 0.72f;
        [Range(0f, 1f)] public float defaultAmbienceVolume = 0.35f;
        [Range(0f, 1f)] public float defaultSfxVolume = 0.85f;
        public float musicFadeDuration = 1.25f;

        [Header("Audio Clips")]
        public AudioClip mainMenuMusic;
        public AudioClip level1Music;
        public AudioClip desertWindAmbience;

        [Header("Platform Performance Targets")]
        public int mobileTargetFps = 60;
        public int desktopTargetFps = 120;

        [Header("Localization")]
        public string fallbackLocaleCode = "fr";
    }
}
