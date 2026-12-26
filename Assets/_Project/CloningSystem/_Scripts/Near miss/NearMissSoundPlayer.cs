using Iterations.Events;
using UnityEngine;

public class NearMissSoundPlayer : MonoBehaviour
{
    [SerializeField] private VoidEventChannelSO _nearMissTriggeredChannel;
    [SerializeField] private AudioClip _dodgeSound;


    private AudioSource _audioSource;

    private float _lastPlayTime;
    private float _lastPlayedPitch;
    private float _comboTime;

    private void OnEnable()
    {
        _nearMissTriggeredChannel.OnEventRaised += OnNearMissTriggered;
    }
    private void OnNearMissTriggered()
    {
        if (_lastPlayTime < Time.time + _comboTime)
        {
            float pitchIncrease = 0.01f;
            _audioSource.pitch = _lastPlayedPitch + pitchIncrease;
            _audioSource.PlayOneShot(_dodgeSound);
        }

        _audioSource.pitch = Random.Range(0.9f, 1.1f);
        _audioSource.PlayOneShot(_dodgeSound);
        
        _lastPlayTime = Time.time;
    }
    private void Start()
    {
        _audioSource = GetComponent<AudioSource>();
    }

    private void OnDisable()
    {
        _nearMissTriggeredChannel.OnEventRaised -= OnNearMissTriggered;
    }
}
