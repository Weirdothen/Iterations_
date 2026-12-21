using Iterations.Events;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Iterations.Core
{
    public class ScoreManager : MonoBehaviour
    {
        //TODO(Menna: Follow C# Guide)
        public static ScoreManager Instance { get; private set; }

        [Header("Level Setup")]
        [SerializeField] private const int totalLevels = 12;
        [SerializeField] private string finalLevelSceneName = "Level_12";
        public int TotalLevels => totalLevels;

        [Header("Events - Listened to by this manager")]
        [SerializeField] private IntEventChannelSO onLevelTimerStopRequested;

        [Header("Events - Raised by this manager")]
        [SerializeField] private ScoreResultEventChannelSO onLevelScoreCalculated;
        [SerializeField] private ScoreResultEventChannelSO onOverallScoreCalculated;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;
        [SerializeField] private float debugTimerInterval = 5f;

        private const string BestTimeKeyPrefix = "BestTime_";
        private const string BestRetriesKeyPrefix = "BestRetries_";
        private const string BestOverallTimeKey = "BestOverallTime";
        private const string OverallScoreUnlockedKey = "OverallScoreUnlocked";

        [SerializeField] private float lastLevelTime;
        public float LastLevelTime => lastLevelTime;

        private float totalSuccessfulRunTime;
        public float TotalSuccessfulRunTime => totalSuccessfulRunTime;

        private float currentTime;
        private bool isTiming;
        private float nextDebugTime;

        public float CurrentTime => currentTime;

        public bool LastRunWasNewBest { get; private set; }
        public float PreviousBestTime { get; private set; } = -1f;
        public bool HadPreviousBest { get; private set; }

        public bool OverallRunWasNewBest { get; private set; }
        public float PreviousBestOverallTime { get; private set; } = -1f;

        public float BestTimeForCurrentLevel
        {
            get
            {
                string sceneName = SceneManager.GetActiveScene().name;
                return GetBestTime(sceneName);
            }
        }

        public int BestRetriesForCurrentLevel
        {
            get
            {
                string sceneName = SceneManager.GetActiveScene().name;
                return GetBestRetries(sceneName);
            }
        }

        public bool OverallScoreUnlocked
        {
            get
            {
                return PlayerPrefs.GetInt(OverallScoreUnlockedKey, 0) == 1;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            MigrateLegacyOverallBestIfNeeded();

            DebugLog("ScoreManager initialized.");
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            if (onLevelTimerStopRequested != null)
            {
                onLevelTimerStopRequested.OnEventRaised += HandleLevelTimerStopRequested;
            }
        }

        private void HandleLevelTimerStopRequested(int retries)
        {
            StopLevelTimer(retries);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (onLevelTimerStopRequested != null)
            {
                onLevelTimerStopRequested.OnEventRaised -= HandleLevelTimerStopRequested;
            }
        }

        private void Update()
        {
            if (!isTiming)
                return;

            currentTime += Time.deltaTime;

            if (enableDebugLogs && currentTime >= nextDebugTime)
            {
                Debug.Log(
                    $"[ScoreManager] Timer running | " +
                    $"Level: {SceneManager.GetActiveScene().name} | " +
                    $"Time: {currentTime:F2}s"
                );

                nextDebugTime = currentTime + debugTimerInterval;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            DebugLog($"Scene loaded: {scene.name}");

            if (scene.name == "MainMenuScene")
            {
                isTiming = false;
                currentTime = 0f;
                LastRunWasNewBest = false;
                PreviousBestTime = -1f;
                HadPreviousBest = false;
                OverallRunWasNewBest = false;
                PreviousBestOverallTime = -1f;
                onLevelScoreCalculated?.ClearLatestResult();
                onOverallScoreCalculated?.ClearLatestResult();

                DebugLog("Main Menu detected. Timer stopped.");
                return;
            }

            StartLevelTimer();
        }

        public void StartLevelTimer()
        {
            currentTime = 0f;
            isTiming = true;
            LastRunWasNewBest = false;
            PreviousBestTime = -1f;
            HadPreviousBest = false;
            OverallRunWasNewBest = false;
            PreviousBestOverallTime = -1f;
            nextDebugTime = debugTimerInterval;

            onLevelScoreCalculated?.ClearLatestResult();
            onOverallScoreCalculated?.ClearLatestResult();

            string sceneName = SceneManager.GetActiveScene().name;

            Debug.Log(
                $"[ScoreManager] TIMER STARTED | " +
                $"Level: {sceneName}"
            );

            float existingBest = GetBestTime(sceneName);

            if (existingBest < 0f)
            {
                DebugLog("No previous best time for this level.");
            }
            else
            {
                int existingRetries = GetBestRetries(sceneName);

                Debug.Log(
                    $"[ScoreManager] Existing best | " +
                    $"Time: {existingBest:F2}s | " +
                    $"Retries: {existingRetries}"
                );
            }
        }

        // run whem the player wins a level
        public void StopLevelTimer()
        {
            int retries = GameManager.Instance != null ? GameManager.Instance.CurrentLevelRetries : 0;
            StopLevelTimer(retries);
        }

        public void StopLevelTimer(int retries)
        {
            if (!isTiming)
            {
                DebugLog("StopLevelTimer called, but timer was already stopped.");
                return;
            }

            isTiming = false;
            lastLevelTime = currentTime;
            // Add only the successful run of this level
            totalSuccessfulRunTime += lastLevelTime;

            LastRunWasNewBest = false;

            string sceneName = SceneManager.GetActiveScene().name;

            Debug.Log(
                $"[ScoreManager] TIMER STOPPED | " +
                $"Level: {sceneName} | " +
                $"Final Time: {currentTime:F2}s | " +
                $"Retries: {retries}"
            );

            SaveBestTimeIfBetter(sceneName, currentTime, retries);
            onLevelScoreCalculated?.RaiseEvent(lastLevelTime, LastRunWasNewBest);

            ScoreResultPayload overallPayload = EvaluateAndSaveOverallResult(sceneName);
            onOverallScoreCalculated?.RaiseEvent(overallPayload);

            Debug.Log(
                $"[ScoreManager] Overall Score: " +
                $"{FormatTime(overallPayload.TimeSeconds)} | NewBest: {overallPayload.IsNewBest}"
            );
        }

        private void MigrateLegacyOverallBestIfNeeded()
        {
            if (!PlayerPrefs.HasKey(BestOverallTimeKey) && HasCompletedAllLevels())
            {
                float existingOverall = GetOverallScore();
                if (existingOverall >= 0f)
                {
                    PlayerPrefs.SetFloat(BestOverallTimeKey, existingOverall);
                    PlayerPrefs.Save();
                }
            }
        }

        private ScoreResultPayload EvaluateAndSaveOverallResult(string sceneName)
        {
            OverallRunWasNewBest = false;
            PreviousBestOverallTime = PlayerPrefs.HasKey(BestOverallTimeKey)
                ? PlayerPrefs.GetFloat(BestOverallTimeKey)
                : -1f;

            if (!HasCompletedAllLevels())
            {
                return new ScoreResultPayload(totalSuccessfulRunTime, LastRunWasNewBest);
            }

            float overallScore = GetOverallScore();
            int newOverallMs = Mathf.RoundToInt(overallScore * 1000f);
            int prevOverallMs = PreviousBestOverallTime >= 0f
                ? Mathf.RoundToInt(PreviousBestOverallTime * 1000f)
                : -1;

            bool isNewOverallBest = prevOverallMs < 0 || newOverallMs < prevOverallMs;
            OverallRunWasNewBest = isNewOverallBest;

            bool isFinalLevel = string.Equals(sceneName, finalLevelSceneName, System.StringComparison.Ordinal);
            if (isNewOverallBest && isFinalLevel)
            {
                PlayerPrefs.SetFloat(BestOverallTimeKey, overallScore);
                PlayerPrefs.Save();
            }

            return new ScoreResultPayload(overallScore, isNewOverallBest);
        }

        // Sum of retries from each completed level's best run.
        // Returns -1 if no level has been completed yet.
        public int GetOverallRetries()
        {
            int totalRetries = 0;
            int completed = 0;

            for (int i = 1; i <= totalLevels; i++)
            {
                string sceneName = "Level_" + i;

                if (GetBestTime(sceneName) < 0f)
                    continue; // not completed, skip

                totalRetries += GetBestRetries(sceneName);
                completed++;
            }

            return completed > 0 ? totalRetries : -1;
        }

        private void SaveBestTimeIfBetter(
            string sceneName,
            float time,
            int retries)
        {
            string timeKey = BestTimeKeyPrefix + sceneName;
            string retriesKey = BestRetriesKeyPrefix + sceneName;

            if (!PlayerPrefs.HasKey(timeKey))
            {
                PlayerPrefs.SetFloat(timeKey, time);
                PlayerPrefs.SetInt(retriesKey, retries);
                PlayerPrefs.Save();

                HadPreviousBest = false;
                PreviousBestTime = -1f;
                LastRunWasNewBest = true;

                Debug.Log(
                    $"[ScoreManager] NEW BEST TIME | " +
                    $"{sceneName}: {time:F2}s | " +
                    $"Retries: {retries} | " +
                    $"First completion!"
                );

                return;
            }

            float oldBestTime = PlayerPrefs.GetFloat(timeKey);
            int oldBestRetries = PlayerPrefs.GetInt(retriesKey, 0);

            HadPreviousBest = true;
            PreviousBestTime = oldBestTime;

            if (time < oldBestTime)
            {
                PlayerPrefs.SetFloat(timeKey, time);
                PlayerPrefs.SetInt(retriesKey, retries);
                PlayerPrefs.Save();

                LastRunWasNewBest = true;

                Debug.Log(
                    $"[ScoreManager] NEW BEST TIME | " +
                    $"{sceneName}: {time:F2}s | " +
                    $"Previous: {oldBestTime:F2}s | " +
                    $"Improvement: {oldBestTime - time:F2}s | " +
                    $"Retries: {retries}"
                );
            }
            else
            {
                Debug.Log(
                    $"[ScoreManager] Time was NOT a new best | " +
                    $"{sceneName}: {time:F2}s | " +
                    $"Best remains: {oldBestTime:F2}s | " +
                    $"Best retries: {oldBestRetries}"
                );
            }
        }

        public float GetBestTime(string sceneName)
        {
            string key = BestTimeKeyPrefix + sceneName;

            if (!PlayerPrefs.HasKey(key))
                return -1f;

            return PlayerPrefs.GetFloat(key);
        }

        public int GetBestRetries(string sceneName)
        {
            string key = BestRetriesKeyPrefix + sceneName;

            if (!PlayerPrefs.HasKey(key))
                return -1;

            return PlayerPrefs.GetInt(key);
        }

       

        public int GetCompletedLevelCount()
        {
            int completed = 0;

            for (int i = 1; i <= totalLevels; i++)
            {
                if (GetBestTime("Level_" + i) >= 0f)
                    completed++;
            }

            return completed;
        }

        // Sum of best times across all completed levels.
        // Returns -1 if no level has been completed yet.
        public float GetOverallScore()
        {
            float totalTime = 0f;
            int completed = 0;

            for (int i = 1; i <= totalLevels; i++)
            {
                string sceneName = "Level_" + i;
                float bestTime = GetBestTime(sceneName);

                if (bestTime < 0f)
                {
                    DebugLog($"{sceneName} not completed, skipping.");
                    continue;
                }

                totalTime += bestTime;
                completed++;
            }

            return completed > 0 ? totalTime : -1f;
        }

        public string FormatTime(float time)
        {
            if (time < 0f)
                return "--:--:---";

            return FormatMilliseconds(Mathf.RoundToInt(time * 1000f));
        }

        public static string FormatMilliseconds(int totalMilliseconds)
        {
            if (totalMilliseconds < 0)
            {
                return "--:--:---";
            }

            int minutes = totalMilliseconds / 60000;
            int seconds = (totalMilliseconds / 1000) % 60;
            int milliseconds = totalMilliseconds % 1000;

            return $"{minutes:00}:{seconds:00}:{milliseconds:000}";
        }

        private void DebugLog(string message)
        {
            if (!enableDebugLogs)
                return;

            Debug.Log($"[ScoreManager] {message}");
        }
        public int GetTotalRetries()
        {
            int totalRetries = 0;

            for (int i = 1; i <= totalLevels; i++)
            {
                string sceneName = "Level_" + i;

                int retries = GetBestRetries(sceneName);

                if (retries >= 0)
                {
                    totalRetries += retries;
                }
            }

            return totalRetries;
        }
        public bool HasCompletedAllLevels()
        {
            for (int i = 1; i <= totalLevels; i++)
            {
                if (GetBestTime("Level_" + i) < 0f)
                    return false;
            }
            return true;
        }
        public void ResetAllScores()
        {
            for (int i = 1; i <= totalLevels; i++)
            {
                string sceneName = "Level_" + i;

                string timeKey = BestTimeKeyPrefix + sceneName;
                string retriesKey = BestRetriesKeyPrefix + sceneName;

                PlayerPrefs.DeleteKey(timeKey);
                PlayerPrefs.DeleteKey(retriesKey);

                Debug.Log(
                    $"{timeKey} exists: {PlayerPrefs.HasKey(timeKey)} | " +
                    $"{retriesKey} exists: {PlayerPrefs.HasKey(retriesKey)}"
                );
            }

            PlayerPrefs.DeleteKey(BestOverallTimeKey);
            PlayerPrefs.Save();

            Debug.Log("All local scores reset!");
        }
    }


}
