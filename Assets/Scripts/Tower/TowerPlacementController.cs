using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Shop, pointer placement, and tower selection controls for the tower defense level.</summary>
public class TowerPlacementController : MonoBehaviour
{
    [Serializable]
    private class ShopItem
    {
        public string displayName;
        public GameObject prefab;
        [Min(0)] public int cost = 100;
    }

    [Header("Shop")]
    [SerializeField] private ShopItem[] towers;
    [SerializeField] private LayerMask floorLayer = 1 << 6;
    [SerializeField] private LayerMask towerLayer = 1 << 8;
    [SerializeField, Min(0f)] private float rayDistance = 500f;
    [Header("Canvas UI")]
    [SerializeField] private Text cashLabel;
    [SerializeField] private Text statusLabel;
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private GameObject towerInfoPanel;
    [SerializeField, Range(0f, 1f)] private float towerInfoPanelOpacity = 0.62f;
    [SerializeField] private Text towerTitleLabel;
    [SerializeField] private Text towerStatsLabel;
    [SerializeField] private Text pathOneTitleLabel;
    [SerializeField] private Text pathOneUpgradeLabel;
    [SerializeField] private Button pathOneUpgradeButton;
    [SerializeField] private Text pathTwoTitleLabel;
    [SerializeField] private Text pathTwoUpgradeLabel;
    [SerializeField] private Button pathTwoUpgradeButton;
    [SerializeField] private Button sellTowerButton;
    [SerializeField, Range(0f, 1f)] private float sellRefundPercent = 0.5f;

    [Header("Tower Action Sounds")]
    [SerializeField] private AudioClip placementSound;
    [SerializeField] private AudioClip sellSound;
    [SerializeField] private AudioClip upgradeSound;
    [SerializeField, Range(0f, 1f)] private float towerActionVolume = 0.6f;

    [Header("Hotkeys")]
    [SerializeField] private Key tower1Hotkey = Key.Digit1;
    [SerializeField] private Key tower2Hotkey = Key.Digit2;
    [SerializeField] private Key tower3Hotkey = Key.Digit3;
    [SerializeField] private Key tower4Hotkey = Key.Digit4;
    [SerializeField] private Key tower5Hotkey = Key.Digit5;
    [SerializeField] private Key tower6Hotkey = Key.Digit6;
    [SerializeField] private Key tower7Hotkey = Key.Digit7;
    [SerializeField] private Key tower8Hotkey = Key.Digit8;
    [SerializeField] private Key tower9Hotkey = Key.Digit9;
    [SerializeField] private Key tower10Hotkey = Key.Digit0;
    [SerializeField] private Key sellTowerHotkey = Key.S;
    [SerializeField] private Key upgradePathOneHotkey = Key.Q;
    [SerializeField] private Key upgradePathTwoHotkey = Key.E;
    [SerializeField] private Key cancelPlacementHotkey = Key.Escape;

    [Header("In-game Tower Range Display")]
    [SerializeField] private Color towerRangeColor = new Color(0.25f, 0.9f, 1f, 0.95f);
    [SerializeField, Min(0.01f)] private float towerRangeLineWidth = 0.08f;
    [SerializeField, Range(24, 160)] private int towerRangeSegments = 96;
    [SerializeField] private float towerRangeGroundOffset = 0.08f;
    [SerializeField, Min(0f)] private float towerGroundLift = 0.05f;

    private readonly List<RaycastResult> pointerUiHits = new();
    private JungleLevelMap jungleMap;
    private GameObject preview;
    private AudioSource towerActionAudio;
    private Tower[] placementNeighbors;
    private float previewRadius;
    private LineRenderer placementIndicator;
    private Material placementMaterial;
    private ShopItem selectedItem;
    private Tower selectedTower;
    private Renderer[] highlightedRenderers;
    private MaterialPropertyBlock[] originalRendererBlocks;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly Color SelectedTowerColor = new Color(1f, 0.72f, 0.18f, 1f);
    private bool hasFloorPosition;
    private Vector3 floorPosition;
    private string message = "Press a number key or shop slot to preview a tower. Click the field to place it.";
    private int eagleTargetingPath = -1;
    private LineRenderer aoePreview;
    private LineRenderer towerRangeIndicator;
    private Material towerRangeMaterial;
    private static readonly Color PlacementAllowedColor = new Color(0.33f, 0.95f, 0.40f);
    private static readonly Color PlacementBlockedColor = new Color(1f, 0.28f, 0.25f);

