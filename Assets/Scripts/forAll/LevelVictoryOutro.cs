using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class LevelVictoryOutro : MonoBehaviour
{
    [SerializeField] private Texture2D defeatArtwork;
    [SerializeField] private Texture2D callerArtwork;
    [SerializeField, Min(0.1f)] private float defeatSeconds = 3f;
    [SerializeField, Min(0.1f)] private float callerSeconds = 3f;

    private GameObject canvasObject;
    private RawImage artwork;
    private AspectRatioFitter artworkFit;
    private AudioClip phoneRing;

    public bool IsConfigured => defeatArtwork != null && callerArtwork != null;

    public IEnumerator Play()
    {
        BuildCanvas();
        SetArtwork(defeatArtwork);
        yield return new WaitForSecondsRealtime(defeatSeconds);

        SetArtwork(callerArtwork);
        var audio = canvasObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        audio.ignoreListenerPause = true;
        phoneRing = CreatePhoneRing();
        audio.PlayOneShot(phoneRing, 0.65f * MusicSettings.SoundVolume);
        yield return new WaitForSecondsRealtime(callerSeconds);

        // The existing Victory Canvas (sorting order 100) appears above this retained slide.
        canvasObject.GetComponent<GraphicRaycaster>().enabled = false;
    }

    private void BuildCanvas()
    {
        canvasObject = new GameObject("Level 2 Ending", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;

        var backdrop = new GameObject("Black Backdrop", typeof(RectTransform), typeof(Image));
        backdrop.transform.SetParent(canvasObject.transform, false);
        var background = backdrop.GetComponent<Image>();
        background.color = Color.black;
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        background.rectTransform.offsetMin = Vector2.zero;
        background.rectTransform.offsetMax = Vector2.zero;

        var slide = new GameObject("Artwork", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        slide.transform.SetParent(backdrop.transform, false);
        artwork = slide.GetComponent<RawImage>();
        artwork.raycastTarget = false;
        artworkFit = slide.GetComponent<AspectRatioFitter>();
        artworkFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
    }

    private void SetArtwork(Texture2D texture)
    {
        artwork.texture = texture;
        artworkFit.aspectRatio = (float)texture.width / texture.height;
    }

    private static AudioClip CreatePhoneRing()
    {
        const int sampleRate = 24000;
        const float burstLength = 0.36f;
        const float gap = 0.18f;
        const float cycleLength = 1.35f;
        var samples = new float[Mathf.RoundToInt(sampleRate * 2.28f)];

        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)sampleRate;
            float withinCycle = time % cycleLength;
            float pulse = withinCycle < burstLength ? withinCycle : withinCycle - burstLength - gap;
            if (pulse < 0f || pulse >= burstLength) continue;

            float edge = Mathf.Clamp01(pulse / 0.012f) *
                Mathf.Clamp01((burstLength - pulse) / 0.06f);
            float flutter = 0.65f + 0.35f * Mathf.Cos(2f * Mathf.PI * 24f * pulse);
            float bells = 0.6f * Mathf.Sin(2f * Mathf.PI * 835f * pulse) +
                0.4f * Mathf.Sin(2f * Mathf.PI * 1090f * pulse);
            samples[i] = 0.42f * edge * flutter * bells;
        }

        var clip = AudioClip.Create("Telephone Ring", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (canvasObject != null) Destroy(canvasObject);
        if (phoneRing != null) Destroy(phoneRing);
    }
}
