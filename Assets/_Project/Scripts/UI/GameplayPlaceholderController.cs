using Dustland.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace Dustland.UI
{
    /// <summary>
    /// Phase 1 navigation verification screen reached from "Démarrer une partie".
    /// Confirms scene routing while keeping gameplay development cleanly deferred to Phase 2.
    /// </summary>
    public class GameplayPlaceholderController : MonoBehaviour
    {
        [SerializeField] private Button backToMenuButton;

        private void Awake()
        {
            if (backToMenuButton != null)
            {
                backToMenuButton.onClick.AddListener(OnBackToMenuClicked);
            }
        }

        private void OnBackToMenuClicked()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            GameManager.Instance?.NavigateToMainMenu();
        }
    }
}
