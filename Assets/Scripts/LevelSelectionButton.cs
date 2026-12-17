using UnityEngine;
using UnityEngine.UI;
using Iterations.Core;

namespace Iterations.UI
{
    [RequireComponent(typeof(Button))]
    public class LevelSelectionButton : MonoBehaviour
    {
        [SerializeField] private string levelSceneName;
        [SerializeField] private bool isUnlockedByDefault = false;
        [SerializeField] private string levelDisplayName;
        [SerializeField] private bool openLeaderboardPreview = true;
        [SerializeField] private MainMenuManager mainMenuManager;

        private Button button;

        public string LevelSceneName => levelSceneName;

        private void Awake()
        {
            button = GetComponent<Button>();

            if (mainMenuManager == null)
            {
                mainMenuManager = FindFirstObjectByType<MainMenuManager>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            CheckUnlockStatus();

            if (button != null)
            {
                button.onClick.AddListener(OnLevelButtonClicked);
            }
        }

        private void OnDisable()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(OnLevelButtonClicked);
            }
        }

        public bool IsUnlocked()
        {
            if (isUnlockedByDefault)
            {
                return true;
            }

            if (string.IsNullOrEmpty(levelSceneName))
            {
                return false;
            }

            return PlayerPrefs.GetInt(levelSceneName, 0) == 1;
        }

        public void CheckUnlockStatus()
        {
            if (button == null)
            {
                button = GetComponent<Button>();
            }

            if (button != null)
            {
                button.interactable = IsUnlocked();
            }
        }

        private void OnLevelButtonClicked()
        {
            if (!IsUnlocked())
            {
                return;
            }

            bool hasLeaderboard = OnlineLeaderboardManager.Instance != null
                ? OnlineLeaderboardManager.Instance.HasLevelLeaderboard(levelSceneName)
                : (!string.IsNullOrEmpty(levelSceneName) && levelSceneName.StartsWith("Level_"));

            if (openLeaderboardPreview && hasLeaderboard)
            {
                if (mainMenuManager == null)
                {
                    mainMenuManager = FindFirstObjectByType<MainMenuManager>(FindObjectsInactive.Include);
                }

                if (mainMenuManager != null)
                {
                    mainMenuManager.OpenLevelDetails(levelSceneName, levelDisplayName, button);
                    return;
                }
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadLevelFromMenu(levelSceneName);
            }
            else
            {
                Debug.LogWarning("GameManager not found!");
            }
        }
    }
}