#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Reflection;
using LightSide;
using NUnit.Framework;
using Unity.Services.Leaderboards.Models;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Iterations.Core;

namespace Iterations.UI
{
    public class LevelDetailsLeaderboardTests
    {
        private const string LEVEL_DETAILS_PANEL_PREFAB_PATH = "Assets/_Project/LeaderBoard/Prefabs/LevelDetailsPanel.prefab";
        private const string LEADERBOARD_ROW_PREFAB_PATH = "Assets/_Project/LeaderBoard/Prefabs/LeaderboardRow.prefab";

        [Test]
        public void FormatLevelDisplayTitle_ExtractsLevelNumberAndSupportsCustomTitle()
        {
            Assert.AreEqual("المرحلة 1", LevelDetailsLeaderboardUI.FormatLevelDisplayTitle("Level_1"));
            Assert.AreEqual("المرحلة 10", LevelDetailsLeaderboardUI.FormatLevelDisplayTitle("Level_10_"));
            Assert.AreEqual("المرحلة 12", LevelDetailsLeaderboardUI.FormatLevelDisplayTitle("Level_12"));
            Assert.AreEqual("Custom Title", LevelDetailsLeaderboardUI.FormatLevelDisplayTitle("Level_3", "المرحلة {0}", "Custom Title"));
            Assert.AreEqual("Tutorial", LevelDetailsLeaderboardUI.FormatLevelDisplayTitle("Tutorial"));
        }

