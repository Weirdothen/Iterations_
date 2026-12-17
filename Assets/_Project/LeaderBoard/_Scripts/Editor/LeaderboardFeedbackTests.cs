#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Reflection;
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
        private const string LEADERBOARD_ROW_PREFAB_PATH = "Assets/_Project/LeaderBoard/Prefabs/LeaderboardRow.prefab";
        private const string LEADERBOARD_PANEL_PREFAB_PATH = "Assets/_Project/LeaderBoard/Prefabs/Leaderboard panel.prefab";

        [Test]
        public void Prefabs_HaveAllRequiredFeedbackReferencesWired()
        {
            GameObject uiManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UI_MANAGER_PREFAB_PATH);
            GameObject rowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LEADERBOARD_ROW_PREFAB_PATH);
            GameObject panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LEADERBOARD_PANEL_PREFAB_PATH);

            Assert.IsNotNull(uiManagerPrefab, "UIManager.prefab should load.");
            Assert.IsNotNull(rowPrefab, "LeaderboardRow.prefab should load.");
            Assert.IsNotNull(panelPrefab, "Leaderboard panel.prefab should load.");

            LeaderBoardEntryUI entryUI = rowPrefab.GetComponent<LeaderBoardEntryUI>();
            Assert.IsNotNull(entryUI, "LeaderboardRow.prefab must have LeaderBoardEntryUI.");
            Assert.IsNotNull(GetField<Image>(entryUI, "_highlightBackground"));
            Assert.IsNotNull(GetField<Image>(entryUI, "_highlightBorder"));
            Assert.IsNotNull(GetField<Image>(entryUI, "_highlightGlow"));

            HighScoreCelebrationUI[] celebrations = uiManagerPrefab.GetComponentsInChildren<HighScoreCelebrationUI>(true);
            Assert.AreEqual(2, celebrations.Length, "Both WinPanelEACHlevel and WinPanelALLlevels should have HighScoreCelebrationUI.");

            foreach (HighScoreCelebrationUI celebration in celebrations)
            {
                Assert.IsNotNull(GetField<TMP_Text>(celebration, "_scoreText"));
                Assert.IsNotNull(GetField<RectTransform>(celebration, "_bannerContainer"));
                Assert.IsNotNull(GetField<Image>(celebration, "_scoreGlowImage"));
                Assert.IsNotNull(GetField<UIParticleBurst>(celebration, "_particleBurst"));
            }

            LeaderboardUI[] leaderboards = uiManagerPrefab.GetComponentsInChildren<LeaderboardUI>(true);
            Assert.AreEqual(2, leaderboards.Length);

            foreach (LeaderboardUI lb in leaderboards)
            {
                ScrollRect sr = GetField<ScrollRect>(lb, "scrollRect");
                Assert.IsNotNull(sr, "LeaderboardUI must reference ScrollRect.");
                Assert.IsNotNull(sr.content, "ScrollRect must reference Content.");
                Assert.IsNotNull(sr.content.GetComponent<ContentSizeFitter>(), "Content must have ContentSizeFitter.");
                Assert.IsNotNull(GetField<RectTransform>(lb, "rankUpBanner"), "LeaderboardUI must reference rankUpBanner.");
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
