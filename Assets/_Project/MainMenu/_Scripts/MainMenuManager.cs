using UnityEngine;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Iterations.Core;
using KajoGames.CopyPaste.Analytics.Helpers;

namespace Iterations.UI
{
    /// <summary>
    /// Attach to your Main Menu Canvas.
    /// Handles single-player menu navigation.
    /// Wire the UI elements in the Inspector.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private GameObject soloPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private GameObject levelDetailsPanel;
        [SerializeField] private LevelDetailsLeaderboardUI levelDetailsLeaderboardUI;
        private GameObject[] _allPanels;
        private Selectable _lastSelectedLevelButton;
        private void Awake()
        {
            _allPanels = new GameObject[]
            {
                mainPanel,
                creditsPanel,
                soloPanel,
                settingsPanel,
                controlsPanel,
                levelDetailsPanel
            };
            ShowPanel(mainPanel);
        }
        // ─── Panel Navigation ──────────────────────────────────────────────────
        public void OnCreditsPressed() => ShowPanel(creditsPanel);
        public void OnSoloPressed() => ShowPanel(soloPanel);
        public void OnSettingsPressed() => ShowPanel(settingsPanel);
        public void OnControlsPressed() => ShowPanel(controlsPanel);
        public void OnBackPressed() => ShowPanel(mainPanel);

        public void OpenLevelDetails(
            string levelSceneName,
            string customDisplayTitle = null,
            Selectable sourceButton = null)
        {
            if (string.IsNullOrWhiteSpace(levelSceneName))
            {
                return;
            }

            _lastSelectedLevelButton = sourceButton;

            if (levelDetailsLeaderboardUI == null && levelDetailsPanel != null)
            {
                levelDetailsLeaderboardUI = levelDetailsPanel.GetComponentInChildren<LevelDetailsLeaderboardUI>(true);
            }

            if (levelDetailsPanel == null || levelDetailsLeaderboardUI == null)
            {
                Debug.LogWarning("[MainMenuManager] Level Details panel is not wired; loading level directly.");
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.LoadLevelFromMenu(levelSceneName);
                }

                return;
            }

            ShowPanel(levelDetailsPanel);
            levelDetailsLeaderboardUI.OpenForLevel(levelSceneName, customDisplayTitle);
        }

        public void OnLevelDetailsBackPressed()
        {
            if (levelDetailsLeaderboardUI != null)
            {
                levelDetailsLeaderboardUI.Close();
            }

            ShowPanel(soloPanel);

            if (_lastSelectedLevelButton != null &&
                _lastSelectedLevelButton.gameObject.activeInHierarchy &&
                _lastSelectedLevelButton.IsInteractable() &&
                EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_lastSelectedLevelButton.gameObject);
            }
        }
        public void OnQuitPressed()
        {
            UIAnalytics.TrackButtonClicked("quit", "main_menu");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        public void LoadSceneByName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogWarning("No scene name set on this button.");
                return;
            }
            UIAnalytics.TrackButtonClicked($"load_scene_{sceneName}", "main_menu");
            UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
        }

        // ─── Helpers ───────────────────────────────────────────────────────────
        private void ShowPanel(GameObject panelToShow)
        {
            foreach (var panel in _allPanels)
            {
                if (panel == null) continue;
                panel.SetActive(panel == panelToShow);
            }

            if (panelToShow != null)
            {
                UIAnalytics.TrackPanelOpened(panelToShow.name);
            }
        }
    }
}
