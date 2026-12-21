using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace Iterations.Core
{
    public class AudioService : MonoBehaviour
    {
        public const string DEFAULT_MUSIC_PARAMETER = "MusicVolume";
        public const string DEFAULT_SFX_PARAMETER = "SFXVolume";
        public const float DEFAULT_MUSIC_VOLUME = 0.2f;
        public const float DEFAULT_SFX_VOLUME = 1.0f;
        public const float MIN_LINEAR_VOLUME = 0.0001f;
        public const float MAX_LINEAR_VOLUME = 1.0f;

        private static AudioService _instance;

        [Header("Mixer Configuration")]
        [FormerlySerializedAs("audioMixer")]
        [SerializeField] private AudioMixer _audioMixer;
        [FormerlySerializedAs("musicParameter")]
        [SerializeField] private string _musicParameter = DEFAULT_MUSIC_PARAMETER;
        [FormerlySerializedAs("sfxParameter")]
        [SerializeField] private string _sfxParameter = DEFAULT_SFX_PARAMETER;

        private bool _isDuplicate;

        public static AudioService Instance => _instance;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                _isDuplicate = true;
                return;
            }

            _instance = this;
        }

        private void OnEnable()
        {
            if (_isDuplicate)
            {
                return;
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void Start()
        {
            if (_isDuplicate)
            {
                return;
            }

            // Unity AudioMixer ignores SetFloat during Awake(); Start() is the earliest valid hook.
            ApplySavedVolumes();
        }

        private void OnDisable()
        {
            if (_isDuplicate)
            {
                return;
            }

            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        public float GetMusicVolume()
        {
            float savedVolume = PlayerPrefs.GetFloat(_musicParameter, DEFAULT_MUSIC_VOLUME);
            return Mathf.Clamp(savedVolume, MIN_LINEAR_VOLUME, MAX_LINEAR_VOLUME);
        }

        public float GetSfxVolume()
        {
            float savedVolume = PlayerPrefs.GetFloat(_sfxParameter, DEFAULT_SFX_VOLUME);
            return Mathf.Clamp(savedVolume, MIN_LINEAR_VOLUME, MAX_LINEAR_VOLUME);
        }

        public void SetMusicVolume(float linearVolume)
        {
            float clampedVolume = Mathf.Clamp(linearVolume, MIN_LINEAR_VOLUME, MAX_LINEAR_VOLUME);
            ApplyToMixer(_musicParameter, clampedVolume);
            PlayerPrefs.SetFloat(_musicParameter, clampedVolume);
        }

        public void SetSfxVolume(float linearVolume)
        {
            float clampedVolume = Mathf.Clamp(linearVolume, MIN_LINEAR_VOLUME, MAX_LINEAR_VOLUME);
            ApplyToMixer(_sfxParameter, clampedVolume);
            PlayerPrefs.SetFloat(_sfxParameter, clampedVolume);
        }

        public void ApplySavedVolumes()
        {
            ApplyToMixer(_musicParameter, GetMusicVolume());
            ApplyToMixer(_sfxParameter, GetSfxVolume());
        }

        private static float LinearToDecibels(float linearVolume)
        {
            float clampedVolume = Mathf.Clamp(linearVolume, MIN_LINEAR_VOLUME, MAX_LINEAR_VOLUME);
            return Mathf.Log10(clampedVolume) * 20f;
        }

        private void ApplyToMixer(string parameterName, float clampedLinearVolume)
        {
            if (_audioMixer == null || string.IsNullOrEmpty(parameterName))
            {
                return;
            }

            _audioMixer.SetFloat(parameterName, LinearToDecibels(clampedLinearVolume));
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplySavedVolumes();
        }
    }
}
