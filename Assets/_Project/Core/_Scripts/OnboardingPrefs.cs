using UnityEngine;

namespace Iterations.Core
{
    /// <summary>
    /// Centralizes PlayerPrefs persistence for first-time intro playback and tutorial completion.
    /// </summary>
    public static class OnboardingPrefs
    {
        private const string INTRO_WATCHED_KEY = "IntroWatched";
        private const string TUTORIAL_COMPLETED_KEY = "TutorialCompleted";

        public static bool HasWatchedIntro => PlayerPrefs.GetInt(INTRO_WATCHED_KEY, 0) == 1;
        public static bool HasCompletedTutorial => PlayerPrefs.GetInt(TUTORIAL_COMPLETED_KEY, 0) == 1;
        public static bool IsFirstTime => !HasCompletedTutorial;

        /// <summary>
        /// Flags that the intro and cutscene have been watched at least once, unlocking cutscene skipping.
        /// </summary>
        public static void MarkIntroWatched()
        {
            PlayerPrefs.SetInt(INTRO_WATCHED_KEY, 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Flags that the player has completed the first-time tutorial flow (including saving their player name).
        /// </summary>
        public static void MarkTutorialCompleted()
        {
            PlayerPrefs.SetInt(INTRO_WATCHED_KEY, 1);
            PlayerPrefs.SetInt(TUTORIAL_COMPLETED_KEY, 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Clears both IntroWatched and TutorialCompleted flags.
        /// </summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(INTRO_WATCHED_KEY);
            PlayerPrefs.DeleteKey(TUTORIAL_COMPLETED_KEY);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Clears only the TutorialCompleted flag while keeping IntroWatched so the cutscene stays skippable.
        /// </summary>
        public static void ResetTutorialOnly()
        {
            PlayerPrefs.DeleteKey(TUTORIAL_COMPLETED_KEY);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Resets IntroWatched, TutorialCompleted, and the saved PlayerName so the full first-time flow
        /// (including the tutorial name input prompt) runs again without deleting level scores.
        /// </summary>
        public static void ResetFullFirstTimeFlow()
        {
            PlayerPrefs.DeleteKey(INTRO_WATCHED_KEY);
            PlayerPrefs.DeleteKey(TUTORIAL_COMPLETED_KEY);
            PlayerPrefs.DeleteKey(UGSManager.PlayerNameKey);
            PlayerPrefs.Save();
        }
    }
}
