using UnityEditor;
using UnityEngine;

namespace Iterations.Events.Editor
{
    [CustomEditor(typeof(VoidEventChannelSO))]
    public class VoidEventChannelSOEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Debug", EditorStyles.boldLabel);

            if (GUILayout.Button("Raise Event"))
            {
                ((VoidEventChannelSO)target).RaiseEvent();
            }
        }
    }

    [CustomEditor(typeof(BoolEventChannelSO))]
    public class BoolEventChannelSOEditor : UnityEditor.Editor
    {
        private bool _value;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Debug", EditorStyles.boldLabel);
            _value = EditorGUILayout.Toggle("Value", _value);

            if (GUILayout.Button("Raise Event"))
            {
                ((BoolEventChannelSO)target).RaiseEvent(_value);
            }
        }
    }

    [CustomEditor(typeof(FloatEventChannelSO))]
    public class FloatEventChannelSOEditor : UnityEditor.Editor
    {
        private float _value;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Debug", EditorStyles.boldLabel);
            _value = EditorGUILayout.FloatField("Value", _value);

            if (GUILayout.Button("Raise Event"))
            {
                ((FloatEventChannelSO)target).RaiseEvent(_value);
            }
        }
    }

    [CustomEditor(typeof(IntEventChannelSO))]
    public class IntEventChannelSOEditor : UnityEditor.Editor
    {
        private int _value;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Debug", EditorStyles.boldLabel);
            _value = EditorGUILayout.IntField("Value", _value);

            if (GUILayout.Button("Raise Event"))
            {
                ((IntEventChannelSO)target).RaiseEvent(_value);
            }
        }
    }

    [CustomEditor(typeof(StringEventChannelSO))]
    public class StringEventChannelSOEditor : UnityEditor.Editor
    {
        private string _value = string.Empty;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Debug", EditorStyles.boldLabel);
            _value = EditorGUILayout.TextField("Value", _value);

            if (GUILayout.Button("Raise Event"))
            {
                ((StringEventChannelSO)target).RaiseEvent(_value);
            }
        }
    }

    [CustomEditor(typeof(ScoreResultEventChannelSO))]
    public class ScoreResultEventChannelSOEditor : UnityEditor.Editor
    {
        private float _timeSeconds;
        private bool _isNewBest;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Debug", EditorStyles.boldLabel);
            _timeSeconds = EditorGUILayout.FloatField("Time Seconds", _timeSeconds);
            _isNewBest = EditorGUILayout.Toggle("Is New Best", _isNewBest);

            if (GUILayout.Button("Raise Event"))
            {
                ((ScoreResultEventChannelSO)target).RaiseEvent(_timeSeconds, _isNewBest);
            }
        }
    }
}
