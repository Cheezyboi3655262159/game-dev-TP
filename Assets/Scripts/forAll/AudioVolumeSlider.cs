using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public sealed class AudioVolumeSlider : MonoBehaviour
{
    private enum Channel { Music, SoundEffects }

    [SerializeField] private Channel channel;
    private Slider slider;
    private bool changed;

    private void Awake() => slider = GetComponent<Slider>();

    private void OnEnable()
    {
        slider.SetValueWithoutNotify(channel == Channel.Music ? MusicSettings.MusicVolume : MusicSettings.SoundVolume);
        slider.onValueChanged.AddListener(SetVolume);
    }

    private void OnDisable()
    {
        slider.onValueChanged.RemoveListener(SetVolume);
        Save();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Save();
    }

    private void SetVolume(float volume)
    {
        if (channel == Channel.Music)
            MusicSettings.SetMusicVolume(volume);
        else
            MusicSettings.SetSoundVolume(volume);
        changed = true;
    }

    private void Save()
    {
        if (!changed) return;
        PlayerPrefs.Save();
        changed = false;
    }
}
