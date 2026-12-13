using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

[RequireComponent(typeof(EnemyStats), typeof(EnemyHealthBar), typeof(EnemyTraits))]
public sealed class EnemyMiniBoss : MonoBehaviour
{
    [SerializeField] private string displayName = "The Billionaire";
    [SerializeField, Min(0.1f)] private float walkFor = 8f;
    [SerializeField, Min(0.1f)] private float pauseFor = 1.35f;
    [Tooltip("Portrait crop inside the idle pose, in normalized x, y, width, and height.")]
    [SerializeField] private Vector4 portraitCrop = new Vector4(0.22f, 0.64f, 0.56f, 0.36f);

    private static readonly List<RectTransform> activeBars = new();
    private RectTransform hudFrame;
    private EnemyStats stats;
    private BillionaireAbilities billionaire;
    private bool usedPauseAttack;
    private EnemyHealthBar overhead;
    private GameObject screenBar;
    private RectTransform healthFill;
    private Text healthCount;
    private Text announcement;
    private float announcementEndsAt;
    private Sprite portrait;
    private bool firstAppearance;
    private bool holdingPosition;
    private float timeLeft;

    public bool HoldingPosition => isActiveAndEnabled && holdingPosition;
    public bool ShowAttackPose => HoldingPosition && timeLeft <= pauseFor * 0.83f && timeLeft >= pauseFor * 0.18f;

    private void Awake()
    {
        stats = GetComponent<EnemyStats>();
        overhead = GetComponent<EnemyHealthBar>();
        billionaire = GetComponent<BillionaireAbilities>();
    }

    private void OnEnable()
    {
        holdingPosition = false;
        usedPauseAttack = false;
        timeLeft = walkFor;
        stats.OnDamaged += RefreshHealth;
    }

    public void SetEncounter(int number)
    {
        firstAppearance = number == 1;
    }

    private void Start()
    {
        Sprite idle = GetComponent<EnemyTraits>().RestingSprite;
        if (idle != null)
            portrait = CreatePortrait(idle);

        overhead.SetVisible(!firstAppearance);
        if (firstAppearance)
            CreateScreenBar();
        else
            overhead.SetBossIcon(portrait);
    }

    private void Update()
    {
        if (announcement != null && announcement.transform.parent.gameObject.activeSelf &&
            Time.time >= announcementEndsAt)
            announcement.transform.parent.gameObject.SetActive(false);

        if (stats.IsDead || Time.deltaTime <= 0f) return;
        timeLeft -= Time.deltaTime;
        if (holdingPosition && !usedPauseAttack && timeLeft <= pauseFor * 0.55f)
        {
            usedPauseAttack = true;
            if (billionaire != null)
                billionaire.UseNextAttack();
        }
        if (timeLeft > 0f) return;

        holdingPosition = !holdingPosition;
        usedPauseAttack = false;
        timeLeft = holdingPosition ? pauseFor : walkFor;
    }

