using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using UnityEngine.SceneManagement;


namespace Iterations.Core
{
    //TODO(Menna: Follow C# Guide)
    public class OnlineLeaderboardManager : MonoBehaviour
    {
        public event Action OnInternetRestored;

        public static OnlineLeaderboardManager Instance { get; private set; }


        private const string OverallLeaderboardId = "overall";


        private const string PendingScoresKey = "PendingLeaderboardScores";

        [System.Serializable]
        private class PendingScore
        {
            public string leaderboardId;
            public int score;
            public int retries;
        }

        [System.Serializable]
        private class PendingScoreList
        {
            public List<PendingScore> scores = new List<PendingScore>();
        }

        [Serializable]
        public class RankUpdateInfo
        {
            public string LeaderboardId { get; }
            public int PreviousRank { get; }
            public int NewRank { get; }
            public bool IsRankUp => PreviousRank >= 0 && NewRank >= 0 && NewRank < PreviousRank;
            public bool HasConsumed { get; private set; }

            public RankUpdateInfo(string leaderboardId, int previousRank, int newRank)
            {
                LeaderboardId = leaderboardId;
                PreviousRank = previousRank;
                NewRank = newRank;
            }

            public void MarkConsumed()
            {
                HasConsumed = true;
            }
        }

        private readonly Dictionary<string, int> _cachedPreSubmitRanks = new Dictionary<string, int>();
        private readonly Dictionary<string, RankUpdateInfo> _latestRankUpdates = new Dictionary<string, RankUpdateInfo>();

        private Task _activeFlushTask;
        private bool isFlushingScores;
        private bool wasInternetAvailable;

        public string CurrentLevelLeaderboardId => GetLeaderboardId(SceneManager.GetActiveScene().name);
        public string OverallLeaderboardKey => OverallLeaderboardId;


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
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Start()
        {
            wasInternetAvailable =
                Application.internetReachability != NetworkReachability.NotReachable;

            PrefetchRankForScene(SceneManager.GetActiveScene().name);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PrefetchRankForScene(scene.name);
        }

        private void PrefetchRankForScene(string sceneName)
        {
            string leaderboardId = GetLeaderboardId(sceneName);
            if (string.IsNullOrEmpty(leaderboardId))
            {
                return;
            }

            _ = CachePreSubmitRankIfNeededAsync(leaderboardId, forceRefresh: true);
        }

        // =========================
        // SUBMIT CURRENT LEVEL
        // =========================

        public async Task SubmitCurrentLevelScore()
        {
            if (ScoreManager.Instance == null)
            {
                Debug.LogError("[LeaderboardManager] ScoreManager not found.");
                return;
            }

          

            string sceneName = SceneManager.GetActiveScene().name;
            string leaderboardId = GetLeaderboardId(sceneName);

            if (string.IsNullOrEmpty(leaderboardId))
            {
                Debug.LogWarning(
                    $"[LeaderboardManager] No leaderboard configured for scene: {sceneName}"
                );

                return;
            }

            float bestTime = ScoreManager.Instance.GetBestTime(sceneName);
            int retries = ScoreManager.Instance.GetBestRetries(sceneName);

            int score = Mathf.RoundToInt(bestTime * 1000f);

            await CachePreSubmitRankIfNeededAsync(leaderboardId, forceRefresh: false);

            await SubmitScore(
                leaderboardId,
                score,
                retries
            );
        }

        private List<PendingScore> LoadPendingScores()
        {
            string json = PlayerPrefs.GetString(PendingScoresKey, "");

            if (string.IsNullOrEmpty(json))
                return new List<PendingScore>();

            PendingScoreList data =
                JsonUtility.FromJson<PendingScoreList>(json);

            return data?.scores ?? new List<PendingScore>();
        }

        private void SavePendingScores(List<PendingScore> scores)
        {
            PendingScoreList data = new PendingScoreList();
            data.scores = scores;

            string json = JsonUtility.ToJson(data);

            PlayerPrefs.SetString(PendingScoresKey, json);
            PlayerPrefs.Save();
        }

