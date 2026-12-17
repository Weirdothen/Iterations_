using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using LightSide;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using UnityEngine.UI;

namespace Iterations.Core
{
    public class LeaderboardUI : MonoBehaviour
    {
        //TODO(Menna: Follow C# Guide)

        private const int NEARBY_RANK_SPAN = 6;

        [Header("Error Message")]
        [SerializeField] private GameObject errorPanel;

        [Header("Main UI")]
        [SerializeField] private GameObject leaderboardPanel;

        [Header("Entries")]
        [SerializeField] private Transform entriesContainer;
        [SerializeField] private GameObject entryPrefab;

        [Header("Scroll & Rank-Up Animation")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform rankUpBanner;
        [SerializeField] private UniText rankUpBannerText;
        [SerializeField] private string rankUpBannerFormat = "RANK UP!  #{0} \u2192 #{1}";
        [SerializeField] private float autoScrollDuration = 0.65f;
        [SerializeField] private float rankUpMoveDuration = 0.95f;
        [SerializeField] private Ease scrollEase = Ease.InOutCubic;
        [SerializeField] private float introWaitTimeout = 2.6f;

        [SerializeField] private bool isOverallLeaderboard;

        private readonly List<LeaderBoardEntryUI> _spawnedEntries = new List<LeaderBoardEntryUI>();
        private int requestId = 0;
        private Coroutine _presentationCoroutine;
        private Tween _scrollTween;
        private VerticalLayoutGroup _verticalLayoutGroup;
        private ContentSizeFitter _contentSizeFitter;
        private CanvasGroup _rankUpBannerCanvasGroup;
        private CanvasGroup _panelCanvasGroup;
        private bool _isAnimatingRankUp;
        private int _activeRankUpPlayerIndex = -1;

        public IReadOnlyList<LeaderBoardEntryUI> SpawnedEntries => _spawnedEntries;

        private void Awake()
        {
            if (errorPanel != null)
                errorPanel.SetActive(false);

            EnsureScrollLayoutSetup();
            HideRankUpBannerImmediate();
        }

        private void OnEnable()
        {
            if (OnlineLeaderboardManager.Instance != null)
            {
                OnlineLeaderboardManager.Instance.OnInternetRestored += ShowLeaderboard;
            }

            ShowLeaderboard();
        }

        private void OnDisable()
        {
            if (OnlineLeaderboardManager.Instance != null)
            {
                OnlineLeaderboardManager.Instance.OnInternetRestored -= ShowLeaderboard;
            }

            requestId++;
            StopPresentationAndRestoreLayout();
        }

        public async void ShowLeaderboard()
        {
            Debug.Log("[LeaderboardUI] ShowLeaderboard CALLED");

            if (leaderboardPanel == null || entriesContainer == null || entryPrefab == null)
            {
                Debug.LogError(
                    "[LeaderboardUI] Missing Inspector references " +
                    "(leaderboardPanel / entriesContainer / entryPrefab)."
                );
                return;
            }

            EnsureScrollLayoutSetup();
            StopPresentationAndRestoreLayout();

            int thisRequest = ++requestId;

            leaderboardPanel.SetActive(true);

            ClearEntries();

            HideError();

            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                ShowError("No internet connection. Please check your connection and try again.");
                return;
            }

            if (OnlineLeaderboardManager.Instance == null)
            {
                Debug.LogError(
                    "[LeaderboardUI] OnlineLeaderboardManager not found."
                );
                return;
            }

            LeaderboardScoresPage leaderboard;
            string leaderboardId;

            if (isOverallLeaderboard)
            {
                Debug.Log("[LeaderboardUI] Loading OVERALL leaderboard.");
                leaderboardId = OnlineLeaderboardManager.Instance.OverallLeaderboardKey;

                leaderboard = await OnlineLeaderboardManager.Instance
                    .GetOverallLeaderboard();
            }
            else
            {
                Debug.Log("[LeaderboardUI] Loading CURRENT LEVEL leaderboard.");
                leaderboardId = OnlineLeaderboardManager.Instance.CurrentLevelLeaderboardId;

                leaderboard = await OnlineLeaderboardManager.Instance
                    .GetCurrentLevelLeaderboard();
            }

            if (thisRequest != requestId || !gameObject.activeInHierarchy)
            {
                Debug.Log("[LeaderboardUI] Stale request, discarding results.");
                return;
            }

            if (leaderboard == null)
            {
                ShowError("Couldn't load leaderboard. Please check your internet connection and try again.");
                return;
            }

            Debug.Log(
                $"[LeaderboardUI] Leaderboard loaded! Entries: {leaderboard.Results.Count}"
            );

            OnlineLeaderboardManager.RankUpdateInfo rankUpdate =
                OnlineLeaderboardManager.Instance.GetPendingRankUpdate(leaderboardId);

            PresentLeaderboard(leaderboard, rankUpdate);
        }

