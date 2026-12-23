using Iterations.Events;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Iterations.Core
{
    /// <summary>
    /// Turns the Restart input action into a restart request on an event channel.
    /// It only reads input; whoever listens to the channel (GameManager) performs the restart.
    /// </summary>
    public class RestartInput : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputActionReference _restartAction;

        [Header("Events - Raised by this component")]
        [SerializeField] private VoidEventChannelSO _restartRequestedChannel;

        [Header("Scene Names")]
        [Tooltip("The restart key is ignored in this scene.")]
        [SerializeField] private string _tutorialSceneName = "TutorialScene";

        private void OnEnable()
        {
            if (_restartAction == null)
            {
                Debug.LogWarning("[RestartInput] _restartAction is not assigned.", this);
                return;
            }

            _restartAction.action.performed += OnRestartPerformed;
            _restartAction.action.Enable();
        }

        private void OnDisable()
        {
            if (_restartAction == null)
            {
                return;
            }

            // NOTE(Mohamed): Do not disable the action here. Every scene has its own GameManager prefab,
            // and the duplicate destroys itself on load. Disabling the shared action from that duplicate
            // would turn the key off for the persistent instance too.
            _restartAction.action.performed -= OnRestartPerformed;
        }

        private void OnRestartPerformed(InputAction.CallbackContext context)
        {
            if (!CanRestart())
            {
                return;
            }

            if (_restartRequestedChannel != null)
            {
                _restartRequestedChannel.RaiseEvent();
            }
            else
            {
                Debug.LogWarning("[RestartInput] _restartRequestedChannel is not assigned.", this);
            }
        }

        private bool CanRestart()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                return false;
            }

            if (SceneManager.GetActiveScene().name == _tutorialSceneName)
            {
                return false;
            }

            return !IsTypingInTextField();
        }

        private bool IsTypingInTextField()
        {
            EventSystem eventSystem = EventSystem.current;

            if (eventSystem == null || eventSystem.currentSelectedGameObject == null)
            {
                return false;
            }

            GameObject selectedObject = eventSystem.currentSelectedGameObject;

            if (selectedObject.TryGetComponent(out TMP_InputField tmpInputField) && tmpInputField.isFocused)
            {
                return true;
            }

            return selectedObject.TryGetComponent(out InputField inputField) && inputField.isFocused;
        }
    }
}