        // =========================
        // SUBMIT OVERALL
        // =========================

        //public async void SubmitOverallScore()
        //{
        //    if (ScoreManager.Instance == null)
        //    {
        //        Debug.LogError("[LeaderboardManager] ScoreManager not found.");
        //        return;
        //    }

        //    float overallTime = ScoreManager.Instance.GetOverallScore();

        //    if (overallTime < 0f)
        //    {
        //        Debug.Log("[LeaderboardManager] No completed levels yet, nothing to submit.");
        //        return;
        //    }

        //    int score = Mathf.RoundToInt(overallTime * 1000f);
        //    int retries = ScoreManager.Instance.GetOverallRetries();

        //    await SubmitScore(OverallLeaderboardId, score, retries);
        //}

        public async Task SubmitOverallScoreVersionTwo()
        {
            var sm = ScoreManager.Instance;
            if (sm == null)
            {
                Debug.LogError("[LeaderboardManager] ScoreManager not found.");
                return;
            }

            if (!sm.HasCompletedAllLevels())
            {
                Debug.Log($"[LeaderboardManager] Overall locked: " +
                          $"{sm.GetCompletedLevelCount()}/{sm.TotalLevels} levels completed.");
                return;
            }

            float overallTime = sm.GetOverallScore();   // sum of all 12 best times
            int retries = sm.GetOverallRetries();       // sum of retries from those best runs

            await CachePreSubmitRankIfNeededAsync(OverallLeaderboardId, forceRefresh: false);

            await SubmitScore(OverallLeaderboardId, Mathf.RoundToInt(overallTime * 1000f), retries);
        }

        public RankUpdateInfo GetPendingRankUpdate(string leaderboardId)
        {
            if (string.IsNullOrEmpty(leaderboardId))
            {
                return null;
            }

            return _latestRankUpdates.TryGetValue(leaderboardId, out RankUpdateInfo info) ? info : null;
        }

        public void MarkRankUpdateConsumed(string leaderboardId)
        {
            if (string.IsNullOrEmpty(leaderboardId))
            {
                return;
            }

            if (_latestRankUpdates.TryGetValue(leaderboardId, out RankUpdateInfo info))
            {
                info.MarkConsumed();
            }
        }

        public async Task<LeaderboardEntry> TryGetPlayerEntry(string leaderboardId)
        {
            if (string.IsNullOrEmpty(leaderboardId) ||
                Application.internetReachability == NetworkReachability.NotReachable ||
                UGSManager.Instance == null ||
                !UGSManager.Instance.IsSignedIn)
            {
                return null;
            }

            try
            {
                return await LeaderboardsService.Instance.GetPlayerScoreAsync(leaderboardId);
            }
            catch
            {
                return null;
            }
        }

        private async Task CachePreSubmitRankIfNeededAsync(string leaderboardId, bool forceRefresh)
        {
            if (string.IsNullOrEmpty(leaderboardId))
            {
                return;
            }

            if (!forceRefresh && _cachedPreSubmitRanks.ContainsKey(leaderboardId))
            {
                return;
            }

            if (Application.internetReachability == NetworkReachability.NotReachable ||
                UGSManager.Instance == null ||
                !UGSManager.Instance.IsSignedIn)
            {
                return;
            }

            try
            {
                LeaderboardEntry existingEntry =
                    await LeaderboardsService.Instance.GetPlayerScoreAsync(leaderboardId);

                _cachedPreSubmitRanks[leaderboardId] = existingEntry != null ? existingEntry.Rank : -1;
            }
            catch
            {
                _cachedPreSubmitRanks[leaderboardId] = -1;
            }
        }

        // =========================
        // GET LEADERBOARD
        // =========================

        public async Task<LeaderboardScoresPage> GetCurrentLevelLeaderboard()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            string leaderboardId = GetLeaderboardId(sceneName);

            if (string.IsNullOrEmpty(leaderboardId))
            {
                Debug.LogWarning(
                    $"[LeaderboardManager] No leaderboard configured for {sceneName}"
                );

                return null;
            }

            return await GetLeaderboard(leaderboardId);
        }

