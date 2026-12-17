using Unity.Netcode;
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
    /// Handles Host and Join flows via MultiplayerRelayManager.
    /// Wire the UI elements in the Inspector.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private GameObject soloPanel;
        [SerializeField] private GameObject multiplayerPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private GameObject levelDetailsPanel;
        [SerializeField] private LevelDetailsLeaderboardUI levelDetailsLeaderboardUI;
        [Header("Multiplayer UI")]
        [Tooltip("The input field where the player types a Join Code.")]
        [SerializeField] private TMP_InputField joinCodeInput;
        [Tooltip("A status label to show 'Connecting...', errors, etc.")]
        [SerializeField] private TMP_Text multiplayerStatusText;
        [Tooltip("Disable Host/Join buttons while a connection is in progress.")]
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        private GameObject[] _allPanels;
        private Selectable _lastSelectedLevelButton;
        private void Awake()
        {
            _allPanels = new GameObject[]
            {
                mainPanel,
                creditsPanel,
                soloPanel,
                multiplayerPanel,
                settingsPanel,
                controlsPanel,
                levelDetailsPanel
            };
            ShowPanel(mainPanel);
        }
        // ─── Panel Navigation ──────────────────────────────────────────────────
        public void OnCreditsPressed() => ShowPanel(creditsPanel);
        public void OnSoloPressed() => ShowPanel(soloPanel);
        public void OnMultiplayerPressed() => ShowPanel(multiplayerPanel);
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

        // ─── Multiplayer Flows ─────────────────────────────────────────────────
        /// <summary>Called by the "Host" button.</summary>
        public async void StartAsHost()
        {
            UIAnalytics.TrackMultiplayerFlow("host_started");
            if (MultiplayerRelayManager.Instance == null)
            {
                Debug.LogError("[MainMenu] MultiplayerRelayManager not found in scene!");
                return;
            }
            SetMultiplayerUIBusy(true, "Creating session...");
            bool success = await MultiplayerRelayManager.Instance.CreateRelayAndHost();
            if (!success)
            {
                SetMultiplayerUIBusy(false, "Failed to create session. Try again.");
            }
            // On success the scene transitions away, so we don't need to reset UI.
        }
        /// <summary>Called by the "Join" button.</summary>
        public async void StartAsClient()
        {
            UIAnalytics.TrackMultiplayerFlow("join_started");
            if (MultiplayerRelayManager.Instance == null)
            {
                Debug.LogError("[MainMenu] MultiplayerRelayManager not found in scene!");
                return;
            }
            string code = joinCodeInput != null ? joinCodeInput.text : string.Empty;
            if (string.IsNullOrWhiteSpace(code))
            {
                SetMultiplayerUIBusy(false, "Please enter a Join Code.");
                return;
            }
            SetMultiplayerUIBusy(true, "Joining session...");
            bool success = await MultiplayerRelayManager.Instance.JoinRelayAndConnect(code);
            if (!success)
            {
                // The RelayManager also sets ConnectionFailedData so the popup fires
                SetMultiplayerUIBusy(false, "Could not join. Check the code and try again.");
            }
        }
        // ─── Helpers ───────────────────────────────────────────────────────────
        private void SetMultiplayerUIBusy(bool busy, string statusMessage)
        {
            if (multiplayerStatusText != null) multiplayerStatusText.text = statusMessage;
            if (hostButton != null) hostButton.interactable = !busy;
            if (joinButton != null) joinButton.interactable = !busy;
        }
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
