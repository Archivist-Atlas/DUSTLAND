using System.Collections;
using System.Text;
using Dustland.Core;
using Dustland.Localization;
using Dustland.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dustland.UI
{
    /// <summary>
    /// Controls the DUSTLAND Western Main Menu:
    /// - Starts "Dust and Steel.mp3" smoothly without restarting on panel transitions
    /// - Handles the 3 primary entries: Start Game, Resume Level (code modal), Credits
    /// - Provides live 6-language switching (EN, FR, DE, IT, ES, PT) without restart
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Primary Menu")]
        [SerializeField] private CanvasGroup mainMenuGroup;
        [SerializeField] private GameObject menuColumnObject;
        [SerializeField] private GameObject languageBarObject;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button resumeLevelButton;
        [SerializeField] private Button howToPlayButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;

        [Header("How To Play Modal")]
        [SerializeField] private GameObject howToPlayPanel;
        [SerializeField] private Button howToPlayCloseButton;

        [Header("Resume Level Modal (Provisional Phase 1)")]
        [SerializeField] private GameObject resumePanel;
        [SerializeField] private TMP_InputField levelCodeInput;
        [SerializeField] private TMP_Text resumeFeedbackText;
        [SerializeField] private Button resumeConfirmButton;
        [SerializeField] private Button resumeCloseButton;

        [Header("Credits Modal")]
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private TMP_Text creditsBodyText;
        [SerializeField] private Button creditsCloseButton;
        [SerializeField] private CreditsDataSO creditsData;

        [Header("GitHub Update Modal & Button")]
        [SerializeField] private Button checkUpdateButton;
        [SerializeField] private TMP_Text versionStatusText;
        [SerializeField] private GameObject updatePanel;
        [SerializeField] private TMP_Text updateTitleText;
        [SerializeField] private TMP_Text updateBodyText;
        [SerializeField] private Button updateDownloadButton;
        [SerializeField] private Button updateCloseButton;

        [Header("Language Bar")]
        [SerializeField] private Button[] languageButtons;
        [SerializeField] private string[] languageCodes = { "en", "fr", "de", "it", "es", "pt" };
        [SerializeField] private Image[] languageButtonBackgrounds;
        [SerializeField] private Color activeLangColor = new Color(1.0f, 0.78f, 0.40f, 1.0f);
        [SerializeField] private Color inactiveLangColor = new Color(0.62f, 0.56f, 0.48f, 0.88f);

        private void Awake()
        {
            if (startGameButton != null) startGameButton.onClick.AddListener(OnStartGameClicked);
            if (resumeLevelButton != null) resumeLevelButton.onClick.AddListener(OnResumeLevelClicked);
            if (howToPlayButton != null) howToPlayButton.onClick.AddListener(OnHowToPlayClicked);
            if (creditsButton != null) creditsButton.onClick.AddListener(OnCreditsClicked);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);

            if (resumeConfirmButton != null) resumeConfirmButton.onClick.AddListener(OnResumeConfirmClicked);
            if (resumeCloseButton != null) resumeCloseButton.onClick.AddListener(CloseAllModals);
            if (howToPlayCloseButton != null) howToPlayCloseButton.onClick.AddListener(CloseAllModals);
            if (creditsCloseButton != null) creditsCloseButton.onClick.AddListener(CloseAllModals);
            if (checkUpdateButton != null) checkUpdateButton.onClick.AddListener(OnCheckUpdateClicked);
            if (updateDownloadButton != null) updateDownloadButton.onClick.AddListener(OnUpdateDownloadClicked);
            if (updateCloseButton != null) updateCloseButton.onClick.AddListener(CloseAllModals);

            if (languageButtons != null)
            {
                for (int i = 0; i < languageButtons.Length && i < languageCodes.Length; i++)
                {
                    string code = languageCodes[i];
                    if (languageButtons[i] != null)
                    {
                        languageButtons[i].onClick.AddListener(() => OnLanguageSelected(code));
                    }
                }
            }
        }

        private void Start()
        {
            CloseAllModalsImmediate();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.Audio?.PlayMainMenuMusic();
                if (GameManager.Instance.Localization != null)
                {
                    GameManager.Instance.Localization.OnLocaleChanged += HandleLocaleChanged;
                }
                if (GameManager.Instance.Updater != null)
                {
                    GameManager.Instance.Updater.OnUpdateAvailable += HandleUpdateAvailable;
                    GameManager.Instance.Updater.OnToastMessage += HandleUpdateToast;
                    // Silent background check against GitHub Releases on Main Menu startup
                    GameManager.Instance.Updater.CheckForUpdates(userInitiated: false);
                }
            }
            if (versionStatusText != null)
            {
                versionStatusText.text = $"v{Application.version}";
            }
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += HandleUnityLocaleChanged;

            RefreshCreditsText();
            HighlightActiveLanguage();

            if (mainMenuGroup != null)
            {
                StartCoroutine(FadeCanvasGroup(mainMenuGroup, 0f, 1f, 0.65f));
            }
        }

        private void OnDestroy()
        {
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= HandleUnityLocaleChanged;
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.Localization != null)
                {
                    GameManager.Instance.Localization.OnLocaleChanged -= HandleLocaleChanged;
                }
                if (GameManager.Instance.Updater != null)
                {
                    GameManager.Instance.Updater.OnUpdateAvailable -= HandleUpdateAvailable;
                    GameManager.Instance.Updater.OnToastMessage -= HandleUpdateToast;
                }
            }
        }

        private void HandleUnityLocaleChanged(UnityEngine.Localization.Locale _)
        {
            HighlightActiveLanguage();
            RefreshCreditsText();
        }

        private void OnStartGameClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            GameManager.Instance?.NavigateToGameplayPlaceholder();
        }

        private void OnResumeLevelClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            CloseAllModalsImmediate();
            SetMainMenuControlsVisible(false);
            if (resumePanel != null) resumePanel.SetActive(true);
            if (levelCodeInput != null) levelCodeInput.text = string.Empty;
            if (resumeFeedbackText != null) resumeFeedbackText.text = string.Empty;
        }

        private void OnResumeConfirmClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            if (resumeFeedbackText == null) return;

            string code = levelCodeInput != null ? levelCodeInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(code))
            {
                resumeFeedbackText.text = GetLocalized("resume_empty_hint", "Veuillez saisir un code de niveau.");
                return;
            }

            if (GameManager.Instance != null &&
                GameManager.Instance.LevelCodeService != null &&
                GameManager.Instance.LevelCodeService.TryResolveLevelIndex(code, out int levelIdx))
            {
                if (GameManager.Instance.NavigateToLevel(levelIdx))
                {
                    resumeFeedbackText.color = new Color(0.68f, 0.96f, 0.56f, 1f);
                    resumeFeedbackText.text = $"Chargement du Niveau {levelIdx}...";
                    return;
                }
                resumeFeedbackText.color = new Color(0.98f, 0.84f, 0.48f, 1f);
                resumeFeedbackText.text = $"Code valide ! Le Niveau {levelIdx} sera bientôt disponible.";
                return;
            }

            resumeFeedbackText.color = new Color(1.0f, 0.42f, 0.32f, 1f);
            resumeFeedbackText.text = "Code invalide.";
        }

        private void OnHowToPlayClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            CloseAllModalsImmediate();
            SetMainMenuControlsVisible(false);
            if (howToPlayPanel != null) howToPlayPanel.SetActive(true);
        }

        private void OnCreditsClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            CloseAllModalsImmediate();
            SetMainMenuControlsVisible(false);
            RefreshCreditsText();
            if (creditsPanel != null) creditsPanel.SetActive(true);
        }

        private void OnQuitClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void CloseAllModals()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            CloseAllModalsImmediate();
        }

        private void OnCheckUpdateClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            GameManager.Instance?.Updater?.CheckForUpdates(userInitiated: true);
        }

        private void OnUpdateDownloadClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            GameManager.Instance?.Updater?.OpenUpdateDownload();
        }

        private void HandleUpdateAvailable(GitHubReleaseInfo info, bool _)
        {
            CloseAllModalsImmediate();
            SetMainMenuControlsVisible(false);
            if (updateTitleText != null)
            {
                updateTitleText.text = $"MISE À JOUR DISPONIBLE (v{info.VersionString})";
            }
            if (updateBodyText != null)
            {
                string sizeStr = info.ApkSizeBytes > 0 ? $" ({info.ApkSizeBytes / (1024f * 1024f):F1} Mo)" : "";
                string notes = string.IsNullOrWhiteSpace(info.ReleaseNotes)
                    ? "Une nouvelle version de DUSTLAND est prête à être installée."
                    : info.ReleaseNotes;
                updateBodyText.text = $"Version actuelle : v{Application.version}  →  <b>v{info.VersionString}</b>{sizeStr}\n\n{notes}";
            }
            if (updatePanel != null) updatePanel.SetActive(true);
        }

        private void HandleUpdateToast(string msg)
        {
            if (versionStatusText != null)
            {
                versionStatusText.text = msg;
            }
        }

        private void CloseAllModalsImmediate()
        {
            if (resumePanel != null) resumePanel.SetActive(false);
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
            if (creditsPanel != null) creditsPanel.SetActive(false);
            if (updatePanel != null) updatePanel.SetActive(false);
            SetMainMenuControlsVisible(true);
        }

        private void SetMainMenuControlsVisible(bool visible)
        {
            if (menuColumnObject != null) menuColumnObject.SetActive(visible);
            if (languageBarObject != null) languageBarObject.SetActive(visible);
        }

        private void OnLanguageSelected(string localeCode)
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            GameManager.Instance?.Localization?.SetLocale(localeCode, persist: true);
            HighlightActiveLanguage();
            RefreshCreditsText();
        }

        private void HandleLocaleChanged(string _)
        {
            HighlightActiveLanguage();
            RefreshCreditsText();
        }

        private void HighlightActiveLanguage()
        {
            if (languageButtonBackgrounds == null || languageCodes == null) return;
            string current = GameManager.Instance != null && GameManager.Instance.Localization != null
                ? GameManager.Instance.Localization.CurrentLocaleCode
                : "fr";

            for (int i = 0; i < languageButtonBackgrounds.Length && i < languageCodes.Length; i++)
            {
                if (languageButtonBackgrounds[i] == null) continue;
                bool isSelected = string.Equals(current, languageCodes[i], System.StringComparison.OrdinalIgnoreCase);
                languageButtonBackgrounds[i].color = isSelected ? activeLangColor : inactiveLangColor;
            }
        }

        private void RefreshCreditsText()
        {
            if (creditsBodyText == null) return;

            string tagline = GetLocalized(
                "credits_tagline",
                "Un jeu développé en vibe coding par LECOMTE Cyril."
            );

            var sb = new StringBuilder();
            sb.Append("<size=125%><color=#F8E6C2><b>").Append(tagline).Append("</b></color></size>");

            if (creditsData != null && creditsData.entries != null && creditsData.entries.Length > 0)
            {
                sb.Append("\n\n");
                for (int i = 0; i < creditsData.entries.Length; i++)
                {
                    CreditEntry entry = creditsData.entries[i];
                    string role = GetLocalized(entry.roleLocalizationKey, entry.defaultRoleLabel);
                    sb.Append("<color=#E8B96A><b>").Append(role.ToUpper()).Append("</b></color> — ");
                    sb.Append("<color=#F2E6D0>").Append(entry.names).Append("</color>");
                    if (i < creditsData.entries.Length - 1)
                    {
                        sb.Append("\n");
                    }
                }
            }
            creditsBodyText.text = sb.ToString();
        }

        private static string GetLocalized(string key, string fallback)
        {
            if (GameManager.Instance != null && GameManager.Instance.Localization != null)
            {
                string res = GameManager.Instance.Localization.GetString(key, LocalizationService.DefaultStringTable);
                if (!string.IsNullOrEmpty(res) && res != key) return res;
            }
            return fallback;
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
        {
            group.alpha = from;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.SmoothStep(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            group.alpha = to;
        }
    }
}
