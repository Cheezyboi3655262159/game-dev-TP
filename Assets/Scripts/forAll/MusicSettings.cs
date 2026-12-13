using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MusicSettings : MonoBehaviour
{
    private const string MusicKey = "MusicVolume";
    private const string SoundKey = "SoundEffectsVolume";
    private const string LegacyMusicKey = "MusicEnabled";
    private static MusicSettings instance;

    private readonly Dictionary<AudioSource, float> musicBaseVolumes = new();
    private readonly List<AudioSource> unloadedSources = new();

    public static float MusicVolume => Mathf.Clamp01(
        PlayerPrefs.GetFloat(MusicKey, PlayerPrefs.GetInt(LegacyMusicKey, 1) == 1 ? 1f : 0f));
    public static float SoundVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(SoundKey, 1f));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance == null)
            new GameObject("Audio Settings").AddComponent<MusicSettings>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyMusicVolume();
    }

    private void OnDestroy()
    {
        if (instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyMusicVolume();

    public static void SetMusicVolume(float volume)
    {
        PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(volume));
        if (instance != null)
            instance.ApplyMusicVolume();
    }

    public static void SetSoundVolume(float volume) => PlayerPrefs.SetFloat(SoundKey, Mathf.Clamp01(volume));

    private void ApplyMusicVolume()
    {
        foreach (AudioSource source in musicBaseVolumes.Keys)
            if (source == null)
                unloadedSources.Add(source);
        foreach (AudioSource source in unloadedSources)
            musicBaseVolumes.Remove(source);
        unloadedSources.Clear();

        int bgLayer = LayerMask.NameToLayer("BG");
        if (bgLayer < 0) return;

        float volume = MusicVolume;
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (source.gameObject.layer != bgLayer) continue;

            if (!musicBaseVolumes.TryGetValue(source, out float originalVolume))
            {
                originalVolume = source.volume;
                musicBaseVolumes.Add(source, originalVolume);
            }

            source.volume = originalVolume * volume;
            source.mute = volume <= 0f;
        }
    }
}
