using System;
using Dustland.Core;
using UnityEngine;

namespace Dustland.Managers
{
    /// <summary>
    /// Persists and exposes user-configurable audio, graphics, language, and aim sensitivity preferences.
    /// </summary>
    public class SettingsManager : MonoBehaviour
    {
        private const string KeyMasterVol = "Dustland_MasterVol";
        private const string KeyMusicVol = "Dustland_MusicVol";
        private const string KeyAmbienceVol = "Dustland_AmbienceVol";
        private const string KeySfxVol = "Dustland_SfxVol";
        private const string KeyGyroSens = "Dustland_GyroSens";
        private const string KeyQualityTier = "Dustland_QualityTier";

        public float MasterVolume { get; private set; } = 1f;
        public float MusicVolume { get; private set; } = 0.72f;
        public float AmbienceVolume { get; private set; } = 0.35f;
        public float SfxVolume { get; private set; } = 0.85f;
        public float GyroSensitivity { get; private set; } = 1.2f;
        public int QualityTier { get; private set; }

        public event Action OnAudioSettingsChanged;

        public void Initialize(GameSettingsSO defaults)
        {
            MasterVolume = PlayerPrefs.GetFloat(KeyMasterVol, defaults != null ? defaults.defaultMasterVolume : 1f);
            MusicVolume = PlayerPrefs.GetFloat(KeyMusicVol, defaults != null ? defaults.defaultMusicVolume : 0.72f);
            AmbienceVolume = PlayerPrefs.GetFloat(KeyAmbienceVol, defaults != null ? defaults.defaultAmbienceVolume : 0.35f);
            SfxVolume = PlayerPrefs.GetFloat(KeySfxVol, defaults != null ? defaults.defaultSfxVolume : 0.85f);
            GyroSensitivity = PlayerPrefs.GetFloat(KeyGyroSens, 1.2f);

            int defaultQuality = PlatformService.IsMobile ? 0 : Mathf.Max(0, QualitySettings.names.Length - 1);
            QualityTier = PlayerPrefs.GetInt(KeyQualityTier, defaultQuality);
            ApplyQualityTier(QualityTier, false);
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyMasterVol, MasterVolume);
            PlayerPrefs.Save();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyMusicVol, MusicVolume);
            PlayerPrefs.Save();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetAmbienceVolume(float value)
        {
            AmbienceVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyAmbienceVol, AmbienceVolume);
            PlayerPrefs.Save();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeySfxVol, SfxVolume);
            PlayerPrefs.Save();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetGyroSensitivity(float value)
        {
            GyroSensitivity = Mathf.Clamp(value, 0.4f, 2.5f);
            PlayerPrefs.SetFloat(KeyGyroSens, GyroSensitivity);
            PlayerPrefs.Save();
        }

        public void ApplyQualityTier(int tierIndex, bool persist = true)
        {
            if (QualitySettings.names.Length == 0) return;
            QualityTier = Mathf.Clamp(tierIndex, 0, QualitySettings.names.Length - 1);
            QualitySettings.SetQualityLevel(QualityTier, true);
            if (persist)
            {
                PlayerPrefs.SetInt(KeyQualityTier, QualityTier);
                PlayerPrefs.Save();
            }
        }
    }
}
