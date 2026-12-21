using Iterations.Events;
using UnityEngine;
using UnityEngine.UI;

public class CloneTimerUI : MonoBehaviour
{
    [SerializeField] private Image _timerImage;

    [SerializeField] private FloatEventChannelSO _currentSpawnTimerChangedChannel;
    private void OnEnable()
    {
        _currentSpawnTimerChangedChannel.OnEventRaised += OnCurrentSpawnTimerChanged;
    }
    private void OnDisable()
    {
        _currentSpawnTimerChangedChannel.OnEventRaised -= OnCurrentSpawnTimerChanged;
    }
    private void OnCurrentSpawnTimerChanged(float obj)
    {
        _timerImage.fillAmount = obj;
    }
}