        [Test]
        public void OnlineLeaderboardManager_ResolvesRankedLevelIdsOnly()
        {
            GameObject go = new GameObject("TestOnlineLeaderboardManager");
            OnlineLeaderboardManager manager = go.AddComponent<OnlineLeaderboardManager>();

            try
            {
                Assert.IsTrue(manager.HasLevelLeaderboard("Level_1"));
                Assert.AreEqual("Level_1", manager.GetLeaderboardIdForLevel("Level_1"));
                Assert.IsTrue(manager.HasLevelLeaderboard("Level_12"));
                Assert.AreEqual("Level_12", manager.GetLeaderboardIdForLevel("Level_12"));

                Assert.IsFalse(manager.HasLevelLeaderboard("Tutorial"));
                Assert.IsNull(manager.GetLeaderboardIdForLevel("Tutorial"));
                Assert.IsFalse(manager.HasLevelLeaderboard(string.Empty));
                Assert.IsNull(manager.GetLeaderboardIdForLevel(null));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LevelSelectionButton_RespectsUnlockRulesAndPreventsLockedSelection()
        {
            const string testScene = "Level_Test_99";
            PlayerPrefs.DeleteKey(testScene);

            GameObject go = new GameObject("TestLevelButton", typeof(RectTransform), typeof(Image), typeof(Button));
            LevelSelectionButton levelButton = go.AddComponent<LevelSelectionButton>();
            Button button = go.GetComponent<Button>();

            try
            {
                SetField(levelButton, "levelSceneName", testScene);
                SetField(levelButton, "isUnlockedByDefault", false);
                levelButton.CheckUnlockStatus();

                Assert.IsFalse(levelButton.IsUnlocked());
                Assert.IsFalse(button.interactable);

                PlayerPrefs.SetInt(testScene, 1);
                levelButton.CheckUnlockStatus();

                Assert.IsTrue(levelButton.IsUnlocked());
                Assert.IsTrue(button.interactable);
            }
            finally
            {
                PlayerPrefs.DeleteKey(testScene);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LeaderboardUI_SwitchingAndEmptyStates_ClearPreviousEntriesCleanly()
        {
            GameObject rowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LEADERBOARD_ROW_PREFAB_PATH);
            Assert.IsNotNull(rowPrefab, "LeaderboardRow.prefab must exist.");

            GameObject root = new GameObject("TestLeaderboardRoot", typeof(RectTransform));
            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(root.transform);

            GameObject loadingPanel = new GameObject("LoadingPanel");
            loadingPanel.transform.SetParent(root.transform);
            GameObject emptyPanel = new GameObject("EmptyPanel");
            emptyPanel.transform.SetParent(root.transform);
            GameObject errorPanel = new GameObject("ErrorPanel");
            errorPanel.transform.SetParent(root.transform);

            LeaderboardUI leaderboardUI = root.AddComponent<LeaderboardUI>();
            SetField(leaderboardUI, "leaderboardPanel", root);
            SetField(leaderboardUI, "entriesContainer", content.transform);
            SetField(leaderboardUI, "entryPrefab", rowPrefab);
            SetField(leaderboardUI, "loadingPanel", loadingPanel);
            SetField(leaderboardUI, "emptyPanel", emptyPanel);
            SetField(leaderboardUI, "errorPanel", errorPanel);
            leaderboardUI.SetLoadOnEnable(false);

            try
            {
                List<LeaderboardEntry> level1Entries = new List<LeaderboardEntry>
                {
                    new LeaderboardEntry("p1", "Alice#0001", 0, 11000),
                    new LeaderboardEntry("p2", "Bob#0002", 1, 12500),
                    new LeaderboardEntry("p3", "Cara#0003", 2, 14000)
                };

                leaderboardUI.PresentLeaderboard(new LeaderboardScoresPage(0, 3, 3, level1Entries), null, "p2");
                Assert.AreEqual(3, leaderboardUI.SpawnedEntries.Count);
                Assert.IsFalse(leaderboardUI.IsEmptyVisible);
                Assert.IsTrue(leaderboardUI.SpawnedEntries[1].IsHighlighted);

                List<LeaderboardEntry> level2Entries = new List<LeaderboardEntry>
                {
                    new LeaderboardEntry("p9", "Zed#0009", 0, 9500)
                };

                leaderboardUI.PresentLeaderboard(new LeaderboardScoresPage(0, 1, 1, level2Entries), null, "p2");
                Assert.AreEqual(1, leaderboardUI.SpawnedEntries.Count);
                Assert.AreEqual("p9", leaderboardUI.SpawnedEntries[0].PlayerId);
                Assert.IsFalse(leaderboardUI.IsEmptyVisible);

                leaderboardUI.PresentLeaderboard(new LeaderboardScoresPage(0, 0, 0, new List<LeaderboardEntry>()));
                Assert.AreEqual(0, leaderboardUI.SpawnedEntries.Count);
                Assert.IsTrue(leaderboardUI.IsEmptyVisible);

                leaderboardUI.ClearAndReset();
                Assert.AreEqual(0, leaderboardUI.SpawnedEntries.Count);
                Assert.IsFalse(leaderboardUI.IsEmptyVisible);
                Assert.IsFalse(leaderboardUI.IsErrorVisible);
                Assert.IsFalse(leaderboardUI.IsLoading);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MainMenuManager_OpenLevelDetailsAndBack_PreservesPanelFlow()
        {
            GameObject managerGo = new GameObject("TestMainMenuManager");
            MainMenuManager menuManager = managerGo.AddComponent<MainMenuManager>();

            GameObject mainPanel = new GameObject("MainPanel");
            GameObject soloPanel = new GameObject("SoloPanel");
            GameObject detailsPanel = new GameObject("DetailsPanel");
            GameObject playBtnGo = new GameObject("PlayBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            GameObject backBtnGo = new GameObject("BackBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            playBtnGo.transform.SetParent(detailsPanel.transform);
            backBtnGo.transform.SetParent(detailsPanel.transform);

            LevelDetailsLeaderboardUI detailsUI = detailsPanel.AddComponent<LevelDetailsLeaderboardUI>();
            SetField(detailsUI, "_panelRoot", detailsPanel);
            SetField(detailsUI, "_playButton", playBtnGo.GetComponent<Button>());
            SetField(detailsUI, "_backButton", backBtnGo.GetComponent<Button>());
            SetField(detailsUI, "_mainMenuManager", menuManager);

            SetField(menuManager, "mainPanel", mainPanel);
            SetField(menuManager, "soloPanel", soloPanel);
            SetField(menuManager, "levelDetailsPanel", detailsPanel);
            SetField(menuManager, "levelDetailsLeaderboardUI", detailsUI);

            MethodInfo awakeMethod = typeof(MainMenuManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            awakeMethod.Invoke(menuManager, null);

            try
            {
                menuManager.OnSoloPressed();
                Assert.IsTrue(soloPanel.activeSelf);
                Assert.IsFalse(detailsPanel.activeSelf);

                menuManager.OpenLevelDetails("Level_3");
                Assert.IsFalse(soloPanel.activeSelf);
                Assert.IsTrue(detailsPanel.activeSelf);
                Assert.AreEqual("Level_3", detailsUI.SelectedLevelSceneName);

                menuManager.OnLevelDetailsBackPressed();
                Assert.IsFalse(detailsPanel.activeSelf);
                Assert.IsTrue(soloPanel.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(managerGo);
                Object.DestroyImmediate(mainPanel);
                Object.DestroyImmediate(soloPanel);
                Object.DestroyImmediate(detailsPanel);
            }
        }

        [Test]
        public void LevelDetailsPanelPrefab_HasRequiredUIAndScriptWiring()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LEVEL_DETAILS_PANEL_PREFAB_PATH);
            Assert.IsNotNull(prefab, "LevelDetailsPanel.prefab should exist at " + LEVEL_DETAILS_PANEL_PREFAB_PATH);

            LevelDetailsLeaderboardUI detailsUI = prefab.GetComponent<LevelDetailsLeaderboardUI>();
            Assert.IsNotNull(detailsUI, "LevelDetailsPanel.prefab must have LevelDetailsLeaderboardUI.");
            Assert.IsNotNull(GetField<UniText>(detailsUI, "_levelTitleText"), "Level title UniText must be wired.");
            Assert.IsNotNull(GetField<LeaderboardUI>(detailsUI, "_leaderboardUI"), "LeaderboardUI must be wired.");
            Assert.IsNotNull(GetField<Button>(detailsUI, "_playButton"), "Play button must be wired.");
            Assert.IsNotNull(GetField<Button>(detailsUI, "_backButton"), "Back button must be wired.");

            LeaderboardUI lb = GetField<LeaderboardUI>(detailsUI, "_leaderboardUI");
            Assert.IsFalse(GetField<bool>(lb, "isOverallLeaderboard"), "LevelDetails LeaderboardUI must not be overall.");
            Assert.IsFalse(GetField<bool>(lb, "loadOnEnable"), "LevelDetails LeaderboardUI should wait for explicit level selection.");
            Assert.IsNotNull(GetField<GameObject>(lb, "errorPanel"), "Error panel must be wired.");
            Assert.IsNotNull(GetField<GameObject>(lb, "loadingPanel"), "Loading panel must be wired.");
            Assert.IsNotNull(GetField<GameObject>(lb, "emptyPanel"), "Empty panel must be wired.");
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}");
            field.SetValue(target, value);
        }

        private static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}");
            return (T)field.GetValue(target);
        }
    }
}
#endif
