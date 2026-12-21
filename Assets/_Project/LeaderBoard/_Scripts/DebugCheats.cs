using UnityEngine;
using UnityEngine.SceneManagement;
using Iterations.Events;
using Iterations.UI;

namespace Iterations.Core
{
    // Compiled only in the Editor and development builds, so it never ships.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public class DebugCheats : MonoBehaviour
    {
        private const int DEFAULT_TOTAL_LEVELS = 12;
        private const float DEFAULT_FAKE_BEST_TIME = 30f;

        [Tooltip("Assign the SAME onWinTriggered asset that GameManager uses.")]
        [SerializeField] private VoidEventChannelSO onWinTriggered;

        [SerializeField] private float fakeBestTime = DEFAULT_FAKE_BEST_TIME;
        [SerializeField] private bool showOnScreenButtons = true;

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1)) WinCurrentLevel();
            if (Input.GetKeyDown(KeyCode.F2)) FillOtherLevelsThenWin();
            if (Input.GetKeyDown(KeyCode.F3)) UnlockAndMarkLevels1To11Won();
            if (Input.GetKeyDown(KeyCode.F4)) UnlockAllLevelsOnly();
#endif
        }

        private void OnGUI()
        {
            if (!showOnScreenButtons) return;

            if (GUI.Button(new Rect(10, 10, 260, 30), "Win Level (F1)"))
                WinCurrentLevel();

            if (GUI.Button(new Rect(10, 45, 260, 30), "Fake other levels + Win (F2)"))
                FillOtherLevelsThenWin();

            if (GUI.Button(new Rect(10, 80, 260, 30), "Unlock All + Win 1-11 (F3)"))
                UnlockAndMarkLevels1To11Won();

            if (GUI.Button(new Rect(10, 115, 260, 30), "Unlock All Levels Only (F4)"))
                UnlockAllLevelsOnly();
        }

        [ContextMenu("Win Current Level")]
        public void WinCurrentLevel()
        {
            if (onWinTriggered == null)
            {
                Debug.LogError("[DebugCheats] onWinTriggered is not assigned.");
                return;
            }

            Debug.Log("[DebugCheats] Raising win event.");
            onWinTriggered.RaiseEvent();
        }

        // Unlocks all levels in Level Select, writes fake best times for every
        // level EXCEPT the current one (existing real times are kept), then wins
        // the current level.
        [ContextMenu("Fake Other Levels + Win")]
        public void FillOtherLevelsThenWin()
        {
            int totalLevels = ResolveTotalLevels();
            string current = SceneManager.GetActiveScene().name;

            UnlockAllLevelsInternal(totalLevels);

            for (int i = 1; i <= totalLevels; i++)
            {
                string level = "Level_" + i;
                if (level == current || (i == 10 && current == "Level_10_")) continue;

                WriteFakeWinIfMissing(level, fakeBestTime);
            }

            PlayerPrefs.Save();
            RefreshSceneLevelButtons();

            if (ScoreManager.Instance != null)
            {
                Debug.Log($"[DebugCheats] Faked other levels & unlocked all. Completed: {ScoreManager.Instance.GetCompletedLevelCount()}/{totalLevels}");
            }

            WinCurrentLevel();
        }

        /// <summary>
        /// Unlocks all levels (1..12) in the Main Menu Level Select and marks Levels 1..11
        /// as won with fake best times (keeping any existing real times), leaving Level 12
        /// ready to launch from the Level Select menu to test the 12-level win flow.
        /// </summary>
        [ContextMenu("Unlock All + Mark Levels 1-11 Won (Ready for Level 12)")]
        public void UnlockAndMarkLevels1To11Won()
        {
            UnlockAndMarkLevelsWonStatic(fakeBestTime, includeFinalLevelScore: false);
        }

        /// <summary>
        /// Unlocks all levels (1..12) and marks ALL 12 levels as won with fake best times.
        /// </summary>
        [ContextMenu("Unlock All + Mark All 12 Levels Won")]
        public void UnlockAndMarkAll12LevelsWon()
        {
            UnlockAndMarkLevelsWonStatic(fakeBestTime, includeFinalLevelScore: true);
        }

        /// <summary>
        /// Unlocks all levels (1..12) in the Main Menu Level Select without writing fake best times.
        /// </summary>
        [ContextMenu("Unlock All Levels Only (No Fake Scores)")]
        public void UnlockAllLevelsOnly()
        {
            int totalLevels = ResolveTotalLevels();
            UnlockAllLevelsInternal(totalLevels);
            PlayerPrefs.Save();
            RefreshSceneLevelButtons();
            Debug.Log($"[DebugCheats] Unlocked all {totalLevels} levels in Level Select (scores untouched).");
        }

        [ContextMenu("Reset All Level Unlocks & Scores")]
        public void ResetAllProgressAndScores()
        {
            ResetAllUnlocksAndScoresStatic();
        }

        // ─── Static Helpers & Unity Editor Menu Shortcuts ─────────────────────

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Debug Cheats/Unlock All + Mark Levels 1-11 Won (Test Level 12)", false, 10)]
        private static void MenuUnlockAndWin1To11()
        {
            UnlockAndMarkLevelsWonStatic(DEFAULT_FAKE_BEST_TIME, includeFinalLevelScore: false);
        }

        [UnityEditor.MenuItem("Tools/Debug Cheats/Unlock All + Mark All 12 Levels Won", false, 11)]
        private static void MenuUnlockAndWinAll12()
        {
            UnlockAndMarkLevelsWonStatic(DEFAULT_FAKE_BEST_TIME, includeFinalLevelScore: true);
        }

        [UnityEditor.MenuItem("Tools/Debug Cheats/Unlock All Levels Only (No Fake Scores)", false, 12)]
        private static void MenuUnlockAllOnly()
        {
            int totalLevels = ResolveTotalLevels();
            UnlockAllLevelsInternal(totalLevels);
            PlayerPrefs.Save();
            RefreshSceneLevelButtons();
            Debug.Log($"[DebugCheats] Unlocked all {totalLevels} levels in Level Select.");
        }

        [UnityEditor.MenuItem("Tools/Debug Cheats/Reset All Level Unlocks & Scores", false, 30)]
        private static void MenuResetAllUnlocksAndScores()
        {
            ResetAllUnlocksAndScoresStatic();
        }
