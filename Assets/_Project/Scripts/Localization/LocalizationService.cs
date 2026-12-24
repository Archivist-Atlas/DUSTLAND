using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Dustland.Localization
{
    /// <summary>
    /// Supported language list mirroring AR_gun exactly: EN, FR, DE, IT, ES, PT.
    /// </summary>
    public enum SupportedLanguage
    {
        English = 0,
        French = 1,
        German = 2,
        Italian = 3,
        Spanish = 4,
        Portuguese = 5
    }

    /// <summary>
    /// Wraps Unity Localization (LocalizationSettings + StringTables) to provide:
    /// - Automatic device language detection on first launch
    /// - Persistent user language selection
    /// - Live runtime language switching without restarting the app
    /// - Easy future expansion for dialogues, gameplay messages, and extra locales
    /// </summary>
    public class LocalizationService : MonoBehaviour
    {
        public const string DefaultStringTable = "UI_Strings";
        private const string PrefsLocaleKey = "Dustland_LocaleCode";

        public bool IsReady { get; private set; }
        public string CurrentLocaleCode { get; private set; } = "fr";

        public event Action<string> OnLocaleChanged;

        private string _fallbackCode = "fr";

        public static readonly string[] SupportedCodes = { "en", "fr", "de", "it", "es", "pt" };
        public static readonly Dictionary<string, string> NativeLabels = new Dictionary<string, string>
        {
            ["en"] = "English",
            ["fr"] = "Français",
            ["de"] = "Deutsch",
            ["it"] = "Italiano",
            ["es"] = "Español",
            ["pt"] = "Português"
        };

        public void Initialize(string fallbackCode = "en")
        {
            _fallbackCode = string.IsNullOrEmpty(fallbackCode) ? "en" : fallbackCode.ToLowerInvariant();
            CurrentLocaleCode = PlayerPrefs.HasKey(PrefsLocaleKey)
                ? PlayerPrefs.GetString(PrefsLocaleKey, _fallbackCode).ToLowerInvariant()
                : DetectDeviceLocaleCode();
            StartCoroutine(InitializeUnityLocalizationRoutine());
        }

        private IEnumerator InitializeUnityLocalizationRoutine()
        {
            AsyncOperationHandle<LocalizationSettings> initOp = LocalizationSettings.InitializationOperation;
            if (!initOp.IsDone)
            {
                yield return initOp;
            }

            string targetCode = PlayerPrefs.HasKey(PrefsLocaleKey)
                ? PlayerPrefs.GetString(PrefsLocaleKey, _fallbackCode)
                : DetectDeviceLocaleCode();

            ApplyLocaleInternal(targetCode, persist: false);
            IsReady = true;
            OnLocaleChanged?.Invoke(CurrentLocaleCode);
        }

        public static string DetectDeviceLocaleCode()
        {
            return Application.systemLanguage switch
            {
                SystemLanguage.French => "fr",
                SystemLanguage.German => "de",
                SystemLanguage.Italian => "it",
                SystemLanguage.Spanish => "es",
                SystemLanguage.Portuguese => "pt",
                _ => "en"
            };
        }

        public void SetLocale(string localeCode, bool persist = true)
        {
            if (string.IsNullOrEmpty(localeCode)) return;
            ApplyLocaleInternal(localeCode.ToLowerInvariant(), persist);
            OnLocaleChanged?.Invoke(CurrentLocaleCode);
        }

        private void ApplyLocaleInternal(string localeCode, bool persist)
        {
            Locale match = FindLocaleByCode(localeCode) ?? FindLocaleByCode(_fallbackCode);
            if (match != null)
            {
                LocalizationSettings.SelectedLocale = match;
                CurrentLocaleCode = match.Identifier.Code.ToLowerInvariant();
            }
            else
            {
                CurrentLocaleCode = localeCode;
            }

            if (persist)
            {
                PlayerPrefs.SetString(PrefsLocaleKey, CurrentLocaleCode);
                PlayerPrefs.Save();
            }
        }

        private static Locale FindLocaleByCode(string code)
        {
            if (LocalizationSettings.AvailableLocales == null) return null;
            List<Locale> locales = LocalizationSettings.AvailableLocales.Locales;
            for (int i = 0; i < locales.Count; i++)
            {
                string c = locales[i].Identifier.Code;
                if (string.Equals(c, code, StringComparison.OrdinalIgnoreCase) ||
                    c.StartsWith(code + "-", StringComparison.OrdinalIgnoreCase))
                {
                    return locales[i];
                }
            }
            return null;
        }

        public string GetString(string key, string tableName = DefaultStringTable)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (!IsReady && !LocalizationSettings.InitializationOperation.IsDone)
            {
                return key;
            }
            try
            {
                string localized = LocalizationSettings.StringDatabase.GetLocalizedString(tableName, key);
                if (!string.IsNullOrEmpty(localized) && !localized.StartsWith("No translation found"))
                {
                    return localized;
                }
            }
            catch
            {
                // Fallback safely if table is still initializing
            }
            return key;
        }
    }
}