    private Sprite CreatePortrait(Sprite idle)
    {
        Rect full = idle.rect;
        float x = Mathf.Clamp01(portraitCrop.x);
        float y = Mathf.Clamp01(portraitCrop.y);
        float width = Mathf.Min(portraitCrop.z, 1f - x);
        float height = Mathf.Min(portraitCrop.w, 1f - y);
        if (width <= 0f || height <= 0f) return null;

        Rect crop = new Rect(full.x + x * full.width, full.y + y * full.height,
            full.width * width, full.height * height);
        return Sprite.Create(idle.texture, crop, Vector2.one * 0.5f, idle.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    private void CreateScreenCanvas()
    {
        screenBar = new GameObject("Miniboss HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = screenBar.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 8;
        CanvasScaler scaler = screenBar.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    private void CreateScreenBar()
    {
        CreateScreenCanvas();
        Color gold = new Color(0.88f, 0.65f, 0.27f);
        Image frame = MakeImage("Gold Frame", screenBar.transform, gold);
        frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        frame.rectTransform.pivot = new Vector2(0.5f, 1f);
        frame.rectTransform.sizeDelta = new Vector2(550f, 78f);
        hudFrame = frame.rectTransform;
        activeBars.Add(hudFrame);
        LayoutActiveBars();
        Image panel = MakeImage("Boss Panel", frame.transform, new Color(0.10f, 0.08f, 0.07f, 0.97f));
        panel.rectTransform.anchorMin = Vector2.zero;
        panel.rectTransform.anchorMax = Vector2.one;
        panel.rectTransform.offsetMin = Vector2.one * 2f;
        panel.rectTransform.offsetMax = -Vector2.one * 2f;

        Image portraitFrame = MakeImage("Portrait Frame", panel.transform, new Color(0.28f, 0.20f, 0.13f));
        Centered(portraitFrame.rectTransform, new Vector2(-234f, 0f), new Vector2(61f, 61f));
        Image icon = MakeImage("Boss Portrait", portraitFrame.transform, Color.white);
        Centered(icon.rectTransform, Vector2.zero, new Vector2(58f, 58f));
        icon.sprite = portrait;
        icon.preserveAspect = true;
        icon.enabled = portrait != null;

        Text nameLabel = MakeLabel("Boss Name", panel.transform, displayName, 26);
        nameLabel.color = new Color(1f, 0.92f, 0.70f);
        nameLabel.alignment = TextAnchor.MiddleLeft;
        Centered(nameLabel.rectTransform, new Vector2(28f, 16f), new Vector2(451f, 34f));

        Image track = MakeImage("Health Track", panel.transform, new Color(0.26f, 0.09f, 0.07f));
        Centered(track.rectTransform, new Vector2(28f, -17f), new Vector2(451f, 22f));
        Image fill = MakeImage("Boss Health Fill", track.transform, new Color(0.87f, 0.30f, 0.18f));
        healthFill = fill.rectTransform;
        healthFill.anchorMin = Vector2.zero;
        healthFill.anchorMax = Vector2.one;
        healthFill.offsetMin = healthFill.offsetMax = Vector2.zero;
        healthCount = MakeLabel("HP", track.transform, string.Empty, 16);
        Centered(healthCount.rectTransform, Vector2.zero, new Vector2(451f, 22f));
        RefreshHealth(stats);
    }

    public void ShowAnnouncement(string message, float seconds)
    {
        if (screenBar == null)
            CreateScreenCanvas();

        if (announcement == null)
        {
            Transform parent = hudFrame != null ? hudFrame : screenBar.transform;
            Image background = MakeImage("Boss Announcement", parent, new Color(0.10f, 0.08f, 0.07f, 0.92f));
            RectTransform box = background.rectTransform;
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
            box.pivot = new Vector2(0.5f, 1f);
            box.sizeDelta = new Vector2(580f, 40f);
            box.anchoredPosition = new Vector2(0f, -87f);

            announcement = MakeLabel("Announcement Text", box, string.Empty, 21);
            Centered(announcement.rectTransform, Vector2.zero, new Vector2(560f, 36f));
            announcement.color = new Color(1f, 0.88f, 0.59f);
        }

        if (hudFrame == null)
        {
            activeBars.RemoveAll(bar => bar == null);
            RectTransform box = (RectTransform)announcement.transform.parent;
            box.anchoredPosition = new Vector2(0f, -94f - 135f * activeBars.Count);
        }

        announcement.text = message;
        announcementEndsAt = Time.time + seconds;
        announcement.transform.parent.gameObject.SetActive(true);
    }

    private void RefreshHealth(EnemyStats enemy)
    {
        if (healthFill == null) return;

        float fraction = Mathf.Clamp01(enemy.CurrentHealth / (float)enemy.MaxHealth);
        healthFill.anchorMax = new Vector2(fraction, 1f);
        healthCount.text = $"{enemy.CurrentHealth:N0} / {enemy.MaxHealth:N0}";
    }

    private static Image MakeImage(string objectName, Transform parent, Color color)
    {
        GameObject child = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        child.transform.SetParent(parent, false);
        Image image = child.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text MakeLabel(string objectName, Transform parent, string content, int fontSize)
    {
        GameObject child = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        child.transform.SetParent(parent, false);
        Text label = child.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontStyle = FontStyle.Bold;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.text = content;
        label.raycastTarget = false;
        return label;
    }

    private static void Centered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void LayoutActiveBars()
    {
        activeBars.RemoveAll(bar => bar == null);
        for (int i = 0; i < activeBars.Count; i++)
            activeBars[i].anchoredPosition = new Vector2(0f, -94f - 135f * i);
    }

    private void OnDisable()
    {
        stats.OnDamaged -= RefreshHealth;
        if (screenBar != null)
        {
            screenBar.SetActive(false);
            activeBars.Remove(hudFrame);
            LayoutActiveBars();
        }
    }

    private void OnDestroy()
    {
        if (screenBar != null) Destroy(screenBar);
        if (portrait != null) Destroy(portrait);
    }
}
