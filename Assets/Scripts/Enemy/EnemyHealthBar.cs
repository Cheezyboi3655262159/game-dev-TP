using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(EnemyStats))]
public class EnemyHealthBar : MonoBehaviour
{
    [Header("Dedicated child Canvas")]
    [SerializeField] private Vector3 localOffset = new Vector3(0f, 1.25f, 0f);
    [SerializeField] private float screenLift;
    [SerializeField] private Vector2 pixelSize = new Vector2(120f, 14f);
    [SerializeField, Min(0.001f)] private float worldScale = 0.01f;
    [SerializeField] private Color backgroundColor = new Color(0.12f, 0.12f, 0.12f, 0.9f);
    [SerializeField] private Color healthyColor = new Color(0.2f, 0.9f, 0.25f, 1f);
    [SerializeField] private Color injuredColor = new Color(0.95f, 0.12f, 0.08f, 1f);

    private EnemyStats stats;
    private EnemyTraits traits;
    private Canvas healthCanvas;
    private Image fillImage;
    private RectTransform fillRect;
    private bool showHealthBar = true;

    public void SetVisible(bool visible)
    {
        showHealthBar = visible;
        RefreshVisibility();
    }

    public void SetBossIcon(Sprite portrait)
    {
        if (healthCanvas == null || portrait == null) return;

        GameObject icon = new GameObject("Boss Portrait", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(healthCanvas.transform, false);
        RectTransform rect = (RectTransform)icon.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(-16f, 0f);
        rect.sizeDelta = new Vector2(31f, 31f);
        Image image = icon.GetComponent<Image>();
        image.sprite = portrait;
        image.preserveAspect = true;
        image.raycastTarget = false;
        healthCanvas.sortingOrder = 3;
    }

    private void Awake()
    {
        stats = GetComponent<EnemyStats>();
        traits = GetComponent<EnemyTraits>();
        CreateChildCanvas();
    }

    private void OnEnable()
    {
        if (stats == null) stats = GetComponent<EnemyStats>();
        if (stats != null) stats.OnDamaged += Refresh;
        Refresh(stats);
    }

    private void Start() => Refresh(stats);

    private void OnDisable()
    {
        if (stats != null) stats.OnDamaged -= Refresh;
    }

    private void LateUpdate()
    {
        Refresh(stats);
        RefreshVisibility();
        if (healthCanvas == null || !healthCanvas.gameObject.activeSelf) return;
        Camera viewCamera = Camera.main;
        if (viewCamera == null) return;
        if (healthCanvas.worldCamera == null) healthCanvas.worldCamera = viewCamera;
        float footingLift = traits != null ? traits.FootAlignmentLift : 0f;
        healthCanvas.transform.position = transform.TransformPoint(localOffset) +
            viewCamera.transform.up * (screenLift + footingLift);
        healthCanvas.transform.rotation = Quaternion.LookRotation(viewCamera.transform.position - healthCanvas.transform.position, viewCamera.transform.up);
    }

    private void RefreshVisibility()
    {
        if (healthCanvas == null)
            return;

        bool visible = showHealthBar && (stats == null || !stats.IsFullyCloaked);
        if (healthCanvas.gameObject.activeSelf != visible)
            healthCanvas.gameObject.SetActive(visible);
    }

    private void CreateChildCanvas()
    {
        GameObject canvasObject = new GameObject("Enemy Health Bar Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(transform, false);
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.localPosition = localOffset;
        canvasRect.localRotation = Quaternion.identity;
        canvasRect.localScale = Vector3.one * worldScale;
        canvasRect.sizeDelta = pixelSize;

        healthCanvas = canvasObject.GetComponent<Canvas>();
        healthCanvas.renderMode = RenderMode.WorldSpace;
        healthCanvas.worldCamera = Camera.main;
        healthCanvas.overrideSorting = true;
        healthCanvas.sortingOrder = 0;

        GameObject backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        backgroundObject.transform.SetParent(canvasObject.transform, false);
        Stretch(backgroundObject.GetComponent<RectTransform>());
        Image background = backgroundObject.GetComponent<Image>();
        background.color = backgroundColor;
        background.raycastTarget = false;

        GameObject fillObject = new GameObject("Health Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObject.transform.SetParent(backgroundObject.transform, false);
        fillRect = fillObject.GetComponent<RectTransform>();
        Stretch(fillRect);
        fillImage = fillObject.GetComponent<Image>();
        fillImage.type = Image.Type.Simple;
        fillImage.raycastTarget = false;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void Refresh(EnemyStats ignored)
    {
        if (stats == null || fillImage == null) return;
        float fraction = stats.MaxHealth > 0 ? Mathf.Clamp01((float)stats.CurrentHealth / stats.MaxHealth) : 0f;
        if (fillRect != null)
        {
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(fraction, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
        }
        fillImage.color = Color.Lerp(injuredColor, healthyColor, fraction);
    }
}