        public void PresentLeaderboard(
            LeaderboardScoresPage leaderboard,
            OnlineLeaderboardManager.RankUpdateInfo rankUpdate = null,
            string playerIdOverride = null)
        {
            if (leaderboard == null || entriesContainer == null || entryPrefab == null)
            {
                return;
            }

            EnsureScrollLayoutSetup();
            StopPresentationAndRestoreLayout();
            ClearEntries();

            string currentPlayerId = !string.IsNullOrEmpty(playerIdOverride)
                ? playerIdOverride
                : ResolveCurrentPlayerId();

            LeaderBoardEntryUI playerRow = null;
            int playerIndex = -1;

            if (leaderboard.Results != null)
            {
                for (int i = 0; i < leaderboard.Results.Count; i++)
                {
                    LeaderboardEntry entry = leaderboard.Results[i];
                    if (entry == null)
                    {
                        continue;
                    }

                    bool isCurrentPlayer = IsCurrentPlayerEntry(entry, currentPlayerId);
                    LeaderBoardEntryUI entryUI = CreateEntry(entry, isCurrentPlayer);

                    if (entryUI != null)
                    {
                        _spawnedEntries.Add(entryUI);
                        if (isCurrentPlayer && playerRow == null)
                        {
                            playerRow = entryUI;
                            playerIndex = _spawnedEntries.Count - 1;
                        }
                    }
                }
            }

            ForceRebuildContentLayout();

            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            _presentationCoroutine = StartCoroutine(
                PresentLeaderboardRoutine(playerRow, playerIndex, rankUpdate)
            );
        }

        public void HideLeaderboard()
        {
            StopPresentationAndRestoreLayout();

            if (leaderboardPanel != null)
                leaderboardPanel.SetActive(false);
        }

        public float CalculateNormalizedScrollTarget(RectTransform targetRow)
        {
            if (scrollRect == null || targetRow == null || scrollRect.content == null)
            {
                return 1f;
            }

            RectTransform content = scrollRect.content;
            RectTransform viewport = scrollRect.viewport != null
                ? scrollRect.viewport
                : scrollRect.GetComponent<RectTransform>();

            if (viewport == null)
            {
                return 1f;
            }

            float contentHeight = content.rect.height;
            float viewportHeight = viewport.rect.height;
            float scrollableHeight = contentHeight - viewportHeight;

            if (scrollableHeight <= 0.5f)
            {
                return 1f;
            }

            Vector3 rowCenterWorld = targetRow.TransformPoint(targetRow.rect.center);
            Vector3 rowCenterInContent = content.InverseTransformPoint(rowCenterWorld);
            float distanceFromTop = content.rect.yMax - rowCenterInContent.y;

            return CalculateNormalizedScrollForTopDistance(distanceFromTop, contentHeight, viewportHeight);
        }

        public static float CalculateNormalizedScrollForTopDistance(
            float distanceFromTop,
            float contentHeight,
            float viewportHeight)
        {
            float scrollableHeight = contentHeight - viewportHeight;
            if (scrollableHeight <= 0.5f)
            {
                return 1f;
            }

            float desiredTopOffset = Mathf.Clamp(
                distanceFromTop - (viewportHeight * 0.5f),
                0f,
                scrollableHeight
            );

            return Mathf.Clamp01(1f - (desiredTopOffset / scrollableHeight));
        }

        private void ShowError(string message)
        {
            if (errorPanel != null)
                errorPanel.SetActive(true);
        }

        private void HideError()
        {
            if (errorPanel != null)
                errorPanel.SetActive(false);
        }

        private LeaderBoardEntryUI CreateEntry(LeaderboardEntry entry, bool isCurrentPlayer)
        {
            GameObject newEntry =
                Instantiate(entryPrefab, entriesContainer);

            LeaderBoardEntryUI entryUI =
                newEntry.GetComponent<LeaderBoardEntryUI>();

            if (entryUI == null)
            {
                Debug.LogError(
                    "[LeaderboardUI] Entry prefab is missing LeaderBoardEntryUI component."
                );
                return null;
            }

            entryUI.Setup(entry, isCurrentPlayer);
            return entryUI;
        }

