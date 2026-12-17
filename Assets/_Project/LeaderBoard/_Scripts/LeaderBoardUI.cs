using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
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

        private const float RANK_UP_BOTTOM_MARGIN = 16f;
        private const float RANK_UP_FOLLOW_TOP_PADDING = 24f;

        [Header("Error & State Panels")]
        [SerializeField] private GameObject errorPanel;
        [SerializeField] private GameObject loadingPanel;
        [SerializeField] private GameObject emptyPanel;

        [Header("Main UI")]
        [SerializeField] private GameObject leaderboardPanel;

        [Header("Entries")]
        [SerializeField] private Transform entriesContainer;
        [SerializeField] private GameObject entryPrefab;

        [Header("Scroll & Rank-Up Animation")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private float autoScrollDuration = 0.65f;
        [SerializeField] private float rankUpMoveDuration = 0.95f;
        [SerializeField] private Ease scrollEase = Ease.InOutCubic;
        [SerializeField] private float introWaitTimeout = 2.6f;

        [Header("Behavior")]
        [SerializeField] private bool isOverallLeaderboard;
        [SerializeField] private bool loadOnEnable = true;

        private readonly List<LeaderBoardEntryUI> _spawnedEntries = new List<LeaderBoardEntryUI>();
        private int requestId = 0;
        private Coroutine _presentationCoroutine;
        private Tween _scrollTween;
        private VerticalLayoutGroup _verticalLayoutGroup;
        private ContentSizeFitter _contentSizeFitter;
        private CanvasGroup _panelCanvasGroup;
        private bool _isAnimatingRankUp;
        private int _activeRankUpPlayerIndex = -1;
        private bool _hasExplicitLevelTarget;
        private string _explicitLevelSceneName;
        private bool _isLoading;
        private string _activeLoadingTargetKey;
        private string _loadedTargetKey;

        public IReadOnlyList<LeaderBoardEntryUI> SpawnedEntries => _spawnedEntries;
        public bool IsLoading => _isLoading;
        public bool IsErrorVisible => errorPanel != null && errorPanel.activeSelf;
        public bool IsEmptyVisible => emptyPanel != null && emptyPanel.activeSelf;
        public string ActiveTargetLevelSceneName => _hasExplicitLevelTarget ? _explicitLevelSceneName : null;

        private void Awake()
        {
            HideError();
            HideLoading();
            HideEmpty();

            EnsureScrollLayoutSetup();
        }

        private void OnEnable()
        {
            if (OnlineLeaderboardManager.Instance != null)
            {
                OnlineLeaderboardManager.Instance.OnInternetRestored += HandleInternetRestored;
            }

            if (loadOnEnable)
            {
                ShowLeaderboard();
            }
        }

        private void OnDisable()
        {
            if (OnlineLeaderboardManager.Instance != null)
            {
                OnlineLeaderboardManager.Instance.OnInternetRestored -= HandleInternetRestored;
            }

            requestId++;
            _isLoading = false;
            _activeLoadingTargetKey = null;
            _loadedTargetKey = null;
            HideLoading();
            StopPresentationAndRestoreLayout();
        }

        public void SetLoadOnEnable(bool shouldLoadOnEnable)
        {
            loadOnEnable = shouldLoadOnEnable;
        }

        public async void ShowLeaderboard()
        {
            await ShowLeaderboardAsync(forceRefresh: true);
        }

        public void ShowLevelLeaderboard(string levelSceneName, bool forceRefresh = false)
        {
            _ = ShowLevelLeaderboardAsync(levelSceneName, forceRefresh);
        }

        public Task ShowLevelLeaderboardAsync(string levelSceneName, bool forceRefresh = false)
        {
            _hasExplicitLevelTarget = true;
            _explicitLevelSceneName = levelSceneName;
            return ShowLeaderboardAsync(forceRefresh);
        }

        public void ClearAndReset()
        {
            requestId++;
            _isLoading = false;
            _activeLoadingTargetKey = null;
            _loadedTargetKey = null;
            StopPresentationAndRestoreLayout();
            ClearEntries();
            HideLoading();
            HideEmpty();
            HideError();

            if (scrollRect != null)
            {
                scrollRect.StopMovement();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private async Task ShowLeaderboardAsync(bool forceRefresh)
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

            string targetKey = ResolveTargetKey();
            if (!forceRefresh && _isLoading && string.Equals(_activeLoadingTargetKey, targetKey, StringComparison.Ordinal))
            {
                return;
            }

            if (!forceRefresh &&
                !_isLoading &&
                string.Equals(_loadedTargetKey, targetKey, StringComparison.Ordinal) &&
                _spawnedEntries.Count > 0)
            {
                return;
            }

            EnsureScrollLayoutSetup();
            StopPresentationAndRestoreLayout();

            int thisRequest = ++requestId;

            if (!leaderboardPanel.activeSelf)
            {
                leaderboardPanel.SetActive(true);
            }

            ClearEntries();
            if (scrollRect != null)
            {
                scrollRect.StopMovement();
                scrollRect.verticalNormalizedPosition = 1f;
            }

            HideError();
            HideEmpty();

            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                _isLoading = false;
                _activeLoadingTargetKey = null;
                _loadedTargetKey = null;
                HideLoading();
                ShowError("No internet connection. Please check your connection and try again.");
                return;
            }

            if (OnlineLeaderboardManager.Instance == null)
            {
                Debug.LogError(
                    "[LeaderboardUI] OnlineLeaderboardManager not found."
                );
                _isLoading = false;
                _activeLoadingTargetKey = null;
                _loadedTargetKey = null;
                HideLoading();
                ShowError("Leaderboard service is unavailable.");
                return;
            }

            if (_hasExplicitLevelTarget &&
                !OnlineLeaderboardManager.Instance.HasLevelLeaderboard(_explicitLevelSceneName))
            {
                _isLoading = false;
                _activeLoadingTargetKey = null;
                _loadedTargetKey = targetKey;
                HideLoading();
                ShowEmpty();
                return;
            }

            _isLoading = true;
            _activeLoadingTargetKey = targetKey;
            _loadedTargetKey = null;
            ShowLoading();

            LeaderboardScoresPage leaderboard;
            string leaderboardId;

            if (_hasExplicitLevelTarget)
            {
                Debug.Log($"[LeaderboardUI] Loading LEVEL leaderboard for {_explicitLevelSceneName}.");
                leaderboardId = OnlineLeaderboardManager.Instance.GetLeaderboardIdForLevel(_explicitLevelSceneName);

                leaderboard = await OnlineLeaderboardManager.Instance
                    .GetLevelLeaderboard(_explicitLevelSceneName);
            }
            else if (isOverallLeaderboard)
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

            _isLoading = false;
            _activeLoadingTargetKey = null;
            HideLoading();

            if (leaderboard == null)
            {
                _loadedTargetKey = null;
                ShowError("Couldn't load leaderboard. Please check your internet connection and try again.");
                return;
            }

            int resultCount = leaderboard.Results != null ? leaderboard.Results.Count : 0;
            Debug.Log(
                $"[LeaderboardUI] Leaderboard loaded! Entries: {resultCount}"
            );

            _loadedTargetKey = targetKey;

            if (resultCount == 0)
            {
                ShowEmpty();
                return;
            }

            OnlineLeaderboardManager.RankUpdateInfo rankUpdate = _hasExplicitLevelTarget
                ? null
                : OnlineLeaderboardManager.Instance.GetPendingRankUpdate(leaderboardId);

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
            HideLoading();
            HideError();

            if (leaderboard.Results == null || leaderboard.Results.Count == 0)
            {
                ShowEmpty();
                return;
            }

            HideEmpty();

            string currentPlayerId = !string.IsNullOrEmpty(playerIdOverride)
                ? playerIdOverride
                : ResolveCurrentPlayerId();

            LeaderBoardEntryUI playerRow = null;
            int playerIndex = -1;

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

        public static float CalculateRankUpNormalizedScroll(
            float oldDistanceFromTop,
            float newDistanceFromTop,
            float rowHeight,
            float contentHeight,
            float viewportHeight)
        {
            float scrollableHeight = contentHeight - viewportHeight;
            if (scrollableHeight <= 0.5f)
            {
                return 1f;
            }

            float halfRow = rowHeight * 0.5f;
            float spanNeeded = Mathf.Abs(oldDistanceFromTop - newDistanceFromTop) + rowHeight;

            float desiredTopOffset;
            if (spanNeeded <= viewportHeight)
            {
                float midDistanceFromTop = (oldDistanceFromTop + newDistanceFromTop) * 0.5f;
                desiredTopOffset = midDistanceFromTop - (viewportHeight * 0.5f);
            }
            else
            {
                desiredTopOffset = (oldDistanceFromTop + halfRow + RANK_UP_BOTTOM_MARGIN) - viewportHeight;
            }

            desiredTopOffset = Mathf.Clamp(desiredTopOffset, 0f, scrollableHeight);
            return Mathf.Clamp01(1f - (desiredTopOffset / scrollableHeight));
        }

        public static float CalculateRankUpFollowNormalizedScroll(
            float currentNormalizedY,
            float currentRowCenterFromTop,
            float rowHeight,
            float contentHeight,
            float viewportHeight)
        {
            float scrollableHeight = contentHeight - viewportHeight;
            if (scrollableHeight <= 0.5f)
            {
                return 1f;
            }

            float currentTopOffset = (1f - Mathf.Clamp01(currentNormalizedY)) * scrollableHeight;
            float safeTopMargin = Mathf.Min(
                viewportHeight * 0.28f,
                rowHeight + RANK_UP_FOLLOW_TOP_PADDING
            );

            float rowTopFromContentTop = currentRowCenterFromTop - (rowHeight * 0.5f);
            float desiredTopOffset = rowTopFromContentTop - safeTopMargin;
            float nextTopOffset = Mathf.Min(currentTopOffset, Mathf.Max(0f, desiredTopOffset));
            nextTopOffset = Mathf.Clamp(nextTopOffset, 0f, scrollableHeight);

            return Mathf.Clamp01(1f - (nextTopOffset / scrollableHeight));
        }

        private void ShowError(string message)
        {
            if (errorPanel != null)
            {
                errorPanel.SetActive(true);
            }
        }

        private void HideError()
        {
            if (errorPanel != null)
            {
                errorPanel.SetActive(false);
            }
        }

        private void ShowLoading()
        {
            if (loadingPanel != null)
            {
                loadingPanel.SetActive(true);
            }
        }

        private void HideLoading()
        {
            if (loadingPanel != null)
            {
                loadingPanel.SetActive(false);
            }
        }

        private void ShowEmpty()
        {
            if (emptyPanel != null)
            {
                emptyPanel.SetActive(true);
            }
        }

        private void HideEmpty()
        {
            if (emptyPanel != null)
            {
                emptyPanel.SetActive(false);
            }
        }

        private void HandleInternetRestored()
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            _ = ShowLeaderboardAsync(forceRefresh: true);
        }

        private string ResolveTargetKey()
        {
            if (_hasExplicitLevelTarget)
            {
                return $"level:{_explicitLevelSceneName}";
            }

            if (isOverallLeaderboard)
            {
                return "overall";
            }

            return $"scene:{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}";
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

            for (int i = entriesContainer.childCount - 1; i >= 0; i--)
            {
                Transform child = entriesContainer.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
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

            if (playerRow == null || playerIndex < 0)
            {
                yield return WaitForPanelVisibilityRoutine();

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
                yield return WaitForPanelVisibilityRoutine();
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

            // Instantly position the ScrollRect before the animation so the old rank is already visible.
            PositionScrollForRankUpImmediate(
                playerRect,
                startPosition,
                finalPositions[playerIndex],
                rowStep,
                out float oldDistanceFromTop,
                out float newDistanceFromTop,
                out float followRowHeight,
                out float contentHeight,
                out float viewportHeight
            );

            // Pause layout components cleanly and place the player at their previous rank immediately.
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

            // Wait for any panel intro fade, then hold briefly so the old position registers before moving.
            yield return WaitForPanelVisibilityRoutine();
            yield return new WaitForSecondsRealtime(0.18f);

            Vector3 baseScale = playerRect.localScale;
            Vector3 liftedScale = baseScale * 1.05f;
            playerRect.DOScale(liftedScale, 0.18f)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetTarget(this);

            int totalOvertaken = Mathf.Max(1, startVisualIndex - playerIndex);
            float extraClimbDuration = Mathf.Clamp(Mathf.Max(0, totalOvertaken - 6) * 0.025f, 0f, 0.55f);
            float moveDuration = Mathf.Max(0.25f, rankUpMoveDuration) + extraClimbDuration;
            float elapsed = 0f;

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

                // Smoothly follow the climbing row upward once it enters the Viewport's upper safe area.
                if (scrollRect != null && contentHeight - viewportHeight > 0.5f)
                {
                    float currentRowFromTop = Mathf.LerpUnclamped(oldDistanceFromTop, newDistanceFromTop, eased);
                    float nextNormalizedY = CalculateRankUpFollowNormalizedScroll(
                        scrollRect.verticalNormalizedPosition,
                        currentRowFromTop,
                        followRowHeight,
                        contentHeight,
                        viewportHeight
                    );

                    if (nextNormalizedY > scrollRect.verticalNormalizedPosition)
                    {
                        scrollRect.verticalNormalizedPosition = nextNormalizedY;
                    }
                }

                yield return null;
            }

            playerRect.localScale = baseScale;
            Vector2 preservedContentPos = scrollRect != null && scrollRect.content != null
                ? scrollRect.content.anchoredPosition
                : Vector2.zero;
            RestoreLayoutAfterRankUp(playerIndex);
            if (scrollRect != null && scrollRect.content != null)
            {
                scrollRect.content.anchoredPosition = preservedContentPos;
            }

            playerRow.SetDisplayRank(newRank);
            playerRow.PlayRankUpLandingEffect();

            yield return new WaitForSecondsRealtime(1.5f);
        }

        private void PositionScrollForRankUpImmediate(
            RectTransform playerRect,
            Vector2 oldAnchoredPosition,
            Vector2 newAnchoredPosition,
            float rowStep,
            out float oldDistanceFromTop,
            out float newDistanceFromTop,
            out float rowHeight,
            out float contentHeight,
            out float viewportHeight)
        {
            oldDistanceFromTop = 0f;
            newDistanceFromTop = 0f;
            rowHeight = rowStep;
            contentHeight = 0f;
            viewportHeight = 0f;

            if (scrollRect == null || scrollRect.content == null || playerRect == null)
            {
                return;
            }

            RectTransform content = scrollRect.content;
            RectTransform viewport = scrollRect.viewport != null
                ? scrollRect.viewport
                : scrollRect.GetComponent<RectTransform>();

            if (viewport == null)
            {
                return;
            }

            contentHeight = content.rect.height;
            viewportHeight = viewport.rect.height;
            rowHeight = playerRect.rect.height > 1f ? playerRect.rect.height : rowStep;

            // Compute old and new row center distances from Content top using their local Y offsets.
            Vector3 newCenterWorld = playerRect.TransformPoint(playerRect.rect.center);
            Vector3 newCenterInContent = content.InverseTransformPoint(newCenterWorld);

            float deltaY = oldAnchoredPosition.y - newAnchoredPosition.y;
            newDistanceFromTop = content.rect.yMax - newCenterInContent.y;
            oldDistanceFromTop = content.rect.yMax - (newCenterInContent.y + deltaY);

            if (contentHeight - viewportHeight <= 0.5f)
            {
                SetScrollNormalizedImmediate(1f);
                return;
            }

            float targetNormalizedY = CalculateRankUpNormalizedScroll(
                oldDistanceFromTop,
                newDistanceFromTop,
                rowHeight,
                contentHeight,
                viewportHeight
            );

            SetScrollNormalizedImmediate(targetNormalizedY);
        }

        private void SetScrollNormalizedImmediate(float normalizedY)
        {
            if (scrollRect == null)
            {
                return;
            }

            _scrollTween?.Kill();
            _scrollTween = null;
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = Mathf.Clamp01(normalizedY);
            Canvas.ForceUpdateCanvases();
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