    private void Start()
    {
        jungleMap = FindFirstObjectByType<JungleLevelMap>();
        FindTowerInfoPanelIfMissing();
        ApplyTowerInfoPanelOpacity();
        if (towerInfoPanel != null) EnsureSellTowerButton(towerInfoPanel.transform);
        if (shopPanel != null) shopPanel.SetActive(towerInfoPanel == null || !towerInfoPanel.activeSelf);
        if (PlayerMoney.Instance != null)
            PlayerMoney.Instance.OnMoneyChanged += UpdateCashLabel;
        UpdateCashLabel(PlayerMoney.Instance != null ? PlayerMoney.Instance.Money : 0);
        SetMessage(message);
    }

    private void ApplyTowerInfoPanelOpacity()
    {
        if (towerInfoPanel == null) return;
        Image panelImage = towerInfoPanel.GetComponent<Image>();
        if (panelImage == null) return;
        Color panelColor = panelImage.color;
        panelColor.a = towerInfoPanelOpacity;
        panelImage.color = panelColor;
    }

    private void FindTowerInfoPanelIfMissing()
    {
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            if (canvas == null || canvas.name != "Tower Shop Canvas") continue;
            if (shopPanel == null)
            {
                Transform shop = canvas.transform.Find("Shop Panel");
                if (shop != null) shopPanel = shop.gameObject;
            }
            if (towerInfoPanel == null)
            {
                Transform panel = canvas.transform.Find("Tower Info Panel");
                if (panel != null)
                {
                    towerInfoPanel = panel.gameObject;
                    towerTitleLabel = FindPanelComponent<Text>(panel, "Tower Title");
                    towerStatsLabel = FindPanelComponent<Text>(panel, "Tower Stats");
                    pathOneTitleLabel = FindPanelComponent<Text>(panel, "Path One Title");
                    pathOneUpgradeLabel = FindPanelComponent<Text>(panel, "Path One Upgrade");
                    pathOneUpgradeButton = FindPanelComponent<Button>(panel, "Path One Upgrade Button");
                    pathTwoTitleLabel = FindPanelComponent<Text>(panel, "Path Two Title");
                    pathTwoUpgradeLabel = FindPanelComponent<Text>(panel, "Path Two Upgrade");
                    pathTwoUpgradeButton = FindPanelComponent<Button>(panel, "Path Two Upgrade Button");
                    sellTowerButton = FindPanelComponent<Button>(panel, "Sell Tower Button");
                }
            }
            return;
        }
    }
    private static T FindPanelComponent<T>(Transform panel, string childName) where T : Component
    {
        Transform child = panel.Find(childName);
        return child != null ? child.GetComponent<T>() : null;
    }
    private void OnDisable()
    {
        if (PlayerMoney.Instance != null)
            PlayerMoney.Instance.OnMoneyChanged -= UpdateCashLabel;
        CancelPlacement();
        RestoreTowerHighlight();
        DestroyTowerRangeIndicator();
        HideAbilityButtons();
        CancelAbilityTargeting();
    }

    public void StartPlacementByIndex(int index)
    {
        if (index < 0 || index >= towers.Length || towers[index] == null || towers[index].prefab == null)
            return;
        StartPlacement(towers[index]);
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;

        if (selectedTower != null && selectedTower.IsDisabled)
        {
            string disabledMessage = selectedTower.IsBlockaded ? "Tower blocked by the Billionaire's bodyguards." : "Tower caught in a net.";
            CloseTowerInfo();
            SetMessage(disabledMessage);
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            for (int i = 0; towers != null && i < towers.Length; i++)
            {
                if (WasKeyPressed(keyboard, GetTowerHotkey(i)))
                {
                    StartPlacementByIndex(i);
                    break;
                }
            }

            if (selectedTower != null)
            {
                if (WasKeyPressed(keyboard, sellTowerHotkey))
                    SellSelectedTower();
                else if (preview == null && eagleTargetingPath < 0)
                {
                    if (WasKeyPressed(keyboard, upgradePathOneHotkey))
                        BuySelectedUpgrade(0);
                    else if (WasKeyPressed(keyboard, upgradePathTwoHotkey))
                        BuySelectedUpgrade(1);
                }
            }
        }

        Mouse mouse = Mouse.current;
        var touch = Touchscreen.current?.primaryTouch;
        bool useTouch = touch != null && (touch.press.isPressed ||
            touch.press.wasPressedThisFrame || touch.press.wasReleasedThisFrame);
        if (!useTouch && mouse == null)
            return;

        Vector2 screenPosition = useTouch ? touch.position.ReadValue() : mouse.position.ReadValue();
        bool pressed = useTouch ? touch.press.wasPressedThisFrame : mouse.leftButton.wasPressedThisFrame;
        bool cancelledTouch = useTouch && touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled;
        bool rightClick = !useTouch && mouse.rightButton.wasPressedThisFrame;
        hasFloorPosition = TryGetFloorPosition(screenPosition, out floorPosition);
        UpdateTowerRangeIndicator();

        if (selectedTower != null) RefreshTowerInfo();
        else HideAbilityButtons();
        if (eagleTargetingPath >= 0)
        {
            UpdateAirstrikePreview();
            if (rightClick || cancelledTouch || (keyboard != null && WasKeyPressed(keyboard, cancelPlacementHotkey))) CancelAbilityTargeting();
            else if (pressed && hasFloorPosition && !IsPointerOverUi(screenPosition)) ConfirmAirstrikeTarget();
            return;
        }

        if (keyboard != null && WasKeyPressed(keyboard, cancelPlacementHotkey))
        {
            CancelPlacement();
            SetMessage("Placement cancelled.");
        }

        if (rightClick || cancelledTouch)
        {
            CancelPlacement();
            CloseTowerInfo();
            SetMessage("Placement cancelled.");
        }

        if (preview != null)
        {
            if (hasFloorPosition)
                MoveToFloor(preview.transform, floorPosition);
            UpdatePlacementIndicator();

            if (pressed)
            {
                if (hasFloorPosition && !IsPointerOverUi(screenPosition))
                    PlaceSelectedTower();
                else if (!IsPointerOverUi(screenPosition))
                    SetMessage("Move the preview onto the field before placing it.");
            }

            return;
        }

        if (pressed && !cancelledTouch && !IsPointerOverUi(screenPosition))
            SelectTowerAt(screenPosition);
    }

    private void StartPlacement(ShopItem item)
    {
        CancelPlacement();
        if (PlayerMoney.Instance != null && !PlayerMoney.Instance.CanAfford(item.cost))
        {
            message = "Not enough cash.";
            SetMessage(message);
            return;
        }

        selectedItem = item;
        previewRadius = item.prefab.TryGetComponent(out Tower tower) ? tower.PlacementRadius : 0f;
        placementNeighbors = FindObjectsByType<Tower>(FindObjectsSortMode.None);
        preview = Instantiate(item.prefab);
        placementIndicator = CreateGroundRing("Placement Radius", out placementMaterial);
        placementIndicator.enabled = false;
        preview.name = $"{item.prefab.name} (Placement Preview)";
        if (selectedTower != null)
            CloseTowerInfo();
        SetMessage("Click the field to place • Esc or right-click cancels • S sells the selected tower.");
        foreach (Behaviour behaviour in preview.GetComponentsInChildren<Behaviour>())
        {
            behaviour.enabled = false;
        }

        foreach (Collider collider in preview.GetComponentsInChildren<Collider>())
            collider.enabled = false;
    }

    private Key GetTowerHotkey(int index)
    {
        switch (index)
        {
            case 0: return tower1Hotkey;
            case 1: return tower2Hotkey;
            case 2: return tower3Hotkey;
            case 3: return tower4Hotkey;
            case 4: return tower5Hotkey;
            case 5: return tower6Hotkey;
            case 6: return tower7Hotkey;
            case 7: return tower8Hotkey;
            case 8: return tower9Hotkey;
            case 9: return tower10Hotkey;
            default: return Key.None;
        }
    }

    private static bool WasKeyPressed(Keyboard keyboard, Key key)
    {
        return keyboard != null && key != Key.None && keyboard[key].wasPressedThisFrame;
    }

    private void PlaceSelectedTower()
    {
        if (selectedItem == null || !hasFloorPosition)
            return;

        string terrainBlock = GetTerrainPlacementBlock();
        if (terrainBlock != null)
        {
            SetMessage(terrainBlock);
            return;
        }

        if (!CanPlaceAt(floorPosition, FindObjectsByType<Tower>(FindObjectsSortMode.None)))
        {
            SetMessage("Too close to another tower.");
            CancelPlacement();
            return;
        }

        if (PlayerMoney.Instance != null && !PlayerMoney.Instance.TrySpend(selectedItem.cost))
        {
            message = "Not enough cash.";
            SetMessage(message);
            CancelPlacement();
            return;
        }

        GameObject placed = Instantiate(selectedItem.prefab);
        placed.name = GetDisplayName(selectedItem);
        Tower placedTower = placed.GetComponent<Tower>();
        if (placedTower != null) placedTower.RegisterPurchaseCost(selectedItem.cost);
        MoveToFloor(placed.transform, floorPosition);
        PlayTowerActionSound(placementSound);
        message = $"Placed {GetDisplayName(selectedItem)}.";
        SetMessage(message);
        CancelPlacement();
    }

    private bool CanPlaceAt(Vector3 position, Tower[] neighbors)
    {
        foreach (Tower tower in neighbors)
        {
            if (!IsSelectableTower(tower)) continue;
            float separation = previewRadius + tower.PlacementRadius;
            float dx = tower.transform.position.x - position.x;
            float dz = tower.transform.position.z - position.z;
            if (dx * dx + dz * dz < separation * separation)
                return false;
        }
        return true;
    }

    private void UpdatePlacementIndicator()
    {
        placementIndicator.enabled = hasFloorPosition;
        if (!hasFloorPosition) return;

        bool allowed = GetTerrainPlacementBlock() == null && CanPlaceAt(floorPosition, placementNeighbors);
        Color color = allowed ? PlacementAllowedColor : PlacementBlockedColor;
        placementIndicator.startColor = color;
        placementIndicator.endColor = color;
        DrawGroundRing(placementIndicator, floorPosition + Vector3.up * towerRangeGroundOffset, previewRadius);
    }

    private string GetTerrainPlacementBlock()
    {
        if (jungleMap == null) return null;
        if (BillionaireBlockade.Blocks(gameObject.scene, floorPosition, previewRadius))
            return "The Billionaire's bodyguards are blocking this area.";
        if (jungleMap.IsOnRoad(floorPosition)) return "Place towers off the enemy road.";
        return jungleMap.IsOnScenery(floorPosition) ? "Place towers on open grass." : null;
    }

    private void SelectTowerAt(Vector2 screenPosition)
    {
        Camera camera = Camera.main;
        if (camera == null) return;

        Ray ray = camera.ScreenPointToRay(screenPosition);
        int mask = floorLayer.value | towerLayer.value;
        bool hitScene = Physics.Raycast(ray, out RaycastHit hit, rayDistance, mask, QueryTriggerInteraction.Ignore);
        Tower tower = hitScene ? hit.collider.GetComponentInParent<Tower>() : null;
        if (!IsSelectableTower(tower))
            tower = FindTowerSpriteAt(ray, hitScene ? hit.distance : rayDistance);

        if (tower != null && tower.IsDisabled)
        {
            SetMessage(tower.IsBlockaded ? "Wait for the Billionaire's bodyguards to leave." : "Wait for the net to come off.");
            return;
        }

        if (tower != null)
            ShowTowerInfo(tower);
        else
            CloseTowerInfo();
    }

    private bool IsSelectableTower(Tower tower)
    {
        return tower != null && tower.isActiveAndEnabled &&
            (towerLayer.value & (1 << tower.gameObject.layer)) != 0;
    }

    private Tower FindTowerSpriteAt(Ray ray, float maxDistance)
    {
        Tower best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (Tower tower in FindObjectsByType<Tower>(FindObjectsSortMode.None))
        {
            if (!IsSelectableTower(tower)) continue;
            SpriteRenderer sprite = tower.GetComponentInChildren<SpriteRenderer>();
            if (sprite == null || !sprite.enabled || sprite.sprite == null) continue;

            Transform visual = sprite.transform;
            Plane plane = new Plane(visual.forward, visual.position);
            if (!plane.Raycast(ray, out float distance) || distance > maxDistance) continue;

            Vector3 worldPoint = ray.GetPoint(distance);
            Vector3 point = visual.InverseTransformPoint(worldPoint);
            Bounds bounds = sprite.sprite.bounds;
            if (sprite.flipX) point.x = -point.x;
            if (sprite.flipY) point.y = -point.y;
            if (point.x < bounds.min.x || point.x > bounds.max.x ||
                point.y < bounds.min.y || point.y > bounds.max.y) continue;

            float centerDistance = (worldPoint - visual.TransformPoint(bounds.center)).sqrMagnitude;
            if (centerDistance >= bestDistance) continue;
            bestDistance = centerDistance;
            best = tower;
        }
        return best;
    }

    private void ShowTowerInfo(Tower tower)
    {
        if (selectedTower != tower)
        {
            RestoreTowerHighlight();
            ApplyTowerHighlight(tower);
        }
        if (shopPanel != null) shopPanel.SetActive(false);
        selectedTower = tower;
        if (towerInfoPanel != null)
            towerInfoPanel.SetActive(true);
        EnsureAbilityButtons();
        CreateTowerRangeIndicator();
        RefreshTowerInfo();
    }

    public void CloseTowerInfo()
    {
        RestoreTowerHighlight();
        CancelAbilityTargeting();
        DestroyTowerRangeIndicator();
        HideAbilityButtons();
        selectedTower = null;
        if (towerInfoPanel != null)
            towerInfoPanel.SetActive(false);
        if (shopPanel != null) shopPanel.SetActive(true);
    }

    private void ApplyTowerHighlight(Tower tower)
    {
        if (tower == null)
            return;

        highlightedRenderers = tower.GetComponentsInChildren<Renderer>();
        originalRendererBlocks = new MaterialPropertyBlock[highlightedRenderers.Length];
        for (int i = 0; i < highlightedRenderers.Length; i++)
        {
            Renderer renderer = highlightedRenderers[i];
            originalRendererBlocks[i] = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(originalRendererBlocks[i]);

            MaterialPropertyBlock highlighted = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(highlighted);
            highlighted.SetColor(BaseColorId, SelectedTowerColor);
            highlighted.SetColor(LegacyColorId, SelectedTowerColor);
            renderer.SetPropertyBlock(highlighted);
        }
    }

    private void RestoreTowerHighlight()
    {
        if (highlightedRenderers != null && originalRendererBlocks != null)
        {
            for (int i = 0; i < highlightedRenderers.Length; i++)
            {
                if (highlightedRenderers[i] != null)
                    highlightedRenderers[i].SetPropertyBlock(originalRendererBlocks[i]);
            }
        }

        highlightedRenderers = null;
        originalRendererBlocks = null;
    }

    private void CreateTowerRangeIndicator()
    {
        DestroyTowerRangeIndicator();
        if (selectedTower == null) return;

        towerRangeIndicator = CreateGroundRing($"{selectedTower.name} Range Display", out towerRangeMaterial);
    }

    private LineRenderer CreateGroundRing(string objectName, out Material material)
    {
        LineRenderer ring = new GameObject(objectName).AddComponent<LineRenderer>();
        ring.useWorldSpace = true;
        ring.loop = true;
        ring.positionCount = Mathf.Max(24, towerRangeSegments);
        ring.startWidth = towerRangeLineWidth;
        ring.endWidth = towerRangeLineWidth;
        material = new Material(Shader.Find("Sprites/Default"));
        ring.material = material;
        return ring;
    }

    private void UpdateTowerRangeIndicator()
    {
        if (selectedTower == null)
        {
            if (towerRangeIndicator != null) DestroyTowerRangeIndicator();
            return;
        }
        if (towerRangeIndicator == null) CreateTowerRangeIndicator();

        float range = Mathf.Max(0f, selectedTower.CombatStats.range);
        int segments = Mathf.Max(24, towerRangeSegments);
        towerRangeIndicator.positionCount = segments;
        towerRangeIndicator.startWidth = towerRangeLineWidth;
        towerRangeIndicator.endWidth = towerRangeLineWidth;
        towerRangeIndicator.startColor = towerRangeColor;
        towerRangeIndicator.endColor = towerRangeColor;

        Vector3 center = selectedTower.transform.position;
        if (Physics.Raycast(center + Vector3.up * 5f, Vector3.down, out RaycastHit floor, rayDistance,
            floorLayer, QueryTriggerInteraction.Ignore))
        {
            center = floor.point;
        }
        towerRangeIndicator.enabled = range > 0f;
        DrawGroundRing(towerRangeIndicator, center + Vector3.up * towerRangeGroundOffset, range);
    }

    private static void DrawGroundRing(LineRenderer ring, Vector3 center, float radius)
    {
        int segments = ring.positionCount;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
        }
    }

    private void DestroyTowerRangeIndicator()
    {
        if (towerRangeIndicator != null) Destroy(towerRangeIndicator.gameObject);
        towerRangeIndicator = null;
        if (towerRangeMaterial != null) Destroy(towerRangeMaterial);
        towerRangeMaterial = null;
    }
    public void BuySelectedUpgrade(int pathIndex)
    {
        if (selectedTower == null || selectedTower.IsDisabled)
            return;

        UpgradeTier upgrade = selectedTower.GetNextUpgrade(pathIndex);
        if (upgrade == null)
        {
            SetMessage("No upgrade available on that path.");
            return;
        }

        if (!selectedTower.CanBuyUpgradeOnPath(pathIndex))
        {
            SetMessage("One path can reach tier 3, which limits the other path to tier 2.");
            RefreshTowerInfo();
            return;
        }

        if (PlayerMoney.Instance == null || !PlayerMoney.Instance.TrySpend(upgrade.cost))
        {
            SetMessage("Not enough cash for that upgrade.");
            return;
        }

        if (!selectedTower.BuyUpgrade(pathIndex))
        {
            PlayerMoney.Instance.Add(upgrade.cost);
            SetMessage("That upgrade could not be applied.");
            return;
        }

        PlayTowerActionSound(upgradeSound);
        SetMessage($"Bought {upgrade.upgradeName} for {selectedTower.name}.");
        RefreshTowerInfo();
    }

    private void EnsureSellTowerButton(Transform panel)
    {
        Transform child = panel.Find("Sell Tower Button");
        if (child == null)
        {
            GameObject buttonObject = new GameObject("Sell Tower Button", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(panel, false);
            RectTransform rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 78f);
            rect.sizeDelta = new Vector2(-40f, 46f);
            Image image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.55f, 0.18f, 0.16f, 1f);
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero; labelRect.offsetMax = Vector2.zero;
            Text label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 16; label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter; label.color = Color.white; label.raycastTarget = false;
            child = buttonObject.transform;
        }

        sellTowerButton = child.GetComponent<Button>();
        if (sellTowerButton != null && sellTowerButton.onClick.GetPersistentEventCount() == 0)
        {
            sellTowerButton.onClick.RemoveListener(SellSelectedTower);
            sellTowerButton.onClick.AddListener(SellSelectedTower);
        }
    }

    private void RefreshSellButton()
    {
        if (sellTowerButton == null || selectedTower == null) return;
        int refund = CalculateSellRefund(selectedTower);
        sellTowerButton.interactable = PlayerMoney.Instance != null;
        Text label = sellTowerButton.GetComponentInChildren<Text>();
        if (label != null) label.text = $"SELL TOWER   +${refund}";
    }

    private int CalculateSellRefund(Tower tower)
    {
        if (tower == null) return 0;
        int investment = tower.TotalInvestment;
        if (tower.PurchaseCost <= 0)
            investment += FindShopCostForTower(tower);
        return Mathf.Max(0, Mathf.RoundToInt(investment * sellRefundPercent));
    }

    private int FindShopCostForTower(Tower tower)
    {
        string towerName = tower.name.Replace("(Clone)", "").Trim();
        foreach (ShopItem item in towers)
        {
            if (item == null || item.prefab == null) continue;
            if (item.prefab.name == towerName || GetDisplayName(item) == towerName)
                return item.cost;
        }
        return 0;
    }
    public void SellSelectedTower()
    {
        SellTower(selectedTower);
    }

    internal void SellTower(Tower towerToSell, bool forcedByBodyguards = false)
    {
        if (!IsSelectableTower(towerToSell) || (!forcedByBodyguards && towerToSell.IsDisabled))
            return;

        int refund = CalculateSellRefund(towerToSell);
        string soldName = towerToSell.name;
        if (towerToSell == selectedTower)
            CloseTowerInfo();

        if (!towerToSell.TryGetComponent(out TowerSpriteAnimation animation) || !animation.PlaySale())
        {
            towerToSell.gameObject.SetActive(false);
            Destroy(towerToSell.gameObject);
        }

        if (PlayerMoney.Instance != null) PlayerMoney.Instance.Add(refund);
        PlayTowerActionSound(sellSound);
        SetMessage(forcedByBodyguards
            ? $"Bodyguards sold {soldName} for ${refund} refund."
            : $"Sold {soldName} for ${refund} refund.");
    }

    private void PlayTowerActionSound(AudioClip clip)
    {
        if (clip == null || towerActionVolume <= 0f) return;

        if (towerActionAudio == null)
        {
            towerActionAudio = gameObject.AddComponent<AudioSource>();
            towerActionAudio.playOnAwake = false;
            towerActionAudio.spatialBlend = 0f;
        }

        towerActionAudio.PlayOneShot(clip, towerActionVolume * MusicSettings.SoundVolume);
    }

    private void RefreshTowerInfo()
    {
        if (selectedTower == null)
            return;

        TowerStats stats = selectedTower.CombatStats;
        if (towerTitleLabel != null)
            towerTitleLabel.text = selectedTower.name;
        if (towerStatsLabel != null)
        {
            towerStatsLabel.text = $"Damage: {stats.damage}    Range: {stats.range:0.##}\n" +
                                   $"Attack rate: {stats.attacksPerSecond:0.##}/s\n" +
                                   $"Income: ${stats.incomePerPayout} every {stats.IncomeIntervalSafe:0.##}s";
            if (stats.applyDamageOverTime)
                towerStatsLabel.text += $"\nDoT: {stats.dotDamagePerTick} every {stats.dotTickInterval:0.##}s for {stats.dotDuration:0.##}s";
        }

        RefreshPathInfo(0, selectedTower.PathOne, pathOneTitleLabel, pathOneUpgradeLabel, pathOneUpgradeButton);
        RefreshPathInfo(1, selectedTower.PathTwo, pathTwoTitleLabel, pathTwoUpgradeLabel, pathTwoUpgradeButton);
        RefreshSellButton();
        RefreshAbilityButton(0);
        RefreshAbilityButton(1);
    }

    private void RefreshPathInfo(int pathIndex, TowerPath path, Text pathTitle, Text upgradeLabel, Button upgradeButton)
    {
        if (pathTitle != null)
            pathTitle.text = path != null ? $"Path {pathIndex + 1}: {path.pathName} ({selectedTower.GetTiersBought(pathIndex)}/{TowerPath.TierCount})" : $"Path {pathIndex + 1}: Unassigned";

        UpgradeTier upgrade = path != null ? selectedTower.GetNextUpgrade(pathIndex) : null;
        bool crossPathLocked = upgrade != null && !selectedTower.CanBuyUpgradeOnPath(pathIndex);
        if (upgradeLabel != null)
        {
            upgradeLabel.text = crossPathLocked
                ? "Locked: the other path has reached tier 3. This path is limited to tier 2."
                : upgrade != null
                ? $"{upgrade.upgradeName}\n{upgrade.description}"
                : path != null ? "All tiers purchased." : "Assign a Tower Path in the Tower Inspector.";
        }

        if (upgradeButton != null)
        {
            bool canBuy = upgrade != null && !crossPathLocked && PlayerMoney.Instance != null && PlayerMoney.Instance.CanAfford(upgrade.cost);
            upgradeButton.interactable = canBuy;
            Text buttonLabel = upgradeButton.GetComponentInChildren<Text>();
            if (buttonLabel != null)
            {
                Key hotkey = pathIndex == 0 ? upgradePathOneHotkey : upgradePathTwoHotkey;
                string hint = hotkey == Key.None ? string.Empty : $" [{Keyboard.current?[hotkey].displayName ?? hotkey.ToString()}]";
                buttonLabel.text = upgrade == null ? "MAX / NO PATH" : crossPathLocked ? "LOCKED (MAX TIER 2)" :
                    $"Upgrade  ${upgrade.cost}{hint}";
            }
        }
    }

    private Transform GetAbilityButtonParent()
    {
        if (towerInfoPanel == null) return null;
        Canvas canvas = towerInfoPanel.GetComponentInParent<Canvas>();
        return canvas != null ? canvas.transform : towerInfoPanel.transform;
    }

    private void EnsureAbilityButtons()
    {
        Transform parent = GetAbilityButtonParent();
        if (parent == null) return;
        EnsureAbilityButton(parent, 0, 34f);
        EnsureAbilityButton(parent, 1, -34f);
    }

    private void EnsureAbilityButton(Transform parent, int pathIndex, float verticalOffset)
    {
        string objectName = pathIndex == 0 ? "Path One Ability Button" : "Path Two Ability Button";
        if (parent.Find(objectName) != null) return;

        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.52f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-8f, verticalOffset);
        rect.sizeDelta = new Vector2(230f, 52f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.20f, 0.39f, 0.31f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        Button styleSource = pathIndex == 0 ? pathOneUpgradeButton : pathTwoUpgradeButton;
        if (styleSource != null && styleSource.image != null && styleSource.image.sprite != null)
        {
            Image source = styleSource.image;
            image.sprite = source.sprite;
            image.type = source.type;
            image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            image.color = source.color;
            button.colors = styleSource.colors;
        }
        button.onClick.AddListener(() => UseSelectedPathAbility(pathIndex));

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(buttonObject.transform, false);
        RectTransform labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        Text label = labelObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 16;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
        buttonObject.SetActive(false);
    }

    private void HideAbilityButtons()
    {
        Transform parent = GetAbilityButtonParent();
        if (parent == null) return;
        Transform first = parent.Find("Path One Ability Button");
        Transform second = parent.Find("Path Two Ability Button");
        if (first != null) first.gameObject.SetActive(false);
        if (second != null) second.gameObject.SetActive(false);
    }
    private void RefreshAbilityButton(int pathIndex)
    {
        Transform parent = GetAbilityButtonParent();
        if (parent == null) return;
        Transform child = parent.Find(pathIndex == 0 ? "Path One Ability Button" : "Path Two Ability Button");
        if (child == null) return;
        if (selectedTower == null)
        {
            child.gameObject.SetActive(false);
            return;
        }

        Button button = child.GetComponent<Button>();
        Text label = child.GetComponentInChildren<Text>();
        TowerAbilityRuntime runtime = selectedTower.GetComponent<TowerAbilityRuntime>();
        TowerPathAbilitySettings ability = runtime != null ? runtime.GetAbility(pathIndex) : null;
        child.gameObject.SetActive(ability != null);
        if (ability == null) return;

        float cooldown = runtime.GetCooldown(pathIndex);
        bool ready = cooldown <= 0f;
        button.interactable = ready;
        string prefix = ability.abilityType == TowerPathAbilityType.EagleAirstrike ? "Target" : "Use";
        if (label != null)
            label.text = ready ? $"{prefix} {ability.abilityName}" : $"{ability.abilityName}  ({cooldown:0.0}s)";
    }
    public void UseSelectedPathAbility(int pathIndex)
    {
        if (selectedTower == null || selectedTower.IsDisabled) return;
        TowerAbilityRuntime runtime = selectedTower.GetComponent<TowerAbilityRuntime>();
        TowerPathAbilitySettings ability = runtime != null ? runtime.GetAbility(pathIndex) : null;
        if (ability == null || !runtime.CanUse(pathIndex)) return;
        if (ability.abilityType == TowerPathAbilityType.EagleAirstrike)
        {
            eagleTargetingPath = pathIndex;
            CreateAoePreview();
            SetMessage("Click a spot within the highlighted strike range. Right-click or Esc to cancel.");
        }
        else if (runtime.Use(pathIndex, selectedTower.transform.position))
        {
            SetMessage($"Used {ability.abilityName}.");
            RefreshTowerInfo();
        }
    }

    private void CreateAoePreview()
    {
        if (aoePreview != null) Destroy(aoePreview.gameObject);
        GameObject ring = new GameObject("Airstrike AOE Preview");
        aoePreview = ring.AddComponent<LineRenderer>(); aoePreview.useWorldSpace = true; aoePreview.loop = true; aoePreview.positionCount = 64;
        aoePreview.startWidth = 0.12f; aoePreview.endWidth = 0.12f; aoePreview.material = new Material(Shader.Find("Sprites/Default"));
    }

    private void UpdateAirstrikePreview()
    {
        if (aoePreview == null || selectedTower == null) return;
        TowerAbilityRuntime runtime = selectedTower.GetComponent<TowerAbilityRuntime>();
        TowerPathAbilitySettings a = runtime != null ? runtime.GetAbility(eagleTargetingPath) : null;
        if (a == null) { CancelAbilityTargeting(); return; }
        bool inRange = hasFloorPosition && FlatDistance(selectedTower.transform.position, floorPosition) <= runtime.GetAbilityRange(eagleTargetingPath);
        aoePreview.startColor = aoePreview.endColor = inRange ? Color.green : Color.red;
        Vector3 center = hasFloorPosition ? floorPosition + Vector3.up * 0.12f : selectedTower.transform.position + Vector3.up * 0.12f;
        for (int i = 0; i < aoePreview.positionCount; i++) { float angle = i * Mathf.PI * 2f / aoePreview.positionCount; aoePreview.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * a.radius); }
    }

    private void ConfirmAirstrikeTarget()
    {
        TowerAbilityRuntime runtime = selectedTower != null ? selectedTower.GetComponent<TowerAbilityRuntime>() : null;
        if (runtime == null || FlatDistance(selectedTower.transform.position, floorPosition) > runtime.GetAbilityRange(eagleTargetingPath)) { SetMessage("That spot is outside the airstrike range."); return; }
        int path = eagleTargetingPath; Vector3 point = floorPosition;
        CancelAbilityTargeting();
        runtime.Use(path, point); SetMessage("Airstrike launched."); RefreshTowerInfo();
    }

    private void CancelAbilityTargeting()
    {
        eagleTargetingPath = -1;
        if (aoePreview != null) Destroy(aoePreview.gameObject);
        aoePreview = null;
    }

    private static float FlatDistance(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
    private bool TryGetFloorPosition(Vector2 screenPosition, out Vector3 position)
    {
        position = default;
        if (Camera.main == null)
            return false;

        Ray ray = Camera.main.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, rayDistance, floorLayer, QueryTriggerInteraction.Ignore))
            return false;

        position = hit.point;
        return true;
    }

    private void MoveToFloor(Transform target, Vector3 point)
    {
        float bottomOffset = 0f;
        bool found = false;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bottomOffset = target.position.y - renderer.bounds.min.y; found = true; }
            else bottomOffset = Mathf.Max(bottomOffset, target.position.y - renderer.bounds.min.y);
        }

        foreach (Collider collider in target.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || !collider.gameObject.activeInHierarchy)
                continue;

            if (!found) { bottomOffset = target.position.y - collider.bounds.min.y; found = true; }
            else bottomOffset = Mathf.Max(bottomOffset, target.position.y - collider.bounds.min.y);
        }

        target.position = new Vector3(point.x, point.y + bottomOffset + towerGroundLift, point.z);
        if (target.TryGetComponent(out TowerSpriteAnimation animation))
            animation.SetGroundCenter(point);
    }

    private bool IsPointerOverUi(Vector2 position)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;

        pointerUiHits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = position }, pointerUiHits);
        foreach (RaycastResult hit in pointerUiHits)
            if (hit.module is GraphicRaycaster)
                return true;
        return false;
    }

    private void CancelPlacement()
    {
        if (preview != null)
            Destroy(preview);
        preview = null;
        selectedItem = null;
        placementNeighbors = null;
        if (placementIndicator != null) Destroy(placementIndicator.gameObject);
        if (placementMaterial != null) Destroy(placementMaterial);
        placementIndicator = null;
        placementMaterial = null;
    }

    private static string GetDisplayName(ShopItem item)
    {
        return string.IsNullOrWhiteSpace(item.displayName) ? item.prefab.name : item.displayName;
    }

    private void UpdateCashLabel(int amount)
    {
        if (cashLabel != null)
            cashLabel.text = $"Cash: ${amount:N0}";
        RefreshTowerInfo();
    }

    private void SetMessage(string value)
    {
        if (statusLabel != null)
            statusLabel.text = value;
    }
}