        private void ClearEntries()
        {
            _spawnedEntries.Clear();

            if (entriesContainer == null)
            {
                return;
            }

            foreach (Transform child in entriesContainer)
            {
                if (child != null)
                {
                    Destroy(child.gameObject);
                }
            }
        }

        private IEnumerator PresentLeaderboardRoutine(
            LeaderBoardEntryUI playerRow,
            int playerIndex,
            OnlineLeaderboardManager.RankUpdateInfo rankUpdate)
        {
            // Wait one frame so VerticalLayoutGroup + ContentSizeFitter finalize row rects.
            yield return null;
            ForceRebuildContentLayout();

            // Wait if an intro animator is still fading the leaderboard in.
            yield return WaitForPanelVisibilityRoutine();

            if (playerRow == null || playerIndex < 0)
            {
                if (scrollRect != null)
                {
                    scrollRect.verticalNormalizedPosition = 1f;
                }

                _presentationCoroutine = null;
                yield break;
            }

            int resolvedNewRank = playerRow.RankIndex >= 0
                ? playerRow.RankIndex
                : (rankUpdate != null ? rankUpdate.NewRank : -1);

            bool isRankUp = rankUpdate != null &&
                !rankUpdate.HasConsumed &&
                rankUpdate.PreviousRank >= 0 &&
                resolvedNewRank >= 0 &&
                resolvedNewRank < rankUpdate.PreviousRank;

            if (rankUpdate != null && !rankUpdate.HasConsumed)
            {
                rankUpdate.MarkConsumed();
            }

            if (isRankUp)
            {
                yield return AnimateRankUpRoutine(
                    playerRow,
                    playerIndex,
                    rankUpdate.PreviousRank,
                    resolvedNewRank
                );
            }
            else
            {
                yield return SmoothScrollToRowRoutine(playerRow.transform as RectTransform, autoScrollDuration);
            }

            _presentationCoroutine = null;
        }

