using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class EagleSoundEffects : MonoBehaviour
{
    [SerializeField] private AudioClip featherLaunch;
    [SerializeField, Range(0f, 1f)] private float launchVolume = 0.45f;
    [SerializeField] private AudioClip eggFall;
    [SerializeField, Range(0f, 1f)] private float fallVolume = 0.25f;
    [SerializeField] private AudioClip eggCrack;
    [SerializeField, Range(0f, 1f)] private float crackVolume = 0.48f;

    private static AudioSource oneShots;

    public void PlayLaunch() => PlayOneShot(featherLaunch, launchVolume, gameObject.scene);
    public void PlayEggCrack() => PlayOneShot(eggCrack, crackVolume, gameObject.scene);

    public AudioSource StartEggFall(GameObject egg)
    {
        if (eggFall == null || fallVolume <= 0f) return null;

        AudioSource source = AddAudioSource(egg);
        source.clip = eggFall;
        source.volume = fallVolume * MusicSettings.SoundVolume;
        source.pitch = Time.timeScale;
        source.Play();
        return source;
    }

    internal static void PlayOneShot(AudioClip clip, float volume, Scene scene)
    {
        if (clip == null || volume <= 0f) return;

        if (oneShots == null || oneShots.gameObject.scene != scene)
        {
            var emitter = new GameObject("Eagle Sound Effects");
            SceneManager.MoveGameObjectToScene(emitter, scene);
            oneShots = AddAudioSource(emitter);
        }

        oneShots.PlayOneShot(clip, volume * MusicSettings.SoundVolume);
    }

    private static AudioSource AddAudioSource(GameObject target)
    {
        var source = target.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }
}
