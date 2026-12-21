using System.Collections;
using DG.Tweening;
using Iterations.Events;
using LightSide;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Iterations.Core
{
    /// <summary>
    /// Plays the New High Score celebration on the Results screen:
    /// announcement banner, pulsing glow, progressive score count-up,
    /// UI particles, and final score emphasis. Runs in unscaled time.
    /// </summary>
    public class HighScoreCelebrationUI : MonoBehaviour
    {
        private const float DEFAULT_COUNT_DURATION = 0.95f;
        private const float DEFAULT_BANNER_POP_DURATION = 0.36f;
        private const float DEFAULT_INTRO_WAIT_TIMEOUT = 2.2f;

        [Header("Event Channel")]
        [SerializeField] private ScoreResultEventChannelSO _scoreResultChannel;

        [Header("Score Display")]
        [SerializeField] private TMP_Text _scoreText;

        [Header("Announcement Banner")]
        [SerializeField] private RectTransform _bannerContainer;
        [SerializeField] private UniText _bannerText;
        [SerializeField] private Image _bannerBackground;
        [SerializeField] private string _bannerMessage = "NEW HIGH SCORE!";

        [Header("Glow & Emphasis")]
        [SerializeField] private Image _scoreGlowImage;
        [SerializeField] private Color _scoreHighlightColor = new Color(1f, 0.88f, 0.38f, 1f);
        [SerializeField] private Color _glowColor = new Color(1f, 0.82f, 0.25f, 0.52f);

        [Header("Particles & Timing")]
        [SerializeField] private UIParticleBurst _particleBurst;
        [SerializeField] private float _countDuration = DEFAULT_COUNT_DURATION;
        [SerializeField] private float _bannerPopDuration = DEFAULT_BANNER_POP_DURATION;
        [SerializeField] private float _introWaitTimeout = DEFAULT_INTRO_WAIT_TIMEOUT;

        private Coroutine _celebrationCoroutine;
        private CanvasGroup _bannerCanvasGroup;
        private CanvasGroup _scoreCanvasGroup;
        private Color _originalScoreColor = Color.white;
        private Vector3 _originalScoreScale = Vector3.one;
        private Vector3 _originalBannerScale = Vector3.one;
        private bool _hasCapturedDefaults;

        public bool IsPlaying { get; private set; }

        private void Awake()
        {
            CaptureDefaults();
            HideCelebrationVisuals();
        }

        private void OnEnable()
        {
            if (_scoreResultChannel != null)
            {
                _scoreResultChannel.OnEventRaised += HandleScoreResultRaised;

                if (_scoreResultChannel.HasLatestResult)
                {
                    ScoreResultPayload latest = _scoreResultChannel.LatestResult;
                    Play(latest.TimeSeconds, latest.IsNewBest);
                }
            }
        }

        private void OnDisable()
        {
            if (_scoreResultChannel != null)
            {
                _scoreResultChannel.OnEventRaised -= HandleScoreResultRaised;
            }

            StopAndReset();
        }

        private void HandleScoreResultRaised(ScoreResultPayload payload)
        {
            Play(payload.TimeSeconds, payload.IsNewBest);
        }

        public void Play(float finalTimeSeconds, bool isNewHighScore)
        {
            CaptureDefaults();
            StopAndReset();

            if (_scoreText == null)
            {
                Debug.LogWarning("[HighScoreCelebrationUI] _scoreText is not assigned.");
                return;
            }

            int finalMilliseconds = Mathf.Max(0, Mathf.RoundToInt(finalTimeSeconds * 1000f));

            if (!isNewHighScore)
            {
                _scoreText.text = ScoreManager.FormatMilliseconds(finalMilliseconds);
                HideCelebrationVisuals();
                return;
            }

            _scoreText.text = ScoreManager.FormatMilliseconds(0);

            if (!gameObject.activeInHierarchy)
            {
                _scoreText.text = ScoreManager.FormatMilliseconds(finalMilliseconds);
                return;
            }

            IsPlaying = true;
            _celebrationCoroutine = StartCoroutine(PlayCelebrationRoutine(finalMilliseconds));
        }

        public void StopAndReset()
        {
            if (_celebrationCoroutine != null)
            {
                StopCoroutine(_celebrationCoroutine);
                _celebrationCoroutine = null;
            }

            DOTween.Kill(this);
            IsPlaying = false;

            if (_scoreText != null && _hasCapturedDefaults)
            {
                _scoreText.color = _originalScoreColor;
                _scoreText.rectTransform.localScale = _originalScoreScale;
            }

            HideCelebrationVisuals();
        }

        private void CaptureDefaults()
        {
            if (_hasCapturedDefaults)
            {
                return;
            }

            if (_scoreText != null)
            {
                _originalScoreColor = _scoreText.color;
                _originalScoreScale = _scoreText.rectTransform.localScale;
                _scoreCanvasGroup = _scoreText.GetComponent<CanvasGroup>();
            }

            if (_bannerContainer != null)
            {
                _originalBannerScale = _bannerContainer.localScale;
                _bannerCanvasGroup = _bannerContainer.GetComponent<CanvasGroup>();
                if (_bannerCanvasGroup == null)
                {
                    _bannerCanvasGroup = _bannerContainer.gameObject.AddComponent<CanvasGroup>();
                }
            }

            _hasCapturedDefaults = true;
        }

        private void HideCelebrationVisuals()
        {
            if (_bannerContainer != null)
            {
                if (_bannerCanvasGroup != null)
                {
                    _bannerCanvasGroup.alpha = 0f;
                }

                _bannerContainer.localScale = _originalBannerScale;
                _bannerContainer.gameObject.SetActive(false);
            }

            if (_scoreGlowImage != null)
            {
                Color c = _glowColor;
                c.a = 0f;
                _scoreGlowImage.color = c;
                _scoreGlowImage.gameObject.SetActive(false);
            }

            if (_particleBurst != null)
            {
                _particleBurst.StopAndClear();
            }
        }

        private IEnumerator PlayCelebrationRoutine(int finalMilliseconds)
        {
            // Wait for any panel intro fade on the score text before counting.
            if (_scoreText != null)
            {
                if (_scoreCanvasGroup == null)
                {
                    _scoreCanvasGroup = _scoreText.GetComponent<CanvasGroup>();
                }

                float waited = 0f;
                while (_scoreCanvasGroup != null && _scoreCanvasGroup.alpha < 0.85f && waited < _introWaitTimeout)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            // 1. Banner announcement animates into view.
            ShowBanner();

            // 2. Subtle pulsing glow starts around the score.
            StartGlowPulse();

            // 3. Tint score and play celebratory particle burst.
            if (_scoreText != null)
            {
                _scoreText.DOColor(_scoreHighlightColor, 0.25f)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetTarget(this);
            }

            if (_particleBurst != null)
            {
                _particleBurst.Play();
            }

            // 4. Smoothly count up from 00:00:000 to the exact submitted millisecond score.
            yield return AnimateScoreCounterRoutine(finalMilliseconds);

            // 5. Final score punch emphasis + second sparkle burst.
            if (_scoreText != null)
            {
                _scoreText.rectTransform.localScale = _originalScoreScale;
                _scoreText.rectTransform.DOPunchScale(Vector3.one * 0.16f, 0.36f, 4, 0.5f)
                    .SetUpdate(true)
                    .SetTarget(this);
            }

            if (_bannerContainer != null && _bannerContainer.gameObject.activeSelf)
            {
                _bannerContainer.DOPunchScale(Vector3.one * 0.08f, 0.3f, 3, 0.4f)
                    .SetUpdate(true)
                    .SetTarget(this);
            }

            if (_particleBurst != null)
            {
                _particleBurst.Play();
            }

            IsPlaying = false;
            _celebrationCoroutine = null;
        }

        private void ShowBanner()
        {
            if (_bannerContainer == null)
            {
                return;
            }

            if (_bannerText != null)
            {
                _bannerText.Text = _bannerMessage;
            }

            _bannerContainer.gameObject.SetActive(true);
            _bannerContainer.localScale = _originalBannerScale * 0.45f;

            if (_bannerCanvasGroup != null)
            {
                _bannerCanvasGroup.alpha = 0f;
                _bannerCanvasGroup.DOFade(1f, _bannerPopDuration * 0.65f)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetTarget(this);
            }

            _bannerContainer.DOScale(_originalBannerScale, _bannerPopDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetTarget(this);
        }

        private void StartGlowPulse()
        {
            if (_scoreGlowImage == null)
            {
                return;
            }

            _scoreGlowImage.gameObject.SetActive(true);
            Color startColor = _glowColor;
            startColor.a = 0f;
            _scoreGlowImage.color = startColor;

            float lowAlpha = _glowColor.a * 0.52f;
            float highAlpha = _glowColor.a;

            Sequence glowSequence = DOTween.Sequence()
                .SetUpdate(true)
                .SetTarget(this);

            glowSequence.Append(
                _scoreGlowImage.DOFade(highAlpha, 0.25f)
                    .SetEase(Ease.OutQuad)
            );
            glowSequence.Append(
                _scoreGlowImage.DOFade(lowAlpha, 0.9f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
            );
        }

        private IEnumerator AnimateScoreCounterRoutine(int finalMilliseconds)
        {
            if (_scoreText == null)
            {
                yield break;
            }

            float duration = Mathf.Max(0.15f, _countDuration);
            float elapsed = 0f;
            int lastDisplayedMs = -1;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                int currentMs = Mathf.RoundToInt(Mathf.Lerp(0f, finalMilliseconds, eased));

                if (currentMs != lastDisplayedMs)
                {
                    lastDisplayedMs = currentMs;
                    _scoreText.text = ScoreManager.FormatMilliseconds(currentMs);
                }

                yield return null;
            }

            _scoreText.text = ScoreManager.FormatMilliseconds(finalMilliseconds);
        }
    }
}
