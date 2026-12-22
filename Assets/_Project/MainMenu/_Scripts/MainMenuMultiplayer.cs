using Unity.Netcode;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using Iterations.Core;
using KajoGames.CopyPaste.Analytics.Helpers;

namespace Iterations.UI
{
    /// <summary>
    /// TEMPORARY: Multiplayer Host/Join flows decoupled from MainMenuManager.
    /// Scheduled for deletion (archived in tag "multiplayer-archive").
    /// </summary>
    public class MainMenuMultiplayer : MonoBehaviour
    {
        [SerializeField] private GameObject multiplayerPanel;
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private TMP_Text multiplayerStatusText;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;

        private void Awake()
        {
            if (multiplayerPanel != null) multiplayerPanel.SetActive(false);
        }

        public async void StartAsHost()
        {
            UIAnalytics.TrackMultiplayerFlow("host_started");
            if (MultiplayerRelayManager.Instance == null)
            {
                Debug.LogError("[MainMenuMultiplayer] MultiplayerRelayManager not found in scene!");
                return;
            }
            SetBusy(true, "Creating session...");
            bool success = await MultiplayerRelayManager.Instance.CreateRelayAndHost();
            if (!success) SetBusy(false, "Failed to create session. Try again.");
        }

        public async void StartAsClient()
        {
            UIAnalytics.TrackMultiplayerFlow("join_started");
            if (MultiplayerRelayManager.Instance == null)
            {
                Debug.LogError("[MainMenuMultiplayer] MultiplayerRelayManager not found in scene!");
                return;
            }
            string code = joinCodeInput != null ? joinCodeInput.text : string.Empty;
            if (string.IsNullOrWhiteSpace(code))
            {
                SetBusy(false, "Please enter a Join Code.");
                return;
            }
            SetBusy(true, "Joining session...");
            bool success = await MultiplayerRelayManager.Instance.JoinRelayAndConnect(code);
            if (!success) SetBusy(false, "Could not join. Check the code and try again.");
        }

        private void SetBusy(bool busy, string statusMessage)
        {
            if (multiplayerStatusText != null) multiplayerStatusText.text = statusMessage;
            if (hostButton != null) hostButton.interactable = !busy;
            if (joinButton != null) joinButton.interactable = !busy;
        }
    }
}
