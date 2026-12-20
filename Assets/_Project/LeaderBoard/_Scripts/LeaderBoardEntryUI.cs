using System.Text.RegularExpressions;
using DG.Tweening;
using LightSide;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using UnityEngine.UI;

namespace Iterations.Core
{
    public class LeaderBoardEntryUI : MonoBehaviour
    {
        [Header("Text Fields")]
        [SerializeField] private UniText rankText;
        [SerializeField] private UniText nameText;
        [SerializeField] private UniText attemptsText;
        [SerializeField] private UniText timeText;

        [Header("Player Highlight Visuals")]
        [SerializeField] private Image _highlightBackground;
        [SerializeField] private Image _highlightBorder;
        [SerializeField] private Image _highlightGlow;
        [SerializeField] private Color _highlightBackgroundColor = new Color(0.11f, 0.25f, 0.42f, 0.86f);
        [SerializeField] private Color _highlightBorderColor = new Color(1f, 0.82f, 0.25f, 0.96f);
        [SerializeField] private Color _highlightGlowColor = new Color(1f, 0.84f, 0.30f, 0.40f);
        [SerializeField] private Color _playerTextColor = new Color(1f, 0.94f, 0.66f, 1f);

        private Color _defaultRankColor = Color.white;
        private Color _defaultNameColor = Color.white;
        private Color _defaultAttemptsColor = Color.white;
        private Color _defaultTimeColor = Color.white;
        private Vector3 _originalScale = Vector3.one;
        private bool _hasCapturedDefaults;

        public string PlayerId { get; private set; }
        public int RankIndex { get; private set; }
        public bool IsHighlighted { get; private set; }

        private void Awake()
        {
            CaptureDefaults();
        }

        private void OnDisable()
        {
            DOTween.Kill(this);
            if (_hasCapturedDefaults)
            {
                transform.localScale = _originalScale;
            }
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
        }

        public void Setup(LeaderboardEntry entry)
        {
            Setup(entry, false);
        }

        public void Setup(LeaderboardEntry entry, bool isCurrentPlayer)
        {
            CaptureDefaults();

            if (rankText == null || nameText == null || attemptsText == null || timeText == null)
            {
                Debug.LogError(
                    "[LeaderBoardEntryUI] One or more text fields are not assigned " +
                    "on the entry PREFAB itself. Select the prefab asset (not the " +
                    "instance in the scene) and drag its child text objects into these fields."
                );
                return;
            }

            if (entry == null)
            {
                return;
            }

            PlayerId = entry.PlayerId;
            RankIndex = entry.Rank;

            rankText.Text = (entry.Rank + 1).ToString();
            nameText.Text = StripNameSuffix(entry.PlayerName);
            attemptsText.Text = GetAttempts(entry);
            timeText.Text = FormatTime(entry.Score);

            SetHighlight(isCurrentPlayer);
        }

        public void SetDisplayRank(int zeroBasedRank)
        {
            if (rankText != null)
            {
                rankText.Text = Mathf.Max(1, zeroBasedRank + 1).ToString();
            }
        }

        public void SetHighlight(bool highlighted)
        {
            CaptureDefaults();
            DOTween.Kill(this);
            IsHighlighted = highlighted;

            if (rankText != null)
            {
                rankText.color = highlighted ? _playerTextColor : _defaultRankColor;
            }

            if (nameText != null)
            {
                nameText.color = highlighted ? _playerTextColor : _defaultNameColor;
            }

            if (attemptsText != null)
            {
                attemptsText.color = highlighted ? _playerTextColor : _defaultAttemptsColor;
            }

            if (timeText != null)
            {
                timeText.color = highlighted ? _playerTextColor : _defaultTimeColor;
            }

            if (_highlightBackground != null)
            {
                _highlightBackground.gameObject.SetActive(highlighted);
                if (highlighted)
                {
                    _highlightBackground.color = _highlightBackgroundColor;
                }
            }

            if (_highlightBorder != null)
            {
                _highlightBorder.gameObject.SetActive(highlighted);
                if (highlighted)
                {
                    _highlightBorder.color = _highlightBorderColor;
                }
            }

            if (_highlightGlow != null)
            {
                _highlightGlow.gameObject.SetActive(highlighted);
                if (highlighted)
                {
                    StartHighlightGlowPulse();
                }
            }
        }

        public void PlayRankUpLandingEffect()
        {
            CaptureDefaults();
            SetHighlight(true);

            transform.localScale = _originalScale;
            transform.DOPunchScale(Vector3.one * 0.08f, 0.42f, 4, 0.45f)
                .SetUpdate(true)
                .SetTarget(this);

            if (_highlightGlow != null)
            {
                _highlightGlow.gameObject.SetActive(true);
                Color burstColor = _highlightGlowColor;
                burstColor.a = Mathf.Clamp01(_highlightGlowColor.a * 1.9f);
                _highlightGlow.color = burstColor;

                _highlightGlow.DOFade(_highlightGlowColor.a * 0.55f, 0.45f)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetTarget(this)
                    .OnComplete(StartHighlightGlowPulse);
            }
        }

        private void CaptureDefaults()
        {
            if (_hasCapturedDefaults)
            {
                return;
            }

            _originalScale = transform.localScale;
            if (rankText != null) _defaultRankColor = rankText.color;
            if (nameText != null) _defaultNameColor = nameText.color;
            if (attemptsText != null) _defaultAttemptsColor = attemptsText.color;
            if (timeText != null) _defaultTimeColor = timeText.color;

            _hasCapturedDefaults = true;
        }

        private void StartHighlightGlowPulse()
        {
            if (_highlightGlow == null || !IsHighlighted)
            {
                return;
            }

            Color lowColor = _highlightGlowColor;
            lowColor.a = _highlightGlowColor.a * 0.48f;
            _highlightGlow.color = lowColor;

            _highlightGlow.DOFade(_highlightGlowColor.a, 0.95f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true)
                .SetTarget(this);
        }

        private string GetAttempts(LeaderboardEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Metadata))
                return "0";

            try
            {
                ScoreMetadata metadata =
                    JsonUtility.FromJson<ScoreMetadata>(entry.Metadata);

                return metadata.retries.ToString();
            }
            catch
            {
                return "0";
            }
        }

        private string FormatTime(double milliseconds)
        {
            double seconds = milliseconds / 1000.0;

            int minutes = Mathf.FloorToInt((float)seconds / 60f);

            int remainingSeconds =
                Mathf.FloorToInt((float)seconds % 60f);

            int millisecondsPart =
                Mathf.FloorToInt((float)(milliseconds % 1000));

            return $"{minutes:00}:{remainingSeconds:00}:{millisecondsPart:000}";
        }

        private static string StripNameSuffix(string playerName)
        {
            if (string.IsNullOrEmpty(playerName))
                return Iterations.Localization.Loc.Get("lb.unknown");

            // Removes a trailing "#" followed by digits, e.g. "Sam#123456" -> "Sam"
            return Regex.Replace(playerName, @"#\d+$", "");
        }

        [System.Serializable]
        private class ScoreMetadata
        {
            public int retries;
        }
    }
}
