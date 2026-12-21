using System;
using UnityEngine;

namespace Iterations.Events
{
    [Serializable]
    public readonly struct ScoreResultPayload
    {
        public readonly float TimeSeconds;
        public readonly bool IsNewBest;

        public ScoreResultPayload(float timeSeconds, bool isNewBest)
        {
            TimeSeconds = timeSeconds;
            IsNewBest = isNewBest;
        }
    }

    [CreateAssetMenu(menuName = "Events/Score Result Event Channel")]
    public class ScoreResultEventChannelSO : ScriptableObject
    {
        private static int _currentSessionId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _currentSessionId++;
        }

        public event Action<ScoreResultPayload> OnEventRaised;

        [NonSerialized] private int _resultSessionId = -1;
        [NonSerialized] private bool _hasLatestResult;
        [NonSerialized] private ScoreResultPayload _latestResult;

        public bool HasLatestResult => _hasLatestResult && _resultSessionId == _currentSessionId;
        public ScoreResultPayload LatestResult => HasLatestResult ? _latestResult : default;

        private void OnEnable()
        {
            ClearLatestResult();
        }

        public void RaiseEvent(float timeSeconds, bool isNewBest)
        {
            RaiseEvent(new ScoreResultPayload(timeSeconds, isNewBest));
        }

        public void RaiseEvent(ScoreResultPayload payload)
        {
            _latestResult = payload;
            _hasLatestResult = true;
            _resultSessionId = _currentSessionId;
            OnEventRaised?.Invoke(payload);
        }

        public void ClearLatestResult()
        {
            _hasLatestResult = false;
            _latestResult = default;
        }
    }
}
