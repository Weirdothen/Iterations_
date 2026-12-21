using UnityEngine;
using UnityEngine.Events;

namespace Iterations.Events
{
    public class FloatEventChannelListener : MonoBehaviour
    {
        [SerializeField] private FloatEventChannelSO eventChannel;
        [SerializeField] private UnityEvent<float> response;

        private void OnEnable()
        {
            if (eventChannel != null)
                eventChannel.OnEventRaised += Respond;
        }

        private void OnDisable()
        {
            if (eventChannel != null)
                eventChannel.OnEventRaised -= Respond;
        }

        private void Respond(float value)
        {
            response?.Invoke(value);
        }
    }
}