        public async Task<LeaderboardScoresPage> GetOverallLeaderboard()
        {
            return await GetLeaderboard(OverallLeaderboardId);
        }

        public string GetLeaderboardIdForLevel(string levelSceneName)
        {
            return GetLeaderboardId(levelSceneName);
        }

        public bool HasLevelLeaderboard(string levelSceneName)
        {
            return !string.IsNullOrEmpty(GetLeaderboardId(levelSceneName));
        }

        public async Task<LeaderboardScoresPage> GetLevelLeaderboard(string levelSceneName)
        {
            string leaderboardId = GetLeaderboardId(levelSceneName);
            if (string.IsNullOrEmpty(leaderboardId))
            {
                Debug.LogWarning(
                    $"[LeaderboardManager] No leaderboard configured for {levelSceneName}"
                );

                return null;
            }

            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                return null;
            }

            if (UGSManager.Instance != null && !UGSManager.Instance.IsSignedIn)
            {
                bool signedIn = await UGSManager.Instance.EnsureSignedInAsync();
                if (!signedIn)
                {
                    return null;
                }
            }

            return await GetLeaderboard(leaderboardId);
        }

        public async Task<LeaderboardScoresPage> GetLeaderboard(
            string leaderboardId)
        {
            try
            {
                Debug.Log(
                    $"[LeaderboardManager] Getting leaderboard: {leaderboardId}"
                );

                LeaderboardScoresPage response =
                    await LeaderboardsService.Instance.GetScoresAsync(
                        leaderboardId,
                        new GetScoresOptions
                        {
                            Limit = 100,
                            IncludeMetadata = true
                        }
                    );

                Debug.Log(
                    $"[LeaderboardManager] Retrieved {response.Results.Count} entries."
                );

                return response;
            }
            catch (Exception e)
            {
                Debug.LogError(
                    $"[LeaderboardManager] Failed to get leaderboard " +
                    $"{leaderboardId}\n{e}"
                );

                return null;
            }
        }

        // =========================
        // SUBMIT SCORE
        // =========================

        //private async Task SubmitScore(
        //    string leaderboardId,
        //    int score,
        //    int retries)
        //{
        //    try
        //    {
        //        Debug.Log(
        //            $"[LeaderboardManager] Submitting score | " +
        //            $"Leaderboard: {leaderboardId} | " +
        //            $"Score: {score}ms | " +
        //            $"Time: {score / 1000f:F3}s | " +
        //            $"Retries: {retries}"
        //        );

        //        var metadata = new ScoreMetadata
        //        {
        //            retries = retries
        //        };

        //        await LeaderboardsService.Instance.AddPlayerScoreAsync(
        //            leaderboardId,
        //            score,
        //            new AddPlayerScoreOptions
        //            {
        //                Metadata = metadata
        //            }
        //        );

        //        Debug.Log(
        //            $"[LeaderboardManager] Score submitted successfully | " +
        //            $"Leaderboard: {leaderboardId} | " +
        //            $"Score: {score}ms"
        //        );
        //    }
        //    catch (Exception e)
        //    {
        //        Debug.LogError(
        //            $"[LeaderboardManager] Failed to submit score to " +
        //            $"{leaderboardId}\n{e}"
        //        );
        //    }
        //}

        private void Update()
        {
            bool internetAvailable =
                Application.internetReachability != NetworkReachability.NotReachable;

            if (internetAvailable && !wasInternetAvailable)
            {
                Debug.Log("[LeaderboardManager] Internet restored!");

                HandleInternetRestored();
            }

            wasInternetAvailable = internetAvailable;
        }

        private async void HandleInternetRestored()
        {
            Debug.Log("[LeaderboardManager] Internet restored!");

            if (UGSManager.Instance == null)
            {
                Debug.LogError("[LeaderboardManager] UGSManager not found.");
                return;
            }

            // Restore authentication first.
            bool signedIn = await UGSManager.Instance.EnsureSignedInAsync();

            if (!signedIn)
            {
                Debug.LogWarning("[LeaderboardManager] Could not restore authentication.");
                return;
            }

            // Upload pending scores.
            RetryPendingScores();

            while (isFlushingScores)
            {
                await Task.Yield();
            }

            // Refresh active leaderboard screens.
            Debug.Log("[LeaderboardManager] Refreshing leaderboard UI!");

            OnInternetRestored?.Invoke();
        }


        private async Task SubmitScore(
            string leaderboardId,
            int score,
            int retries)
        {
            var pendingScores = LoadPendingScores();

            pendingScores.Add(new PendingScore
            {
                leaderboardId = leaderboardId,
                score = score,
                retries = retries
            });

            SavePendingScores(pendingScores);

            await FlushPendingScoresAsync();
        }

        public void RetryPendingScores()
        {
            _ = FlushPendingScoresAsync();
        }

        private Task FlushPendingScoresAsync()
        {
            if (_activeFlushTask != null && !_activeFlushTask.IsCompleted)
            {
                return _activeFlushTask;
            }

            if (isFlushingScores)
                return Task.CompletedTask;

            if (Application.internetReachability ==
                NetworkReachability.NotReachable)
                return Task.CompletedTask;

            if (UGSManager.Instance == null ||
                !UGSManager.Instance.IsSignedIn)
                return Task.CompletedTask;

            _activeFlushTask = FlushPendingScores();
            return _activeFlushTask;
        }

        private async Task FlushPendingScores()
        {
            if (isFlushingScores)
                return;

            isFlushingScores = true;

            try
            {
                List<PendingScore> pendingScores = LoadPendingScores();

                while (pendingScores.Count > 0)
                {
                    if (Application.internetReachability ==
                        NetworkReachability.NotReachable)
                        break;

                    PendingScore pending = pendingScores[0];

                    bool success = await SendScoreToUGS(pending);

                    if (!success)
                    {
                        Debug.LogWarning(
                            "[LeaderboardManager] Upload failed. Keeping score for later."
                        );

                        break;
                    }

                    // Remove only after successful upload.
                    pendingScores.RemoveAt(0);

                    SavePendingScores(pendingScores);
                }

                if (pendingScores.Count == 0)
                {
                    Debug.Log("[LeaderboardManager] All pending scores uploaded!");
                }
            }
            finally
            {
                isFlushingScores = false;
            }
        }



        private async Task<bool> SendScoreToUGS(PendingScore pending)
        {
            try
            {
                var metadata = new ScoreMetadata
                {
                    retries = pending.retries
                };

                LeaderboardEntry updatedEntry = await LeaderboardsService.Instance.AddPlayerScoreAsync(
                    pending.leaderboardId,
                    pending.score,
                    new AddPlayerScoreOptions
                    {
                        Metadata = metadata
                    }
                );

                int previousRank = _cachedPreSubmitRanks.TryGetValue(pending.leaderboardId, out int cachedRank)
                    ? cachedRank
                    : -1;
                int newRank = updatedEntry != null ? updatedEntry.Rank : -1;

                _latestRankUpdates[pending.leaderboardId] = new RankUpdateInfo(
                    pending.leaderboardId,
                    previousRank,
                    newRank
                );

                if (newRank >= 0)
                {
                    _cachedPreSubmitRanks[pending.leaderboardId] = newRank;
                }

                Debug.Log(
                    $"[LeaderboardManager] Uploaded pending score: " +
                    $"{pending.leaderboardId} | {pending.score} | Rank: {previousRank} -> {newRank}"
                );

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError(
                    $"[LeaderboardManager] Pending score upload failed: {e}"
                );

                return false;
            }
        }

        // =========================
        // LEADERBOARD ID
        // =========================

        private string GetLeaderboardId(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                return null;
            }

            // Your leaderboard IDs should match these.

            if (sceneName.StartsWith("Level_"))
            {
                return sceneName;
            }

            return null;
        }

        // =========================
        // METADATA
        // =========================

        public enum LeaderboardType
        {
            CurrentLevel,
            Overall
        }

        [SerializeField] private LeaderboardType leaderboardType;

        [Serializable]
        private class ScoreMetadata
        {
            public int retries;
        }
    }
}
