using UnityEditor;
using UnityEngine;

namespace Iterations.Core
{
    /// <summary>
    /// Unity Editor menu shortcuts under Tools > Onboarding for resetting and inspecting first-time flags.
    /// </summary>
    public static class OnboardingPrefsMenu
    {
        [MenuItem("Tools/Onboarding/Reset Full First-Time Flow (Intro + Tutorial + Name)", false, 10)]
        public static void ResetFullFirstTimeFlow()
        {
            OnboardingPrefs.ResetFullFirstTimeFlow();
            Debug.Log("[OnboardingPrefs] Reset IntroWatched, TutorialCompleted, and saved PlayerName.");
        }

        [MenuItem("Tools/Onboarding/Reset Intro & Tutorial Flags (Keep Saved Name)", false, 11)]
        public static void ResetOnboardingFlagsOnly()
        {
            OnboardingPrefs.Reset();
            Debug.Log("[OnboardingPrefs] Reset IntroWatched and TutorialCompleted (kept saved PlayerName).");
        }

        [MenuItem("Tools/Onboarding/Reset Tutorial Flag & Name (Keep Cutscene Skippable)", false, 12)]
        public static void ResetTutorialAndNameOnly()
        {
            OnboardingPrefs.ResetTutorialOnly();
            PlayerPrefs.DeleteKey(UGSManager.PlayerNameKey);
            PlayerPrefs.Save();
            Debug.Log("[OnboardingPrefs] Reset TutorialCompleted and saved PlayerName (IntroWatched kept).");
        }

        [MenuItem("Tools/Onboarding/Mark Onboarding Completed (Test Repeat Flow)", false, 25)]
        public static void MarkOnboardingCompleted()
        {
            OnboardingPrefs.MarkTutorialCompleted();
            Debug.Log("[OnboardingPrefs] Marked IntroWatched and TutorialCompleted as completed.");
        }

        [MenuItem("Tools/Onboarding/Log Current Onboarding Status", false, 40)]
        public static void LogCurrentStatus()
        {
            bool hasSavedName = PlayerPrefs.HasKey(UGSManager.PlayerNameKey);
            string savedName = hasSavedName ? PlayerPrefs.GetString(UGSManager.PlayerNameKey) : "<none>";

            Debug.Log(
                $"[OnboardingPrefs] IsFirstTime: {OnboardingPrefs.IsFirstTime} | " +
                $"HasWatchedIntro: {OnboardingPrefs.HasWatchedIntro} | " +
                $"HasCompletedTutorial: {OnboardingPrefs.HasCompletedTutorial} | " +
                $"Saved PlayerName: {savedName}");
        }
    }
}