        private IEnumerator WaitForPanelVisibilityRoutine()
        {
            if (_panelCanvasGroup == null && leaderboardPanel != null)
            {
                _panelCanvasGroup = leaderboardPanel.GetComponent<CanvasGroup>();
            }

            float waited = 0f;
            while (_panelCanvasGroup != null && _panelCanvasGroup.alpha < 0.92f && waited < introWaitTimeout)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator SmoothScrollToRowRoutine(RectTransform targetRow, float duration)
        {
            if (scrollRect == null || targetRow == null)
            {
                yield break;
            }

            float targetNormalizedY = CalculateNormalizedScrollTarget(targetRow);
            if (Mathf.Approximately(scrollRect.verticalNormalizedPosition, targetNormalizedY))
            {
                yield break;
            }

            _scrollTween?.Kill();
            bool completed = false;

            _scrollTween = DOTween.To(
                    () => scrollRect.verticalNormalizedPosition,
                    value => scrollRect.verticalNormalizedPosition = value,
                    targetNormalizedY,
                    Mathf.Max(0.1f, duration)
                )
                .SetEase(scrollEase)
                .SetUpdate(true)
                .SetTarget(this)
                .OnComplete(() => completed = true);

            while (!completed && _scrollTween != null && _scrollTween.IsActive())
            {
                yield return null;
            }
        }

        private IEnumerator AnimateRankUpRoutine(
            LeaderBoardEntryUI playerRow,
            int playerIndex,
            int previousRank,
            int newRank)
        {
            int entryCount = _spawnedEntries.Count;
            if (entryCount == 0 || playerRow == null)
            {
                yield break;
            }

            int startVisualIndex = Mathf.Clamp(previousRank, playerIndex, entryCount - 1);
            RectTransform[] rowRects = new RectTransform[entryCount];
            Vector2[] finalPositions = new Vector2[entryCount];

            for (int i = 0; i < entryCount; i++)
            {
                RectTransform rt = _spawnedEntries[i].transform as RectTransform;
                rowRects[i] = rt;
                finalPositions[i] = rt != null ? rt.anchoredPosition : Vector2.zero;
            }

            RectTransform playerRect = rowRects[playerIndex];
            if (playerRect == null)
            {
                yield break;
            }

            // Compute row step height for smooth displacement when climbing from below visible rows.
            float rowStep = 94.15f;
            if (entryCount >= 2)
            {
                float delta = Mathf.Abs(finalPositions[0].y - finalPositions[1].y);
                if (delta > 1f)
                {
                    rowStep = delta;
                }
            }
            else if (playerRect.rect.height > 1f)
            {
                rowStep = playerRect.rect.height;
            }

            Vector2 startPosition = startVisualIndex > playerIndex
                ? finalPositions[startVisualIndex]
                : finalPositions[playerIndex] - new Vector2(0f, rowStep);

            float targetScrollY = CalculateNormalizedScrollTarget(playerRect);
            float startScrollY = scrollRect != null
                ? CalculateNormalizedScrollTarget(rowRects[startVisualIndex])
                : 1f;

            // If start and destination are far apart, scroll smoothly to the starting rank first.
            if (scrollRect != null && Mathf.Abs(startVisualIndex - playerIndex) > NEARBY_RANK_SPAN)
            {
                yield return SmoothScrollToRowRoutine(rowRects[startVisualIndex], autoScrollDuration * 0.7f);
                startScrollY = scrollRect.verticalNormalizedPosition;
            }
            else if (scrollRect != null)
            {
                startScrollY = scrollRect.verticalNormalizedPosition;
            }

            ShowRankUpBanner(previousRank, newRank);

            // Pause layout components cleanly while animating row positions.
            _isAnimatingRankUp = true;
            _activeRankUpPlayerIndex = playerIndex;

            if (_contentSizeFitter != null)
            {
                _contentSizeFitter.enabled = false;
            }

            if (_verticalLayoutGroup != null)
            {
                _verticalLayoutGroup.enabled = false;
            }

            // Shift overtaken rows into their pre-climb positions and place player row on top.
            for (int i = playerIndex + 1; i <= startVisualIndex; i++)
            {
                if (rowRects[i] != null)
                {
                    rowRects[i].anchoredPosition = finalPositions[i - 1];
                }
            }

            playerRect.anchoredPosition = startPosition;
            playerRect.SetAsLastSibling();
            playerRow.SetDisplayRank(previousRank);

            Vector3 baseScale = playerRect.localScale;
            Vector3 liftedScale = baseScale * 1.05f;
            playerRect.DOScale(liftedScale, 0.18f)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetTarget(this);

            float moveDuration = Mathf.Max(0.25f, rankUpMoveDuration);
            float elapsed = 0f;
            int totalOvertaken = Mathf.Max(1, startVisualIndex - playerIndex);

            while (elapsed < moveDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / moveDuration);
                float eased = t < 0.5f
                    ? 4f * t * t * t
                    : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

                playerRect.anchoredPosition = Vector2.LerpUnclamped(startPosition, finalPositions[playerIndex], eased);

                int displayRank = Mathf.RoundToInt(Mathf.Lerp(previousRank, newRank, eased));
                playerRow.SetDisplayRank(displayRank);

                // Smoothly slide each overtaken row down by 1 slot as the player passes it.
                for (int i = playerIndex + 1; i <= startVisualIndex; i++)
                {
                    if (rowRects[i] == null)
                    {
                        continue;
                    }

                    int stepOrder = startVisualIndex - i;
                    float triggerStart = (float)stepOrder / totalOvertaken * 0.72f;
                    float localT = Mathf.Clamp01((eased - triggerStart) / 0.28f);
                    float smoothLocal = localT * localT * (3f - 2f * localT);
                    rowRects[i].anchoredPosition = Vector2.Lerp(finalPositions[i - 1], finalPositions[i], smoothLocal);
                }

                if (scrollRect != null)
                {
                    scrollRect.verticalNormalizedPosition = Mathf.Lerp(startScrollY, targetScrollY, eased);
                }

                yield return null;
            }

            playerRect.localScale = baseScale;
            RestoreLayoutAfterRankUp(playerIndex);
            playerRow.SetDisplayRank(newRank);
            playerRow.PlayRankUpLandingEffect();

            yield return new WaitForSecondsRealtime(1.5f);
            HideRankUpBannerAnimated();
        }