#endif

        public static void UnlockAndMarkLevelsWonStatic(float fakeTime = DEFAULT_FAKE_BEST_TIME, bool includeFinalLevelScore = false)
        {
            int totalLevels = ResolveTotalLevels();
            UnlockAllLevelsInternal(totalLevels);

            int maxScoredLevel = includeFinalLevelScore ? totalLevels : totalLevels - 1;
            for (int i = 1; i <= maxScoredLevel; i++)
            {
                WriteFakeWinIfMissing("Level_" + i, fakeTime);
            }

            PlayerPrefs.Save();
            RefreshSceneLevelButtons();

            Debug.Log(
                $"[DebugCheats] Unlocked all {totalLevels} levels and marked Level_1..Level_{maxScoredLevel} as won " +
                $"(fake time: {fakeTime:F1}s where no real time existed). You can now start any level from Level Select.");
        }

        public static void ResetAllUnlocksAndScoresStatic()
        {
            int totalLevels = ResolveTotalLevels();

            for (int i = 1; i <= totalLevels; i++)
            {
                string level = "Level_" + i;
                PlayerPrefs.DeleteKey(level);
                PlayerPrefs.DeleteKey("BestTime_" + level);
                PlayerPrefs.DeleteKey("BestRetries_" + level);
                PlayerPrefs.DeleteKey("Retries_" + level);
            }

            PlayerPrefs.DeleteKey("Level_10_");
            PlayerPrefs.DeleteKey("BestTime_Level_10_");
            PlayerPrefs.DeleteKey("BestRetries_Level_10_");
            PlayerPrefs.DeleteKey("Retries_Level_10_");
            PlayerPrefs.DeleteKey("BestOverallTime");

            PlayerPrefs.Save();
            RefreshSceneLevelButtons();

            Debug.Log("[DebugCheats] Reset all level unlocks, best times, retries, and BestOverallTime.");
        }

        private static int ResolveTotalLevels()
        {
            return ScoreManager.Instance != null ? ScoreManager.Instance.TotalLevels : DEFAULT_TOTAL_LEVELS;
        }

        private static void UnlockAllLevelsInternal(int totalLevels)
        {
            OnboardingPrefs.MarkTutorialCompleted();
            PlayerPrefs.SetInt("Tutorial", 1);
            PlayerPrefs.SetInt("Level_10_", 1);

            for (int i = 1; i <= totalLevels; i++)
            {
                PlayerPrefs.SetInt("Level_" + i, 1);
            }

            LevelSelectionButton[] buttons = FindObjectsByType<LevelSelectionButton>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

            foreach (LevelSelectionButton btn in buttons)
            {
                if (btn != null && !string.IsNullOrEmpty(btn.LevelSceneName))
                {
                    PlayerPrefs.SetInt(btn.LevelSceneName, 1);
                }
            }
        }

        private static void RefreshSceneLevelButtons()
        {
            LevelSelectionButton[] buttons = FindObjectsByType<LevelSelectionButton>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

            foreach (LevelSelectionButton btn in buttons)
            {
                if (btn != null)
                {
                    btn.CheckUnlockStatus();
                }
            }
        }

        private static void WriteFakeWinIfMissing(string level, float fakeTime)
        {
            string timeKey = "BestTime_" + level;
            string bestRetriesKey = "BestRetries_" + level;
            string retriesKey = "Retries_" + level;

            if (!PlayerPrefs.HasKey(timeKey))
            {
                PlayerPrefs.SetFloat(timeKey, fakeTime);
                PlayerPrefs.SetInt(bestRetriesKey, 0);
            }

            if (!PlayerPrefs.HasKey(retriesKey))
            {
                PlayerPrefs.SetInt(retriesKey, 0);
            }
        }
    }
#endif
}