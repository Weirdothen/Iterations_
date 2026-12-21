#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Reflection;
using Iterations.Events;
using Iterations.UI;
using NUnit.Framework;
using TMPro;
using Unity.Services.Leaderboards.Models;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Iterations.Core
{
    public class LeaderboardFeedbackTests
    {
        private const string UI_MANAGER_PREFAB_PATH = "Assets/_Project/Core/Prefabs/UIManager.prefab";
        private const string GAME_MANAGER_PREFAB_PATH = "Assets/_Project/Core/Prefabs/GameManager.prefab";
        private const string SCORE_MANAGER_PREFAB_PATH = "Assets/_Project/LeaderBoard/Prefabs/ScoreManager.prefab";
        private const string LEADERBOARD_ROW_PREFAB_PATH = "Assets/_Project/LeaderBoard/Prefabs/LeaderboardRow.prefab";
        private const string LEADERBOARD_PANEL_PREFAB_PATH = "Assets/_Project/LeaderBoard/Prefabs/Leaderboard panel.prefab";

        [Test]
        public void Prefabs_HaveAllRequiredFeedbackReferencesWired()
        {
            GameObject uiManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UI_MANAGER_PREFAB_PATH);
            GameObject gameManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GAME_MANAGER_PREFAB_PATH);
            GameObject scoreManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SCORE_MANAGER_PREFAB_PATH);
            GameObject rowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LEADERBOARD_ROW_PREFAB_PATH);
            GameObject panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LEADERBOARD_PANEL_PREFAB_PATH);

            Assert.IsNotNull(uiManagerPrefab, "UIManager.prefab should load.");
            Assert.IsNotNull(gameManagerPrefab, "GameManager.prefab should load.");
            Assert.IsNotNull(scoreManagerPrefab, "ScoreManager.prefab should load.");
            Assert.IsNotNull(rowPrefab, "LeaderboardRow.prefab should load.");
            Assert.IsNotNull(panelPrefab, "Leaderboard panel.prefab should load.");

            LeaderBoardEntryUI entryUI = rowPrefab.GetComponent<LeaderBoardEntryUI>();
            Assert.IsNotNull(entryUI, "LeaderboardRow.prefab must have LeaderBoardEntryUI.");
            Assert.IsNotNull(GetField<Image>(entryUI, "_highlightBackground"));
            Assert.IsNotNull(GetField<Image>(entryUI, "_highlightBorder"));
            Assert.IsNotNull(GetField<Image>(entryUI, "_highlightGlow"));

            UIManager uiManager = uiManagerPrefab.GetComponent<UIManager>();
            Assert.IsNotNull(uiManager, "UIManager.prefab must have UIManager.");
            Assert.IsNull(typeof(UIManager).GetField("levelCelebrationUI", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
                "UIManager should be decoupled from HighScoreCelebrationUI.");
            Assert.IsNull(typeof(UIManager).GetField("allLevelsCelebrationUI", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
                "UIManager should be decoupled from HighScoreCelebrationUI.");

            GameManager gameManager = gameManagerPrefab.GetComponent<GameManager>();
            Assert.IsNotNull(gameManager, "GameManager.prefab must have GameManager.");
            IntEventChannelSO gmStopTimerChannel = GetField<IntEventChannelSO>(gameManager, "onLevelTimerStopRequested");
            IntEventChannelSO gmWinUIChannel = GetField<IntEventChannelSO>(gameManager, "onLevelWonWithRetries");
            Assert.IsNotNull(gmStopTimerChannel, "GameManager must wire onLevelTimerStopRequested.");
            Assert.IsNotNull(gmWinUIChannel, "GameManager must wire onLevelWonWithRetries.");
            Assert.AreNotSame(gmStopTimerChannel, gmWinUIChannel,
                "Timer-stop channel must be distinct from Win-UI channel so score calculation precedes UGS upload and UI display.");

            ScoreManager scoreManager = scoreManagerPrefab.GetComponent<ScoreManager>();
            Assert.IsNotNull(scoreManager, "ScoreManager.prefab must have ScoreManager.");
            Assert.IsNull(typeof(ScoreManager).GetField("lastLevelTimeText", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
                "ScoreManager should not hold direct TMP_Text UI references.");
            IntEventChannelSO smStopTimerChannel = GetField<IntEventChannelSO>(scoreManager, "onLevelTimerStopRequested");
            Assert.AreSame(gmStopTimerChannel, smStopTimerChannel,
                "ScoreManager and GameManager must share the same OnLevelTimerStopRequested channel.");
            ScoreResultEventChannelSO smLevelChannel = GetField<ScoreResultEventChannelSO>(scoreManager, "onLevelScoreCalculated");
            ScoreResultEventChannelSO smOverallChannel = GetField<ScoreResultEventChannelSO>(scoreManager, "onOverallScoreCalculated");
            Assert.IsNotNull(smLevelChannel, "ScoreManager must wire onLevelScoreCalculated.");
            Assert.IsNotNull(smOverallChannel, "ScoreManager must wire onOverallScoreCalculated.");
            Assert.AreNotSame(smLevelChannel, smOverallChannel, "Level and Overall score channels must be separate assets.");

            HighScoreCelebrationUI[] celebrations = uiManagerPrefab.GetComponentsInChildren<HighScoreCelebrationUI>(true);
            Assert.AreEqual(2, celebrations.Length, "Both WinPanelEACHlevel and WinPanelALLlevels should have HighScoreCelebrationUI.");

            HashSet<ScoreResultEventChannelSO> wiredChannels = new HashSet<ScoreResultEventChannelSO>();
            foreach (HighScoreCelebrationUI celebration in celebrations)
            {
                ScoreResultEventChannelSO channel = GetField<ScoreResultEventChannelSO>(celebration, "_scoreResultChannel");
                Assert.IsNotNull(channel, $"HighScoreCelebrationUI on {celebration.gameObject.name} must wire _scoreResultChannel.");
                wiredChannels.Add(channel);
                Assert.IsNotNull(GetField<TMP_Text>(celebration, "_scoreText"));
                Assert.IsNotNull(GetField<RectTransform>(celebration, "_bannerContainer"));
                Assert.IsNotNull(GetField<Image>(celebration, "_scoreGlowImage"));
                Assert.IsNotNull(GetField<UIParticleBurst>(celebration, "_particleBurst"));
            }

            Assert.IsTrue(wiredChannels.Contains(smLevelChannel), "WinPanelEACHlevel must subscribe to OnLevelScoreCalculated.");
            Assert.IsTrue(wiredChannels.Contains(smOverallChannel), "WinPanelALLlevels must subscribe to OnOverallScoreCalculated.");

            LeaderboardUI[] leaderboards = uiManagerPrefab.GetComponentsInChildren<LeaderboardUI>(true);
            Assert.AreEqual(2, leaderboards.Length);

            foreach (LeaderboardUI lb in leaderboards)
            {
                ScrollRect sr = GetField<ScrollRect>(lb, "scrollRect");
                Assert.IsNotNull(sr, "LeaderboardUI must reference ScrollRect.");
                Assert.IsNotNull(sr.content, "ScrollRect must reference Content.");
                Assert.IsNotNull(sr.content.GetComponent<ContentSizeFitter>(), "Content must have ContentSizeFitter.");
            }

            LeaderboardUI menuLb = panelPrefab.GetComponentInChildren<LeaderboardUI>(true);
            Assert.IsNotNull(menuLb);
            ScrollRect menuScroll = GetField<ScrollRect>(menuLb, "scrollRect");
            Assert.IsNotNull(menuScroll);
            Assert.IsNotNull(menuScroll.content.GetComponent<ContentSizeFitter>());
        }

        [Test]
        public void RankUpdateInfo_DetectsRankUpOnlyWhenNumericRankImproves()
        {
            OnlineLeaderboardManager.RankUpdateInfo improved = new OnlineLeaderboardManager.RankUpdateInfo("Level_1", 14, 8);
            Assert.IsTrue(improved.IsRankUp);
            Assert.IsFalse(improved.HasConsumed);

            OnlineLeaderboardManager.RankUpdateInfo unchanged = new OnlineLeaderboardManager.RankUpdateInfo("Level_1", 8, 8);
            Assert.IsFalse(unchanged.IsRankUp);

            OnlineLeaderboardManager.RankUpdateInfo worse = new OnlineLeaderboardManager.RankUpdateInfo("Level_1", 4, 10);
            Assert.IsFalse(worse.IsRankUp);

            OnlineLeaderboardManager.RankUpdateInfo firstEntry = new OnlineLeaderboardManager.RankUpdateInfo("Level_1", -1, 3);
            Assert.IsFalse(firstEntry.IsRankUp);

            improved.MarkConsumed();
            Assert.IsTrue(improved.HasConsumed);
        }

        [Test]
        public void ScoreFormatting_MatchesSubmittedMilliseconds()
        {
            Assert.AreEqual("00:00:000", ScoreManager.FormatMilliseconds(0));
            Assert.AreEqual("00:24:385", ScoreManager.FormatMilliseconds(24385));
            Assert.AreEqual("01:05:009", ScoreManager.FormatMilliseconds(65009));
            Assert.AreEqual("--:--:---", ScoreManager.FormatMilliseconds(-1));
        }

        [Test]
        public void AutoScrollMath_HandlesTopMiddleBottomAndShortLists()
        {
            float top = LeaderboardUI.CalculateNormalizedScrollForTopDistance(90f, 2000f, 600f);
            Assert.AreEqual(1f, top, 0.001f);

            float middle = LeaderboardUI.CalculateNormalizedScrollForTopDistance(1000f, 2000f, 600f);
            Assert.AreEqual(0.5f, middle, 0.001f);

            float bottom = LeaderboardUI.CalculateNormalizedScrollForTopDistance(1950f, 2000f, 600f);
            Assert.AreEqual(0f, bottom, 0.001f);

            float shortList = LeaderboardUI.CalculateNormalizedScrollForTopDistance(250f, 400f, 600f);
            Assert.AreEqual(1f, shortList, 0.001f);
        }

        [Test]
        public void RankUpInstantScroll_KeepsOldAndNewVisibleWhenTheyFitAndKeepsOldVisibleWhenFar()
        {
            const float contentHeight = 2400f;
            const float viewportHeight = 600f;
            const float rowHeight = 94f;
            const float scrollable = contentHeight - viewportHeight;

            // Nearby climb: both old (1200) and new (900) fit in 600px viewport.
            float nearbyNorm = LeaderboardUI.CalculateRankUpNormalizedScroll(1200f, 900f, rowHeight, contentHeight, viewportHeight);
            float nearbyTopOffset = (1f - nearbyNorm) * scrollable;
            Assert.LessOrEqual(nearbyTopOffset, 900f - (rowHeight * 0.5f) + 0.5f, "New rank should be inside viewport.");
            Assert.GreaterOrEqual(nearbyTopOffset + viewportHeight, 1200f + (rowHeight * 0.5f) - 0.5f, "Old rank should be inside viewport.");

            // Far climb: old rank (2100) is far outside initial top viewport [0..600], new rank is 200.
            float farNorm = LeaderboardUI.CalculateRankUpNormalizedScroll(2100f, 200f, rowHeight, contentHeight, viewportHeight);
            float farTopOffset = (1f - farNorm) * scrollable;
            Assert.LessOrEqual(farTopOffset, 2100f - (rowHeight * 0.5f) + 0.5f, "Old rank top should be inside viewport.");
            Assert.GreaterOrEqual(farTopOffset + viewportHeight, 2100f + (rowHeight * 0.5f) - 0.5f, "Old rank bottom should be inside viewport.");

            // Short list: fits completely in viewport.
            float shortNorm = LeaderboardUI.CalculateRankUpNormalizedScroll(320f, 120f, rowHeight, 450f, viewportHeight);
            Assert.AreEqual(1f, shortNorm, 0.001f);
        }

        [Test]
        public void RankUpFollowScroll_FollowsUpwardWithoutEverExitingViewportOrScrollingDown()
        {
            const float contentHeight = 4000f;
            const float viewportHeight = 600f;
            const float rowHeight = 94f;
            const float scrollable = contentHeight - viewportHeight;
            const float oldDist = 3800f;
            const float newDist = 190f;

            float norm = LeaderboardUI.CalculateRankUpNormalizedScroll(oldDist, newDist, rowHeight, contentHeight, viewportHeight);
            float initialNorm = norm;
            bool stayedInitialBeforeSafeZone = false;
            bool scrolledUpwardInSync = false;

            const int steps = 60;
            for (int step = 0; step <= steps; step++)
            {
                float t = (float)step / steps;
                float eased = t < 0.5f
                    ? 4f * t * t * t
                    : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

                float currentRow = Mathf.LerpUnclamped(oldDist, newDist, eased);
                float nextNorm = LeaderboardUI.CalculateRankUpFollowNormalizedScroll(norm, currentRow, rowHeight, contentHeight, viewportHeight);

                Assert.GreaterOrEqual(nextNorm, norm - 0.0001f, $"Scroll moved downward at step {step}.");
                norm = nextNorm;

                if (step > 0 && step < 10 && Mathf.Approximately(norm, initialNorm))
                {
                    stayedInitialBeforeSafeZone = true;
                }

                if (norm > initialNorm + 0.05f)
                {
                    scrolledUpwardInSync = true;
                }

                float topOffset = (1f - norm) * scrollable;
                Assert.LessOrEqual(topOffset, currentRow - (rowHeight * 0.5f) + 0.5f, $"Row top exited viewport at step {step}.");
                Assert.GreaterOrEqual(topOffset + viewportHeight, currentRow + (rowHeight * 0.5f) - 0.5f, $"Row bottom exited viewport at step {step}.");
            }

            Assert.IsTrue(stayedInitialBeforeSafeZone, "Row should visibly climb before follow scroll engages.");
            Assert.IsTrue(scrolledUpwardInSync, "ScrollRect should scroll upward with the climbing row on long climbs.");
        }

        [Test]
        public void HighScoreCelebration_NonNewBestDisplaysExactScoreWithoutCelebration()
        {
            GameObject uiManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UI_MANAGER_PREFAB_PATH);
            GameObject instance = Object.Instantiate(uiManagerPrefab);

            try
            {
                HighScoreCelebrationUI celebration = instance.GetComponentInChildren<HighScoreCelebrationUI>(true);
                Assert.IsNotNull(celebration);

                celebration.Play(18.425f, false);

                TMP_Text scoreText = GetField<TMP_Text>(celebration, "_scoreText");
                RectTransform banner = GetField<RectTransform>(celebration, "_bannerContainer");
                Image glow = GetField<Image>(celebration, "_scoreGlowImage");

                Assert.AreEqual("00:18:425", scoreText.text);
                Assert.IsFalse(banner.gameObject.activeSelf);
                Assert.IsFalse(glow.gameObject.activeSelf);
                Assert.IsFalse(celebration.IsPlaying);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void ScoreResultEventChannel_ReplaysBufferedPayloadWhenInactiveCelebrationPanelEnables()
        {
            GameObject uiManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UI_MANAGER_PREFAB_PATH);
            GameObject instance = Object.Instantiate(uiManagerPrefab);
            ScoreResultEventChannelSO tempChannel = ScriptableObject.CreateInstance<ScoreResultEventChannelSO>();

            try
            {
                HighScoreCelebrationUI celebration = instance.GetComponentInChildren<HighScoreCelebrationUI>(true);
                Assert.IsNotNull(celebration);
                Assert.IsFalse(celebration.gameObject.activeSelf, "Win panel should start inactive.");

                FieldInfo channelField = typeof(HighScoreCelebrationUI).GetField("_scoreResultChannel", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo onEnableMethod = typeof(HighScoreCelebrationUI).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo onDisableMethod = typeof(HighScoreCelebrationUI).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(channelField);
                Assert.IsNotNull(onEnableMethod);
                Assert.IsNotNull(onDisableMethod);

                channelField.SetValue(celebration, tempChannel);

                // 1. Raise while panel is still inactive (mirrors ScoreManager finishing before UIManager opens panel)
                tempChannel.RaiseEvent(42.125f, false);
                Assert.IsTrue(tempChannel.HasLatestResult);

                // 2. Activate panel; in EditMode Unity does not auto-invoke MonoBehaviour.OnEnable, so invoke it explicitly
                celebration.gameObject.SetActive(true);
                onEnableMethod.Invoke(celebration, null);

                TMP_Text scoreText = GetField<TMP_Text>(celebration, "_scoreText");
                Assert.AreEqual("00:42:125", scoreText.text);
                Assert.IsFalse(celebration.IsPlaying);

                // 3. Verify live event push while subscribed
                tempChannel.RaiseEvent(15.5f, false);
                Assert.AreEqual("00:15:500", scoreText.text);

                // 4. Verify OnDisable cleanly unsubscribes from the ScriptableObject channel
                onDisableMethod.Invoke(celebration, null);
                celebration.gameObject.SetActive(false);
                tempChannel.RaiseEvent(99f, false);
                Assert.AreEqual("00:15:500", scoreText.text);
            }
            finally
            {
                Object.DestroyImmediate(tempChannel);
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void LeaderboardUI_HighlightsPlayerRowByPlayerIdRegardlessOfIndex()
        {
            GameObject uiManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UI_MANAGER_PREFAB_PATH);
            GameObject instance = Object.Instantiate(uiManagerPrefab);

            try
            {
                LeaderboardUI leaderboardUI = instance.GetComponentInChildren<LeaderboardUI>(true);
                Assert.IsNotNull(leaderboardUI);

                List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
                for (int i = 0; i < 12; i++)
                {
                    entries.Add(new LeaderboardEntry($"player_{i}", $"Player{i}#000{i}", i, 10000 + i * 500));
                }

                LeaderboardScoresPage page = new LeaderboardScoresPage(0, 12, 12, entries);
                leaderboardUI.PresentLeaderboard(page, null, "player_7");

                Assert.AreEqual(12, leaderboardUI.SpawnedEntries.Count);
                for (int i = 0; i < leaderboardUI.SpawnedEntries.Count; i++)
                {
                    bool expectedHighlight = i == 7;
                    Assert.AreEqual(expectedHighlight, leaderboardUI.SpawnedEntries[i].IsHighlighted);
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static T GetField<T>(object target, string fieldName) where T : class
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            return field != null ? field.GetValue(target) as T : null;
        }
    }
}
#endif
