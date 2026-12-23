using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

namespace Iterations.CloningSystem
{
    public class FloatingText : MonoBehaviour
    {
        [Header("Animation Settings")]
        [FormerlySerializedAs("floatDistance")]
        [SerializeField] private float _floatDistance = 1.2f;
        [FormerlySerializedAs("duration")]
        [SerializeField] private float _duration = 0.7f;

        private TextMeshProUGUI _textMesh;
        private Sequence _activeSequence;
        private Vector3 _baseScale;

        private void Awake()
        {
            _textMesh = GetComponentInChildren<TextMeshProUGUI>();
            _baseScale = transform.localScale;
        }

        private void OnDisable()
        {
            _activeSequence?.Kill();
        }

        public void Play(Vector3 startPosition, string message, Action<FloatingText> onComplete)
        {
            _activeSequence?.Kill();
            transform.position = startPosition;
            transform.localScale = _baseScale * 0.5f;

            _textMesh.text = message;
            _textMesh.alpha = 1f;

            // NOTE(Antigravity): SetUpdate(true) ignores Time.timeScale so animation stays smooth during slow-mo.
            _activeSequence = DOTween.Sequence()
                .SetUpdate(true)
                .Join(transform.DOMoveY(startPosition.y + _floatDistance, _duration).SetEase(Ease.OutCubic))
                .Join(transform.DOScale(_baseScale, _duration * 0.25f).SetEase(Ease.OutBack))
                .Insert(_duration * 0.4f, _textMesh.DOFade(0f, _duration * 0.6f))
                .OnComplete(() => onComplete?.Invoke(this));
        }
    }
}
