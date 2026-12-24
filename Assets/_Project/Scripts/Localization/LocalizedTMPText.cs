using Dustland.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Dustland.Localization
{
    /// <summary>
    /// Attaches to any TMP_Text component to display a localized string from Unity Localization
    /// StringTables and refresh automatically whenever the active locale changes.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedTMPText : MonoBehaviour
    {
        [SerializeField] private string tableName = LocalizationService.DefaultStringTable;
        [SerializeField] private string entryKey;
        [SerializeField] private bool uppercase;

        private TMP_Text _text;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += HandleUnityLocaleChanged;
            if (GameManager.Instance != null && GameManager.Instance.Localization != null)
            {
                GameManager.Instance.Localization.OnLocaleChanged += HandleServiceLocaleChanged;
            }
            Refresh();
        }

        private void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= HandleUnityLocaleChanged;
            if (GameManager.Instance != null && GameManager.Instance.Localization != null)
            {
                GameManager.Instance.Localization.OnLocaleChanged -= HandleServiceLocaleChanged;
            }
        }

        public void SetKey(string newKey, string newTable = null)
        {
            entryKey = newKey;
            if (!string.IsNullOrEmpty(newTable))
            {
                tableName = newTable;
            }
            Refresh();
        }

        private void HandleUnityLocaleChanged(Locale _)
        {
            Refresh();
        }

        private void HandleServiceLocaleChanged(string _)
        {
            Refresh();
        }

        public void Refresh()
        {
            if (_text == null || string.IsNullOrEmpty(entryKey)) return;

            // Never trigger synchronous WaitForCompletion() on Android before Addressables/Localization finishes async init
            if (!LocalizationSettings.InitializationOperation.IsDone) return;

            string value = GameManager.Instance != null && GameManager.Instance.Localization != null
                ? GameManager.Instance.Localization.GetString(entryKey, tableName)
                : LocalizationSettings.StringDatabase.GetLocalizedString(tableName, entryKey);

            if (!string.IsNullOrEmpty(value) && !value.StartsWith("No translation found"))
            {
                _text.text = uppercase ? value.ToUpper() : value;
            }
        }
    }
}