        private void ShowRankUpBanner(int previousRank, int newRank)
        {
            if (rankUpBanner == null)
            {
                return;
            }

            if (rankUpBannerText != null)
            {
                rankUpBannerText.Text = string.Format(rankUpBannerFormat, previousRank + 1, newRank + 1);
            }

            if (_rankUpBannerCanvasGroup == null)
            {
                _rankUpBannerCanvasGroup = rankUpBanner.GetComponent<CanvasGroup>();
                if (_rankUpBannerCanvasGroup == null)
                {
                    _rankUpBannerCanvasGroup = rankUpBanner.gameObject.AddComponent<CanvasGroup>();
                }
            }

            rankUpBanner.gameObject.SetActive(true);
            rankUpBanner.localScale = Vector3.one * 0.65f;
            _rankUpBannerCanvasGroup.alpha = 0f;

            _rankUpBannerCanvasGroup.DOFade(1f, 0.22f)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetTarget(this);

            rankUpBanner.DOScale(Vector3.one, 0.34f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetTarget(this);
        }

        private void HideRankUpBannerAnimated()
        {
            if (rankUpBanner == null || !rankUpBanner.gameObject.activeSelf)
            {
                return;
            }

            if (_rankUpBannerCanvasGroup != null)
            {
                _rankUpBannerCanvasGroup.DOFade(0f, 0.28f)
                    .SetEase(Ease.InQuad)
                    .SetUpdate(true)
                    .SetTarget(this)
                    .OnComplete(HideRankUpBannerImmediate);
            }
            else
            {
                HideRankUpBannerImmediate();
            }
        }

        private void HideRankUpBannerImmediate()
        {
            if (rankUpBanner == null)
            {
                return;
            }

            if (_rankUpBannerCanvasGroup != null)
            {
                _rankUpBannerCanvasGroup.alpha = 0f;
            }

            rankUpBanner.localScale = Vector3.one;
            rankUpBanner.gameObject.SetActive(false);
        }

        private void StopPresentationAndRestoreLayout()
        {
            if (_presentationCoroutine != null)
            {
                StopCoroutine(_presentationCoroutine);
                _presentationCoroutine = null;
            }

            _scrollTween?.Kill();
            _scrollTween = null;
            DOTween.Kill(this);

            if (_isAnimatingRankUp)
            {
                RestoreLayoutAfterRankUp(_activeRankUpPlayerIndex);
            }

            HideRankUpBannerImmediate();
        }

        private void RestoreLayoutAfterRankUp(int playerIndex)
        {
            _isAnimatingRankUp = false;
            _activeRankUpPlayerIndex = -1;

            if (playerIndex >= 0 && playerIndex < _spawnedEntries.Count && _spawnedEntries[playerIndex] != null)
            {
                _spawnedEntries[playerIndex].transform.SetSiblingIndex(playerIndex);
                _spawnedEntries[playerIndex].transform.localScale = Vector3.one;
            }

            if (_contentSizeFitter != null)
            {
                _contentSizeFitter.enabled = true;
            }

            if (_verticalLayoutGroup != null)
            {
                _verticalLayoutGroup.enabled = true;
            }

            ForceRebuildContentLayout();
        }

        private void EnsureScrollLayoutSetup()
        {
            if (scrollRect == null)
            {
                scrollRect = GetComponent<ScrollRect>();
                if (scrollRect == null && leaderboardPanel != null)
                {
                    scrollRect = leaderboardPanel.GetComponentInChildren<ScrollRect>(true);
                }
            }

            if (scrollRect != null && scrollRect.movementType == ScrollRect.MovementType.Unrestricted)
            {
                scrollRect.movementType = ScrollRect.MovementType.Elastic;
            }

            if (entriesContainer != null)
            {
                _verticalLayoutGroup = entriesContainer.GetComponent<VerticalLayoutGroup>();
                _contentSizeFitter = entriesContainer.GetComponent<ContentSizeFitter>();
                if (_contentSizeFitter == null)
                {
                    _contentSizeFitter = entriesContainer.gameObject.AddComponent<ContentSizeFitter>();
                    _contentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                    _contentSizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }
            }
        }

        private void ForceRebuildContentLayout()
        {
            Canvas.ForceUpdateCanvases();
            RectTransform containerRect = entriesContainer as RectTransform;
            if (containerRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
            }
        }

        private static string ResolveCurrentPlayerId()
        {
            if (UGSManager.Instance != null && !string.IsNullOrEmpty(UGSManager.Instance.PlayerId))
            {
                return UGSManager.Instance.PlayerId;
            }

            if (AuthenticationService.Instance != null && AuthenticationService.Instance.IsSignedIn)
            {
                return AuthenticationService.Instance.PlayerId;
            }

            return string.Empty;
        }

        private static bool IsCurrentPlayerEntry(LeaderboardEntry entry, string currentPlayerId)
        {
            if (entry == null || string.IsNullOrEmpty(currentPlayerId) || string.IsNullOrEmpty(entry.PlayerId))
            {
                return false;
            }

            return string.Equals(entry.PlayerId, currentPlayerId, StringComparison.Ordinal);
        }

        [Serializable]
        private class ScoreMetadata
        {
            public int retries;
        }
    }
}
