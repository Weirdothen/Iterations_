using Iterations.Core;
using KajoGames.CopyPaste.Analytics.Helpers;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class VolumeSettings : MonoBehaviour
{
    [Header("Volume Sliders")]
    [FormerlySerializedAs("musicSlider")]
    [SerializeField] private Slider _musicSlider;
    [FormerlySerializedAs("sfxSlider")]
    [SerializeField] private Slider _sfxSlider;

    private void OnEnable()
    {
        SyncSlidersFromService();

        if (_musicSlider != null)
        {
            _musicSlider.onValueChanged.AddListener(OnMusicSliderValueChanged);
        }

        if (_sfxSlider != null)
        {
            _sfxSlider.onValueChanged.AddListener(OnSfxSliderValueChanged);
        }
    }

    private void OnDisable()
    {
        if (_musicSlider != null)
        {
            _musicSlider.onValueChanged.RemoveListener(OnMusicSliderValueChanged);
        }

        if (_sfxSlider != null)
        {
            _sfxSlider.onValueChanged.RemoveListener(OnSfxSliderValueChanged);
        }
    }

    private void SyncSlidersFromService()
    {
        if (AudioService.Instance == null)
        {
            return;
        }

        if (_musicSlider != null)
        {
            _musicSlider.SetValueWithoutNotify(AudioService.Instance.GetMusicVolume());
        }

        if (_sfxSlider != null)
        {
            _sfxSlider.SetValueWithoutNotify(AudioService.Instance.GetSfxVolume());
        }
    }

    private void OnMusicSliderValueChanged(float value)
    {
        if (AudioService.Instance == null)
        {
            return;
        }

        AudioService.Instance.SetMusicVolume(value);
        UIAnalytics.TrackVolumeChanged("Music", AudioService.Instance.GetMusicVolume());
    }

    private void OnSfxSliderValueChanged(float value)
    {
        if (AudioService.Instance == null)
        {
            return;
        }

        AudioService.Instance.SetSfxVolume(value);
        UIAnalytics.TrackVolumeChanged("SFX", AudioService.Instance.GetSfxVolume());
    }
}
