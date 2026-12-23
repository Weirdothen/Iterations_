using System.Collections;
using Iterations.Events;
using KajoGames.CopyPaste.Analytics.Helpers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace Iterations.Core
{
    public class GameManager : MonoBehaviour
    {
        private const string RETRIES_KEY_PREFIX = "Retries_";

        [Header("Events - Raised by this manager")]
        [FormerlySerializedAs("onLevelTimerStopRequested")]
        [SerializeField] private IntEventChannelSO _levelTimerStopRequestedChannel;
        [FormerlySerializedAs("onAllLevelsComplete")]
        [SerializeField] private VoidEventChannelSO _allLevelsCompletedChannel;
        [FormerlySerializedAs("onLevelWonWithRetries")]
        [SerializeField] private IntEventChannelSO _levelWonWithRetriesChannel;

        [Header("Events - Listened to by this manager")]
        [FormerlySerializedAs("onPauseRequested")]
        [SerializeField] private VoidEventChannelSO _pauseRequestedChannel;
        [FormerlySerializedAs("onResumeRequested")]
        [SerializeField] private VoidEventChannelSO _resumeRequestedChannel;
        [FormerlySerializedAs("onWinTriggered")]
        [SerializeField] private VoidEventChannelSO _winTriggeredChannel;
        [FormerlySerializedAs("onLoseTriggered")]
        [SerializeField] private VoidEventChannelSO _loseTriggeredChannel;
        [Tooltip("Raised by the restart key and every Restart button.")]
        [SerializeField] private VoidEventChannelSO _restartRequestedChannel;

        [Header("Level Flow")]
        [FormerlySerializedAs("loseRestartDelay")]
        [SerializeField] private float _loseRestartDelay = 4f;
        [FormerlySerializedAs("mainMenuSceneName")]
        [SerializeField] private string _mainMenuSceneName = "MainMenuScene";

        [Header("Tutorial")]
        [FormerlySerializedAs("tutorialSceneName")]
        [SerializeField] private string _tutorialSceneName = "TutorialScene";

        private string _nextLevelSceneName;
        private Coroutine _restartRoutine;
        private bool _isLevelAdvancePending;
        private bool _isSameLevelReload;
        private bool _isRestartPending;

        public static GameManager Instance { get; private set; }

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public int CurrentLevelRetries { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            if (_pauseRequestedChannel != null)
            {
                _pauseRequestedChannel.OnEventRaised += OnPauseRequested;
            }

            if (_resumeRequestedChannel != null)
            {
                _resumeRequestedChannel.OnEventRaised += OnResumeRequested;
            }

            if (_winTriggeredChannel != null)
            {
                _winTriggeredChannel.OnEventRaised += OnWinTriggered;
            }

            if (_loseTriggeredChannel != null)
            {
                _loseTriggeredChannel.OnEventRaised += OnLoseTriggered;
            }

            if (_restartRequestedChannel != null)
            {
                _restartRequestedChannel.OnEventRaised += OnRestartRequested;
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            if (_pauseRequestedChannel != null)
            {
                _pauseRequestedChannel.OnEventRaised -= OnPauseRequested;
            }

            if (_resumeRequestedChannel != null)
            {
                _resumeRequestedChannel.OnEventRaised -= OnResumeRequested;
            }

            if (_winTriggeredChannel != null)
            {
                _winTriggeredChannel.OnEventRaised -= OnWinTriggered;
            }

            if (_loseTriggeredChannel != null)
            {
                _loseTriggeredChannel.OnEventRaised -= OnLoseTriggered;
            }

            if (_restartRequestedChannel != null)
            {
                _restartRequestedChannel.OnEventRaised -= OnRestartRequested;
            }

            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        public void AdvanceAfterWin()
        {
            if (!_isLevelAdvancePending)
            {
                return;
            }

            _isLevelAdvancePending = false;

            if (string.IsNullOrEmpty(_nextLevelSceneName))
            {
                ScoreManager scoreManager = ScoreManager.Instance;
                float totalTime = 0f;

                if (scoreManager != null)
                {
                    totalTime = scoreManager.HasCompletedAllLevels()
                        ? scoreManager.GetOverallScore()
                        : scoreManager.TotalSuccessfulRunTime;
                }

                ProgressionAnalytics.TrackAllLevelsCompleted(CurrentLevelRetries, totalTime);

                if (_allLevelsCompletedChannel != null)
                {
                    _allLevelsCompletedChannel.RaiseEvent();
                }

                return;
            }

            SceneTransitioner.LoadScene(_nextLevelSceneName);
        }

        public void OnQuitPressed()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void RestartLevel()
        {
            // NOTE(Mohamed): The scene fades out before it reloads, so a second request in that window
            // (key mashing, button + key) must be ignored or it would count an extra retry.
            if (_isRestartPending)
            {
                return;
            }

            _isRestartPending = true;
            TrackRetry();

            string sceneName = SceneManager.GetActiveScene().name;

            if (CurrentState == GameState.Won)
            {
                // NOTE(Mohamed): The level is already won, so replaying it starts a fresh retry count.
                CurrentLevelRetries = 0;
            }
            else
            {
                CurrentLevelRetries++;
                SaveRetries(sceneName, CurrentLevelRetries);
            }

            _isSameLevelReload = true;
            SceneTransitioner.LoadScene(sceneName);
        }

        public void SetNextLevel(string sceneName)
        {
            _nextLevelSceneName = sceneName;
        }

        public void ReturnToMainMenu()
        {
            SceneTransitioner.LoadScene(_mainMenuSceneName);
        }

        public void LoadLevelFromMenu(string sceneName)
        {
            SceneTransitioner.LoadScene(sceneName);
        }

        [ContextMenu("Clear All PlayerPrefs")]
        public void ClearAllPrefs()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("PlayerPrefs cleared.");
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CurrentState = scene.name == _mainMenuSceneName ? GameState.MainMenu : GameState.Playing;

            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (_restartRoutine != null)
            {
                StopCoroutine(_restartRoutine);
            }

            _restartRoutine = null;
            _isLevelAdvancePending = false;
            _isRestartPending = false;

            if (IsRetriesTracked(scene.name))
            {
                CurrentLevelRetries = LoadRetries(scene.name);
            }
            else if (!_isSameLevelReload)
            {
                CurrentLevelRetries = 0;
            }

            _isSameLevelReload = false;

            if (scene.name != _tutorialSceneName)
            {
                ProgressionAnalytics.TrackLevelStarted(scene.name, CurrentLevelRetries + 1);
            }
        }

        private void OnPauseRequested()
        {
            // Pausing (e.g. via Esc) is disabled entirely while in the tutorial scene.
            if (SceneManager.GetActiveScene().name == _tutorialSceneName)
            {
                return;
            }

            if (CurrentState != GameState.Playing)
            {
                return;
            }

            CurrentState = GameState.Paused;
            Time.timeScale = 0f;
        }

        private void OnResumeRequested()
        {
            if (CurrentState != GameState.Paused)
            {
                return;
            }

            CurrentState = GameState.Playing;
            Time.timeScale = 1f;
        }

        private async void OnWinTriggered()
        {
            if (CurrentState != GameState.Playing)
            {
                return;
            }

            CurrentState = GameState.Won;
            Time.timeScale = 0f;

            // 1. Stop timer & persist new best scores synchronously via event channel
            //    before analytics or online leaderboard submission reads ScoreManager.
            if (_levelTimerStopRequestedChannel != null)
            {
                _levelTimerStopRequestedChannel.RaiseEvent(CurrentLevelRetries);
            }
            else if (ScoreManager.Instance != null)
            {
                Debug.LogWarning(
                    "[GameManager] _levelTimerStopRequestedChannel is not assigned; " +
                    "falling back to ScoreManager.Instance.",
                    this);
                ScoreManager.Instance.StopLevelTimer(CurrentLevelRetries);
            }

            string currentSceneName = SceneManager.GetActiveScene().name;
            bool isTutorial = currentSceneName == _tutorialSceneName;

            // 2. The level is won, so its saved retry counter starts again from zero.
            //    Done before any await so closing the app during submission cannot skip it.
            ResetRetries(currentSceneName);

            // 3. Track completion analytics with the freshly stopped LastLevelTime.
            if (!isTutorial)
            {
                float completionTime = ScoreManager.Instance != null ? ScoreManager.Instance.LastLevelTime : 0f;
                ProgressionAnalytics.TrackLevelCompleted(currentSceneName, completionTime, CurrentLevelRetries);
            }

            // 4. Submit freshly saved best scores to UGS Leaderboards and populate RankUpdateInfo
            //    BEFORE opening the Win UI so LeaderboardUI immediately loads the updated rank.
            if (!isTutorial && OnlineLeaderboardManager.Instance != null)
            {
                await OnlineLeaderboardManager.Instance.SubmitCurrentLevelScore();
                await OnlineLeaderboardManager.Instance.SubmitOverallScoreVersionTwo();
            }

            if (this == null || CurrentState != GameState.Won)
            {
                return;
            }

            // 5. Unlock next level.
            if (!string.IsNullOrEmpty(_nextLevelSceneName))
            {
                PlayerPrefs.SetInt(_nextLevelSceneName, 1);
                PlayerPrefs.Save();
            }

            _isLevelAdvancePending = true;

            // 6. Notify UIManager to display the Win Panel (HighScoreCelebrationUI consumes buffered score
            //    & LeaderboardUI fetches updated UGS leaderboard + plays Rank-Up animation).
            if (_levelWonWithRetriesChannel != null)
            {
                _levelWonWithRetriesChannel.RaiseEvent(CurrentLevelRetries);
            }
            else
            {
                Debug.LogError("[GameManager] _levelWonWithRetriesChannel is not assigned.", this);
            }
        }

        private void OnLoseTriggered()
        {
            if (CurrentState != GameState.Playing)
            {
                return;
            }

            CurrentState = GameState.Lost;

            string activeScene = SceneManager.GetActiveScene().name;
            float currentTime = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentTime : 0f;
            ProgressionAnalytics.TrackLevelFailed(activeScene, "level_lost", currentTime, CurrentLevelRetries);

            // NOTE(Mohamed): Persist the lost attempt now, so leaving or closing the game during the
            // restart delay still counts it. RestartLevel saves the same value again, so it is not doubled.
            SaveRetries(activeScene, CurrentLevelRetries + 1);

            if (_restartRoutine != null)
            {
                return;
            }

            _restartRoutine = StartCoroutine(RestartAfterDelay());
        }

        private IEnumerator RestartAfterDelay()
        {
            yield return new WaitForSeconds(_loseRestartDelay);
            RestartLevel();
        }

        private void OnRestartRequested()
        {
            if (CurrentState == GameState.MainMenu)
            {
                return;
            }

            RestartLevel();
        }

        private void TrackRetry()
        {
            if (_restartRoutine != null)
            {
                StopCoroutine(_restartRoutine);
                _restartRoutine = null;
            }

            string sceneName = SceneManager.GetActiveScene().name;

            if (sceneName != _tutorialSceneName)
            {
                GameplayAnalytics.TrackLevelRestart(sceneName, CurrentLevelRetries + 1);
            }
        }

        private bool IsRetriesTracked(string sceneName)
        {
            return sceneName != _mainMenuSceneName && sceneName != _tutorialSceneName;
        }

        private string GetRetriesKey(string sceneName)
        {
            return RETRIES_KEY_PREFIX + sceneName;
        }

        private int LoadRetries(string sceneName)
        {
            return PlayerPrefs.GetInt(GetRetriesKey(sceneName), 0);
        }

        private void SaveRetries(string sceneName, int retries)
        {
            if (!IsRetriesTracked(sceneName))
            {
                return;
            }

            PlayerPrefs.SetInt(GetRetriesKey(sceneName), retries);
            PlayerPrefs.Save();
        }

        private void ResetRetries(string sceneName)
        {
            if (!IsRetriesTracked(sceneName))
            {
                return;
            }

            PlayerPrefs.DeleteKey(GetRetriesKey(sceneName));
            PlayerPrefs.Save();
        }
    }
}
