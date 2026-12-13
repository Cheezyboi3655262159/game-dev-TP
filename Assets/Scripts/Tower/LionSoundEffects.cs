using UnityEngine;

[DisallowMultipleComponent]
public sealed class LionSoundEffects : MonoBehaviour
{
    [SerializeField] private AudioClip scratch;
    [SerializeField, Range(0f, 1f)] private float scratchVolume = 0.45f;
    [SerializeField] private AudioClip roar;
    [SerializeField, Range(0f, 1f)] private float roarVolume = 0.65f;

    private AudioSource source;

    public void PlayScratch() => Play(scratch, scratchVolume);
    public void PlayRoar() => Play(roar, roarVolume);

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null || volume <= 0f) return;

        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        source.PlayOneShot(clip, volume * MusicSettings.SoundVolume);
    }
}
