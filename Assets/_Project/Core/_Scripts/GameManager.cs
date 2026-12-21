using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using Iterations.Events;
using KajoGames.CopyPaste.Analytics.Helpers;

namespace Iterations.Core
{
    public enum GameState
    {
        MainMenu,
        Playing,
        Paused,
        Won,
        Lost
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Events - Raised by this manager")]
        [SerializeField] private IntEventChannelSO onLevelTimerStopRequested;
        [SerializeField] private VoidEventChannelSO onAllLevelsComplete;
        [SerializeField] private IntEventChannelSO onLevelWonWithRetries;

        [Header("Events - Listened to by this manager")]
        [SerializeField] private VoidEventChannelSO onPauseRequested;
        [SerializeField] private VoidEventChannelSO onResumeRequested;
        [SerializeField] private VoidEventChannelSO onWinTriggered;
        [SerializeField] private VoidEventChannelSO onLoseTriggered;

        [Header("Level Flow")]
        private string nextLevelSceneName;
        [SerializeField] private float loseRestartDelay = 4f;

        [SerializeField] private string mainMenuSceneName = "MainMenuScene";

        [Header("Tutorial")]
        [SerializeField] private string tutorialSceneName = "TutorialScene";


        [Header("Retries")]
        private const string RetriesKeyPrefix = "Retries_";

        public GameState CurrentState { get; private set; } = GameState.MainMenu;

        public int CurrentLevelRetries { get; private set; }
        public int BestRetriesForCurrentLevel { get; private set; }

        private Coroutine _restartRoutine;
        private bool _levelAdvancePending;

        private bool _isSameLevelReload;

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
            if (onPauseRequested != null) onPauseRequested.OnEventRaised += HandlePauseRequested;
            if (onResumeRequested != null) onResumeRequested.OnEventRaised += HandleResumeRequested;
            if (onWinTriggered != null) onWinTriggered.OnEventRaised += HandleWinTriggered;
            if (onLoseTriggered != null) onLoseTriggered.OnEventRaised += HandleLoseTriggered;

            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            if (onPauseRequested != null) onPauseRequested.OnEventRaised -= HandlePauseRequested;
            if (onResumeRequested != null) onResumeRequested.OnEventRaised -= HandleResumeRequested;
            if (onWinTriggered != null) onWinTriggered.OnEventRaised -= HandleWinTriggered;
            if (onLoseTriggered != null) onLoseTriggered.OnEventRaised -= HandleLoseTriggered;

            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CurrentState = scene.name == mainMenuSceneName ? GameState.MainMenu : GameState.Playing;

            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (_restartRoutine != null)
                StopCoroutine(_restartRoutine);
            _restartRoutine = null;

            _levelAdvancePending = false;

            if (_isSameLevelReload)
            {

            }
            else
            {
                CurrentLevelRetries = 0;
            }

            _isSameLevelReload = false;

            BestRetriesForCurrentLevel = GetSavedBestRetries(scene.name);

            if (LevelConfig.Instance != null && scene.name != tutorialSceneName)
                ProgressionAnalytics.TrackLevelStarted(scene.name, CurrentLevelRetries + 1);
        }

        private void HandlePauseRequested()
        {
            // Pausing (e.g. via Esc) is disabled entirely while in the
            // tutorial scene.
            if (SceneManager.GetActiveScene().name == tutorialSceneName)
                return;

            if (CurrentState != GameState.Playing) return;

            CurrentState = GameState.Paused;
            Time.timeScale = 0f;
        }

        private void HandleResumeRequested()
        {
            if (CurrentState != GameState.Paused) return;

            CurrentState = GameState.Playing;
            Time.timeScale = 1f;
        }

