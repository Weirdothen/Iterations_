using System;
using Iterations.Core;
using KajoGames.CopyPaste.Analytics.Helpers;
using LightSide;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Iterations.UI
{
    public class LevelDetailsLeaderboardUI : MonoBehaviour
    {
        private const string DEFAULT_TITLE_FORMAT = "المرحلة {0}";
        private const string LEVEL_PREFIX = "Level_";

        [Header("Panel & Header")]
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private UniText _levelTitleText;
        [SerializeField] private TMP_Text _fallbackLevelTitleText;
        [SerializeField] private string _levelTitleFormat = DEFAULT_TITLE_FORMAT;

        [Header("Leaderboard")]
        [SerializeField] private LeaderboardUI _leaderboardUI;

        [Header("Actions")]
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _backButton;
        [SerializeField] private MainMenuManager _mainMenuManager;

        private string _selectedLevelSceneName;
        private bool _isLaunchingLevel;

        public string SelectedLevelSceneName => _selectedLevelSceneName;
        public LeaderboardUI LeaderboardUI => _leaderboardUI;

        private void Awake()
        {
            if (_panelRoot == null)
            {
                _panelRoot = gameObject;
            }

            if (_leaderboardUI != null)
            {
                _leaderboardUI.SetLoadOnEnable(false);
            }
        }

        private void OnEnable()
        {
            _isLaunchingLevel = false;

            if (_playButton != null)
            {
                _playButton.interactable = !string.IsNullOrEmpty(_selectedLevelSceneName);
                _playButton.onClick.AddListener(OnPlayButtonClicked);
            }

            if (_backButton != null)
            {
                _backButton.interactable = true;
                _backButton.onClick.AddListener(OnBackButtonClicked);
            }
        }

        private void OnDisable()
        {
            if (_playButton != null)
            {
                _playButton.onClick.RemoveListener(OnPlayButtonClicked);
            }

            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(OnBackButtonClicked);
            }

            _isLaunchingLevel = false;
        }

        /// <summary>
        /// Opens the level details view for the selected level and requests its leaderboard.
        /// </summary>
        public void OpenForLevel(string levelSceneName, string customDisplayTitle = null)
        {
            if (string.IsNullOrWhiteSpace(levelSceneName))
            {
                Debug.LogWarning("[LevelDetailsLeaderboardUI] OpenForLevel called with empty levelSceneName.");
                return;
            }

            _selectedLevelSceneName = levelSceneName;
            _isLaunchingLevel = false;

            UpdateHeader(levelSceneName, customDisplayTitle);

            GameObject root = _panelRoot != null ? _panelRoot : gameObject;
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            if (_playButton != null)
            {
                _playButton.interactable = true;
            }

            if (_backButton != null)
            {
                _backButton.interactable = true;
            }

            if (_leaderboardUI != null)
            {
                _leaderboardUI.SetLoadOnEnable(false);
                _leaderboardUI.ShowLevelLeaderboard(levelSceneName);
            }
        }

        /// <summary>
        /// Closes the level details page and cancels any in-flight leaderboard request.
        /// </summary>
        public void Close()
        {
            _isLaunchingLevel = false;

            if (_leaderboardUI != null)
            {
                _leaderboardUI.ClearAndReset();
            }

            GameObject root = _panelRoot != null ? _panelRoot : gameObject;
            if (root.activeSelf)
            {
                root.SetActive(false);
            }
        }

        public void OnPlayButtonClicked()
        {
            if (_isLaunchingLevel || string.IsNullOrWhiteSpace(_selectedLevelSceneName))
            {
                return;
            }

            _isLaunchingLevel = true;

            if (_playButton != null)
            {
                _playButton.interactable = false;
            }

            if (_leaderboardUI != null)
            {
                _leaderboardUI.ClearAndReset();
            }

            UIAnalytics.TrackButtonClicked($"play_from_preview_{_selectedLevelSceneName}", "level_details");

            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadLevelFromMenu(_selectedLevelSceneName);
            }
            else
            {
                SceneTransitioner.LoadScene(_selectedLevelSceneName);
            }
        }

        public void OnBackButtonClicked()
        {
            if (_isLaunchingLevel)
            {
                return;
            }

            if (_leaderboardUI != null)
            {
                _leaderboardUI.ClearAndReset();
            }

            UIAnalytics.TrackButtonClicked("back", "level_details");

            if (_mainMenuManager != null)
            {
                _mainMenuManager.OnLevelDetailsBackPressed();
            }
            else
            {
                Close();
            }
        }

        public static string FormatLevelDisplayTitle(
            string levelSceneName,
            string titleFormat = DEFAULT_TITLE_FORMAT,
            string customDisplayTitle = null)
        {
            if (!string.IsNullOrWhiteSpace(customDisplayTitle))
            {
                return customDisplayTitle;
            }

            if (string.IsNullOrWhiteSpace(levelSceneName))
            {
                return string.Empty;
            }

            string effectiveFormat = string.IsNullOrWhiteSpace(titleFormat) ? DEFAULT_TITLE_FORMAT : titleFormat;

            if (levelSceneName.StartsWith(LEVEL_PREFIX, StringComparison.OrdinalIgnoreCase))
            {
                string levelIdentifier = levelSceneName.Substring(LEVEL_PREFIX.Length).Trim('_');
                if (!string.IsNullOrEmpty(levelIdentifier))
                {
                    return string.Format(effectiveFormat, levelIdentifier);
                }
            }

            return levelSceneName;
        }

        private void UpdateHeader(string levelSceneName, string customDisplayTitle)
        {
            string formattedTitle = FormatLevelDisplayTitle(levelSceneName, _levelTitleFormat, customDisplayTitle);

            if (_levelTitleText != null)
            {
                _levelTitleText.Text = formattedTitle;
            }

            if (_fallbackLevelTitleText != null)
            {
                _fallbackLevelTitleText.text = formattedTitle;
            }
        }
    }
}
