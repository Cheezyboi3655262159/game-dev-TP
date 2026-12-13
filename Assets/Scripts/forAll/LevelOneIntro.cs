using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class LevelOneIntro : MonoBehaviour
{
    [System.Serializable]
    private sealed class Slide
    {
        public Texture2D artwork;
        [TextArea] public string caption;
        [Min(1f)] public float seconds = 6f;
        public AudioClip sound;
        [Range(0f, 1f)] public float soundVolume = 0.65f;
    }

    [SerializeField] private EnemyWaveSpawner waveSpawner;
    [SerializeField] private Slide[] slides;

    private GameObject overlay;
    private RawImage artwork;
    private AudioSource slideAudio;
    private AspectRatioFitter artworkFit;
    private Text caption;
    private Text slideCount;
    private Text nextLabel;
    private Button nextButton;
    private Font font;
    private int slideIndex;
    private float secondsLeft;
    private float previousSpeed;
    private bool playing;

    private void Awake()
    {
        if (slides == null || slides.Length == 0 ||
            System.Array.Exists(slides, slide => slide == null || slide.artwork == null))
        {
            Debug.LogError($"{gameObject.scene.name} intro is missing slide artwork.", this);
            return;
        }

        previousSpeed = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        playing = true;
    }

    private void Start()
    {
        if (!playing)
        {
            waveSpawner.StartWaves();
            return;
        }

        BuildCanvas();
        ShowSlide();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(nextButton.gameObject);
    }

    private void Update()
    {
        if (!playing || overlay == null) return;

        secondsLeft -= Time.unscaledDeltaTime;
        if (secondsLeft <= 0f)
            Advance();
    }

    private void ShowSlide()
    {
        Slide slide = slides[slideIndex];
        artwork.texture = slide.artwork;
        artworkFit.aspectRatio = (float)slide.artwork.width / slide.artwork.height;
        caption.text = slide.caption;
        slideCount.text = $"{slideIndex + 1} / {slides.Length}";
        nextLabel.text = slideIndex == slides.Length - 1 ? "Begin" : "Next";
        secondsLeft = Mathf.Max(1f, slide.seconds);
        PlaySlideSound(slide);
    }

    private void PlaySlideSound(Slide slide)
    {
        if (slideAudio != null)
            slideAudio.Stop();

        if (slide.sound == null || MusicSettings.SoundVolume <= 0f) return;

        if (slideAudio == null)
        {
            slideAudio = overlay.AddComponent<AudioSource>();
            slideAudio.playOnAwake = false;
            slideAudio.spatialBlend = 0f;
        }

        slideAudio.PlayOneShot(slide.sound, slide.soundVolume * MusicSettings.SoundVolume);
    }

    private void Advance()
    {
        if (!playing) return;
        if (slideIndex == slides.Length - 1)
        {
            Finish();
            return;
        }

        slideIndex++;
        ShowSlide();
    }

    private void Finish()
    {
        if (!playing) return;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        CloseOverlay();
        waveSpawner.StartWaves();
    }

    private void OnDisable()
    {
        if (playing)
            CloseOverlay();
    }

    private void CloseOverlay()
    {
        playing = false;
        if (overlay != null)
        {
            overlay.SetActive(false);
            Destroy(overlay);
        }
        if (Time.timeScale == 0f)
            Time.timeScale = previousSpeed;
    }

    private void BuildCanvas()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        overlay = new GameObject($"{gameObject.scene.name} Opening", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var backdrop = AddImage("Backdrop", overlay.transform, new Color(0.028f, 0.04f, 0.025f), true);
        Layout(backdrop.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var artObject = new GameObject("Slide Artwork", typeof(RectTransform), typeof(RawImage),
            typeof(AspectRatioFitter));
        artObject.transform.SetParent(backdrop.transform, false);
        artwork = artObject.GetComponent<RawImage>();
        artwork.raycastTarget = false;
        artworkFit = artObject.GetComponent<AspectRatioFitter>();
        artworkFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        bool hasCaptions = System.Array.Exists(slides, slide => !string.IsNullOrWhiteSpace(slide.caption));
        var strip = AddImage("Caption Bar", backdrop.transform, new Color(0.025f, 0.065f, 0.04f, 0.96f), false);
        Layout(strip.rectTransform, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0f, hasCaptions ? 210f : 80f));

        caption = AddText("Dialogue", strip.transform, 46, new Color(1f, 0.95f, 0.81f), TextAnchor.MiddleLeft);
        Layout(caption.rectTransform, Vector2.zero, Vector2.one, new Vector2(68f, 59f), new Vector2(-68f, -18f));
        caption.resizeTextForBestFit = true;
        caption.resizeTextMinSize = 28;
        caption.resizeTextMaxSize = 46;
        caption.gameObject.SetActive(hasCaptions);

        slideCount = AddText("Slide Count", strip.transform, 27, new Color(0.82f, 0.85f, 0.74f), TextAnchor.MiddleLeft);
        Layout(slideCount.rectTransform, Vector2.zero, Vector2.zero, new Vector2(68f, 14f), new Vector2(220f, 56f));

        AddButton("Skip Intro", strip.transform, -355f, Finish, out Text skipLabel);
        skipLabel.text = "Skip Intro";
        nextButton = AddButton("Advance", strip.transform, -68f, Advance, out nextLabel);
    }

    private Button AddButton(string title, Transform parent, float right, UnityEngine.Events.UnityAction action, out Text label)
    {
        Image face = AddImage(title, parent, new Color(0.93f, 0.73f, 0.36f), true);
        Layout(face.rectTransform, Vector2.right, Vector2.right, new Vector2(right - 245f, 16f), new Vector2(right, 65f));
        var button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.onClick.AddListener(action);
        label = AddText("Label", face.transform, 30, new Color(0.10f, 0.14f, 0.08f), TextAnchor.MiddleCenter);
        Layout(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return button;
    }

    private static Image AddImage(string title, Transform parent, Color color, bool raycastTarget)
    {
        var element = new GameObject(title, typeof(RectTransform), typeof(Image));
        element.transform.SetParent(parent, false);
        var image = element.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private Text AddText(string title, Transform parent, int size, Color color, TextAnchor alignment)
    {
        var element = new GameObject(title, typeof(RectTransform), typeof(Text));
        element.transform.SetParent(parent, false);
        var text = element.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static void Layout(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