        private async void HandleWinTriggered()
        {
            if (CurrentState != GameState.Playing)
            {
                return;
            }

            CurrentState = GameState.Won;
            Time.timeScale = 0f;

            // 1. Stop timer & persist new best scores synchronously via event channel
            //    before analytics or online leaderboard submission reads ScoreManager.
            if (onLevelTimerStopRequested != null)
            {
                onLevelTimerStopRequested.RaiseEvent(CurrentLevelRetries);
            }
            else if (ScoreManager.Instance != null)
            {
                Debug.LogWarning("[GameManager] onLevelTimerStopRequested is not assigned; falling back to ScoreManager.Instance.", this);
                ScoreManager.Instance.StopLevelTimer(CurrentLevelRetries);
            }

            string currentSceneName = SceneManager.GetActiveScene().name;
            bool isTutorial = currentSceneName == tutorialSceneName;

            // 2. Track completion analytics with the freshly stopped LastLevelTime.
            if (!isTutorial)
            {
                float completionTime = ScoreManager.Instance != null ? ScoreManager.Instance.LastLevelTime : 0f;
                ProgressionAnalytics.TrackLevelCompleted(currentSceneName, completionTime, CurrentLevelRetries);
            }

            // 3. Submit freshly saved best scores to UGS Leaderboards and populate RankUpdateInfo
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

            // 4. Save level retries & unlock next level.
            SaveRetriesIfBest(currentSceneName, CurrentLevelRetries);

            if (!string.IsNullOrEmpty(nextLevelSceneName))
            {
                PlayerPrefs.SetInt(nextLevelSceneName, 1);
                PlayerPrefs.Save();
            }

            _levelAdvancePending = true;

            // 5. Notify UIManager to display the Win Panel (HighScoreCelebrationUI consumes buffered score
            //    & LeaderboardUI fetches updated UGS leaderboard + plays Rank-Up animation).
            if (onLevelWonWithRetries != null)
            {
                onLevelWonWithRetries.RaiseEvent(CurrentLevelRetries);
            }
            else
            {
                Debug.LogError("the onLevelWonWithRetries Event is Null", this);
            }
        }

        public void AdvanceAfterWin()
        {
            if (!_levelAdvancePending) return;
            _levelAdvancePending = false;

            if (string.IsNullOrEmpty(nextLevelSceneName))
            {
                float totalTime = ScoreManager.Instance != null && ScoreManager.Instance.HasCompletedAllLevels()
                    ? ScoreManager.Instance.GetOverallScore()
                    : (ScoreManager.Instance != null ? ScoreManager.Instance.TotalSuccessfulRunTime : 0f);
                ProgressionAnalytics.TrackAllLevelsCompleted(CurrentLevelRetries, totalTime);
                onAllLevelsComplete?.RaiseEvent();
                return;
            }

            SceneTransitioner.LoadScene(nextLevelSceneName);
        }

        public void OnQuitPressed()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleLoseTriggered()
        {
            if (CurrentState != GameState.Playing) return;

            CurrentState = GameState.Lost;

            string activeScene = SceneManager.GetActiveScene().name;
            ProgressionAnalytics.TrackLevelFailed(activeScene, "level_lost", ScoreManager.Instance != null ? ScoreManager.Instance.CurrentTime : 0f, CurrentLevelRetries);

            if (_restartRoutine != null) return;

            _restartRoutine = StartCoroutine(RestartAfterDelay());
        }

        private IEnumerator RestartAfterDelay()
        {
            yield return new WaitForSeconds(loseRestartDelay);
            RestartLevel();
        }

        private int GetSavedBestRetries(string sceneName)
        {
            string key = RetriesKeyPrefix + sceneName;
            return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : -1;
        }

        private void SaveRetriesIfBest(string sceneName, int retries)
        {
            string key = RetriesKeyPrefix + sceneName;

            if (!PlayerPrefs.HasKey(key) || retries < PlayerPrefs.GetInt(key))
            {
                PlayerPrefs.SetInt(key, retries);
                PlayerPrefs.Save();
                BestRetriesForCurrentLevel = retries;
            }
        }

        public void SetNextLevel(string sceneName)
        {
            nextLevelSceneName = sceneName;
        }

        //public void RestartLevel()
        //{
        //    CurrentLevelRetries++;
        //    _isSameLevelReload = true;
        //    GameplayAnalytics.TrackLevelRestart(SceneManager.GetActiveScene().name, CurrentLevelRetries);
        //    SceneTransitioner.LoadScene(SceneManager.GetActiveScene().name);
        //}

        //public void RestartLevelFresh()
        //{
        //    CurrentLevelRetries = 0;
        //    _isSameLevelReload = true;
        //    SceneTransitioner.LoadScene(SceneManager.GetActiveScene().name);
        //}

        public void RestartLevel()
        {
            TrackRetry();
            CurrentLevelRetries++;
            _isSameLevelReload = true;
            SceneTransitioner.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void RestartLevelFresh()
        {
            TrackRetry();
            CurrentLevelRetries = 0;
            _isSameLevelReload = true;
            SceneTransitioner.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void TrackRetry()
        {
            if (_restartRoutine != null)
            {
                StopCoroutine(_restartRoutine);
                _restartRoutine = null;
            }

            string scene = SceneManager.GetActiveScene().name;
            if (scene != tutorialSceneName)
                GameplayAnalytics.TrackLevelRestart(scene, CurrentLevelRetries + 1);
        }
        public void ReturnToMainMenu()
        {
            SceneTransitioner.LoadScene(mainMenuSceneName);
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
    }


}
