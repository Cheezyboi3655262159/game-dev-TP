using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Desktop shop and mouse placement controls for the tower defense level.</summary>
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

    [Header("In-game Tower Range Display")]
    [SerializeField] private Color towerRangeColor = new Color(0.25f, 0.9f, 1f, 0.95f);
    [SerializeField, Min(0.01f)] private float towerRangeLineWidth = 0.08f;
    [SerializeField, Range(24, 160)] private int towerRangeSegments = 96;
    [SerializeField] private float towerRangeGroundOffset = 0.08f;

    private GameObject preview;
    private ShopItem selectedItem;
    private Tower selectedTower;
    private Renderer[] highlightedRenderers;
    private MaterialPropertyBlock[] originalRendererBlocks;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly Color SelectedTowerColor = new Color(1f, 0.72f, 0.18f, 1f);
    private bool hasFloorPosition;
    private Vector3 floorPosition;
    private string message = "Drag a tower button to place it. Click any placed tower to view its stats and paths.";
    private int eagleTargetingPath = -1;
    private LineRenderer aoePreview;
    private LineRenderer towerRangeIndicator;
    private Material towerRangeMaterial;

    private void Start()
    {
        FindTowerInfoPanelIfMissing();
        if (towerInfoPanel != null) EnsureSellTowerButton(towerInfoPanel.transform);
        if (shopPanel != null) shopPanel.SetActive(towerInfoPanel == null || !towerInfoPanel.activeSelf);
        if (PlayerMoney.Instance != null)
            PlayerMoney.Instance.OnMoneyChanged += UpdateCashLabel;
        UpdateCashLabel(PlayerMoney.Instance != null ? PlayerMoney.Instance.Money : 0);
        SetMessage(message);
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
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        Vector2 screenPosition = mouse.position.ReadValue();
        hasFloorPosition = TryGetFloorPosition(screenPosition, out floorPosition);
        UpdateTowerRangeIndicator();

        if (selectedTower != null) RefreshTowerInfo();
        else HideAbilityButtons();
        if (eagleTargetingPath >= 0)
        {
            UpdateAirstrikePreview();
            if (mouse.rightButton.wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)) CancelAbilityTargeting();
            else if (mouse.leftButton.wasPressedThisFrame && hasFloorPosition && !IsPointerOverShop()) ConfirmAirstrikeTarget();
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelPlacement();
            SetMessage("Placement cancelled.");
        }

        if (mouse.rightButton.wasPressedThisFrame)
        {
            CancelPlacement();
            CloseTowerInfo();
            SetMessage("Placement cancelled.");
        }

        if (preview != null)
        {
            if (hasFloorPosition)
                MoveToFloor(preview.transform, floorPosition);

            if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (!IsPointerOverShop())
                    PlaceSelectedTower();
                else
                    CancelPlacement();
            }

            return;
        }

        if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverShop())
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
        preview = Instantiate(item.prefab);
        preview.name = $"{item.prefab.name} (Placement Preview)";
        SetMessage("Release over the field to place • Esc or right-click to cancel.");
        foreach (Behaviour behaviour in preview.GetComponentsInChildren<Behaviour>())
        {
            behaviour.enabled = false;
        }

        foreach (Collider collider in preview.GetComponentsInChildren<Collider>())
            collider.enabled = false;
    }

    private void PlaceSelectedTower()
    {
        if (selectedItem == null || !hasFloorPosition)
            return;

        if (PlayerMoney.Instance != null && !PlayerMoney.Instance.TrySpend(selectedItem.cost))
        {
            message = "Not enough cash.";
            SetMessage(message);
            CancelPlacement();
            return;
        }

        GameObject placed = Instantiate(selectedItem.prefab);
        Tower placedTower = placed.GetComponent<Tower>();
        if (placedTower != null) placedTower.RegisterPurchaseCost(selectedItem.cost);
        MoveToFloor(placed.transform, floorPosition);
        message = $"Placed {GetDisplayName(selectedItem)}.";
        SetMessage(message);
        CancelPlacement();
    }

    private void SelectTowerAt(Vector2 screenPosition)
    {
        Ray ray = Camera.main != null ? Camera.main.ScreenPointToRay(screenPosition) : default;
        int mask = floorLayer.value | towerLayer.value;
        if (!Physics.Raycast(ray, out RaycastHit hit, rayDistance, mask, QueryTriggerInteraction.Ignore))
        {
            CloseTowerInfo();
            return;
        }

        Tower tower = hit.collider.GetComponentInParent<Tower>();
        if (tower == null || (towerLayer.value & (1 << tower.gameObject.layer)) == 0)
        {
            CloseTowerInfo();
            return;
        }

        ShowTowerInfo(tower);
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

        GameObject ring = new GameObject($"{selectedTower.name} Range Display");
        towerRangeIndicator = ring.AddComponent<LineRenderer>();
        towerRangeIndicator.useWorldSpace = true;
        towerRangeIndicator.loop = true;
        towerRangeIndicator.positionCount = Mathf.Max(24, towerRangeSegments);
        towerRangeIndicator.startWidth = towerRangeLineWidth;
        towerRangeIndicator.endWidth = towerRangeLineWidth;
        towerRangeIndicator.startColor = towerRangeColor;
        towerRangeIndicator.endColor = towerRangeColor;
        towerRangeMaterial = new Material(Shader.Find("Sprites/Default"));
        towerRangeIndicator.material = towerRangeMaterial;
    }

    private void UpdateTowerRangeIndicator()
    {
        if (selectedTower == null)
        {
            if (towerRangeIndicator != null) DestroyTowerRangeIndicator();
            return;
        }
        if (towerRangeIndicator == null) CreateTowerRangeIndicator();

        float range = Mathf.Max(0.01f, selectedTower.CurrentStats.range);
        int segments = Mathf.Max(24, towerRangeSegments);
        towerRangeIndicator.positionCount = segments;
        towerRangeIndicator.startWidth = towerRangeLineWidth;
        towerRangeIndicator.endWidth = towerRangeLineWidth;
        towerRangeIndicator.startColor = towerRangeColor;
        towerRangeIndicator.endColor = towerRangeColor;

        Vector3 center = selectedTower.transform.position;
        if (Physics.Raycast(center + Vector3.up * 5f, Vector3.down, out RaycastHit hit, rayDistance, floorLayer, QueryTriggerInteraction.Ignore))
            center.y = hit.point.y + towerRangeGroundOffset;
        else
            center.y += towerRangeGroundOffset;

        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            towerRangeIndicator.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * range);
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
        if (selectedTower == null)
            return;

        if (!selectedTower.CanBuyUpgradeOnPath(pathIndex))
        {
            SetMessage("One path can reach tier 3, which limits the other path to tier 2.");
            RefreshTowerInfo();
            return;
        }

        UpgradeTier upgrade = selectedTower.GetNextUpgrade(pathIndex);
        if (upgrade == null || PlayerMoney.Instance == null || !PlayerMoney.Instance.TrySpend(upgrade.cost))
        {
            SetMessage(upgrade == null ? "No upgrade available on that path." : "Not enough cash for that upgrade.");
            return;
        }

        if (!selectedTower.BuyUpgrade(pathIndex))
        {
            PlayerMoney.Instance.Add(upgrade.cost);
            SetMessage("That upgrade could not be applied.");
            return;
        }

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
        if (selectedTower == null) return;
        Tower towerToSell = selectedTower;
        int refund = CalculateSellRefund(towerToSell);
        string soldName = towerToSell.name;
        CloseTowerInfo();
        if (PlayerMoney.Instance != null) PlayerMoney.Instance.Add(refund);
        Destroy(towerToSell.gameObject);
        SetMessage($"Sold {soldName} for ${refund} refund.");
    }
    private void RefreshTowerInfo()
    {
        if (selectedTower == null)
            return;

        TowerStats stats = selectedTower.CurrentStats;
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
                buttonLabel.text = upgrade == null ? "MAX / NO PATH" : crossPathLocked ? "LOCKED (MAX TIER 2)" : $"Buy Upgrade   ${upgrade.cost}";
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
        if (selectedTower == null) return;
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

    private static void MoveToFloor(Transform target, Vector3 point)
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

        target.position = new Vector3(point.x, point.y + bottomOffset, point.z);
    }

    private static bool IsPointerOverShop()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return true;
        return false;
    }

    private void CancelPlacement()
    {
        if (preview != null)
            Destroy(preview);
        preview = null;
        selectedItem = null;

    }

    private static string GetDisplayName(ShopItem item)
    {
        return string.IsNullOrWhiteSpace(item.displayName) ? item.prefab.name : item.displayName;
    }

    private void UpdateCashLabel(int amount)
    {
        if (cashLabel != null)
            cashLabel.text = $"Cash: ${amount}";
        RefreshTowerInfo();
    }

    private void SetMessage(string value)
    {
        if (statusLabel != null)
            statusLabel.text = value;
    }
}
