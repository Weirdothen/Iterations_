using System.Collections;
using Iterations.Core;
using Iterations.Player;
using UnityEngine;
using UnityEngine.Serialization;

namespace Iterations.CloningSystem
{
    public class NearMissDetector : MonoBehaviour
    {
        [Header("Effects")]
        [FormerlySerializedAs("dodgeWords")]
        [SerializeField] private string[] _dodgeWords = { "CLOSE!", "DODGE!", "GRAZE!" };
        [FormerlySerializedAs("dodgeSound")]
        [SerializeField] private AudioClip _dodgeSound;
        [FormerlySerializedAs("textOffset")]
        [SerializeField] private Vector3 _textOffset = new Vector3(0f, 1f, 0f);

        [Header("Slow Motion")]
        [FormerlySerializedAs("enableSlowMotion")]
        [SerializeField] private bool _enableSlowMotion = true;
        [FormerlySerializedAs("slowMoTimeScale")]
        [Range(0.05f, 1f)]
        [SerializeField] private float _slowMoTimeScale = 0.35f;
        [FormerlySerializedAs("slowMoDuration")]
        [SerializeField] private float _slowMoDuration = 0.08f;

        [Header("Settings")]
        [FormerlySerializedAs("cooldown")]
        [SerializeField] private float _cooldown = 0.5f;

        [Header("Debug")]
        [FormerlySerializedAs("debug")]
        [SerializeField] private bool _isDebug;

        private float _lastTriggerTime;
        private AudioSource _audioSource;
        private Coroutine _slowMoCoroutine;
        private float _defaultFixedDeltaTime;

        private void Start()
        {
            _audioSource = GetComponent<AudioSource>();
            _defaultFixedDeltaTime = Time.fixedDeltaTime;
        }

        private void OnDisable()
        {
            // Safety reset in case the enemy is destroyed during slow-mo.
            if (_slowMoCoroutine != null)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = _defaultFixedDeltaTime;
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!other.TryGetComponent<PlayerCollision>(out _))
            {
                return;
            }

            if (Time.time < _lastTriggerTime + _cooldown)
            {
                return;
            }

            if (!_isDebug && GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            Debug.Log("work");
            TriggerNearMiss(other.transform.position);
            _lastTriggerTime = Time.time;
        }

        private void TriggerNearMiss(Vector3 playerPos)
        {
            string word = _dodgeWords[Random.Range(0, _dodgeWords.Length)];
            FloatingTextPool.Instance.Spawn(playerPos + _textOffset, word);

            if (_dodgeSound != null && _audioSource != null)
            {
                _audioSource.pitch = Random.Range(0.9f, 1.1f);
                _audioSource.PlayOneShot(_dodgeSound);
            }

            if (_enableSlowMotion)
            {
                if (_slowMoCoroutine != null)
                {
                    StopCoroutine(_slowMoCoroutine);
                }

                _slowMoCoroutine = StartCoroutine(DoSlowMotion());
            }
        }

        private IEnumerator DoSlowMotion()
        {
            Time.timeScale = _slowMoTimeScale;
            Time.fixedDeltaTime = _defaultFixedDeltaTime * _slowMoTimeScale;

            yield return new WaitForSecondsRealtime(_slowMoDuration);

            Time.timeScale = 1f;
            Time.fixedDeltaTime = _defaultFixedDeltaTime;
            _slowMoCoroutine = null;
        }
    }
}
