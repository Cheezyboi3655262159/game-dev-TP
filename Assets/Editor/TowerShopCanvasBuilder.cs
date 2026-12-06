using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Creates ordinary editable Canvas objects for the tower shop in the open scene.</summary>
public static class TowerShopCanvasBuilder
{
    [MenuItem("Tools/Tower Defense/Create Editable Shop Canvas")]
    private static void CreateCanvas()
    {
        BuildCanvas(true);
    }

    private static Canvas FindTowerShopCanvas()
    {
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
            if (canvas.name == "Tower Shop Canvas") return canvas;
        return null;
    }

    private static bool MoveMisplacedInfoPanelToShopCanvas(Canvas shopCanvas)
    {
        if (shopCanvas == null) return false;
        bool moved = false;
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            if (canvas == null || canvas == shopCanvas) continue;
            Transform misplacedPanel = canvas.transform.Find("Tower Info Panel");
            if (misplacedPanel == null) continue;
            Undo.SetTransformParent(misplacedPanel, shopCanvas.transform, "Move Tower Info Panel to Tower Shop Canvas");
            moved = true;
        }
        return moved;
    }

    private static bool BindTowerInfoPanelReferences(TowerPlacementController controller, Transform panel)
    {
        if (controller == null || panel == null) return false;
        SerializedObject serialized = new SerializedObject(controller);
        bool changed = false;
        Transform shopPanel = panel.parent != null ? panel.parent.Find("Shop Panel") : null;
        changed |= AssignReference(serialized, "shopPanel", shopPanel != null ? shopPanel.gameObject : null);
        changed |= AssignReference(serialized, "towerInfoPanel", panel.gameObject);
        changed |= AssignReference(serialized, "towerTitleLabel", GetComponentInChild<Text>(panel, "Tower Title"));
        changed |= AssignReference(serialized, "towerStatsLabel", GetComponentInChild<Text>(panel, "Tower Stats"));
        changed |= AssignReference(serialized, "pathOneTitleLabel", GetComponentInChild<Text>(panel, "Path One Title"));
        changed |= AssignReference(serialized, "pathOneUpgradeLabel", GetComponentInChild<Text>(panel, "Path One Upgrade"));
        changed |= AssignReference(serialized, "pathOneUpgradeButton", GetComponentInChild<Button>(panel, "Path One Upgrade Button"));
        changed |= AssignReference(serialized, "pathTwoTitleLabel", GetComponentInChild<Text>(panel, "Path Two Title"));
        changed |= AssignReference(serialized, "pathTwoUpgradeLabel", GetComponentInChild<Text>(panel, "Path Two Upgrade"));
        changed |= AssignReference(serialized, "pathTwoUpgradeButton", GetComponentInChild<Button>(panel, "Path Two Upgrade Button"));
        changed |= AssignReference(serialized, "sellTowerButton", GetComponentInChild<Button>(panel, "Sell Tower Button"));
        if (changed) serialized.ApplyModifiedProperties();
        return changed;
    }

    private static T GetComponentInChild<T>(Transform parent, string childName) where T : Component
    {
        Transform child = parent.Find(childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static bool AssignReference(SerializedObject serialized, string propertyName, Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || property.objectReferenceValue == value) return false;
        property.objectReferenceValue = value;
        return true;
    }
    [InitializeOnLoadMethod]
    private static void CreateCanvasForLevelOneWhenMissing()
    {
        EditorApplication.delayCall += () =>
        {
            string scenePath = EditorSceneManager.GetActiveScene().path.Replace('\\', '/');
            if (scenePath != "Assets/Scenes/Level1.unity" && !scenePath.EndsWith("/Assets/Scenes/Level1.unity"))
                return;

            Canvas canvas = FindTowerShopCanvas();
            if (canvas == null)
                BuildCanvas(false);

            canvas = FindTowerShopCanvas();
            TowerPlacementController controller = Object.FindFirstObjectByType<TowerPlacementController>();
            if (canvas == null || controller == null) return;

            bool changed = MoveMisplacedInfoPanelToShopCanvas(canvas);
            Transform infoPanel = canvas.transform.Find("Tower Info Panel");
            if (infoPanel == null)
            {
                BuildTowerInfoPanel(canvas, controller);
                infoPanel = canvas.transform.Find("Tower Info Panel");
                changed = true;
            }

            if (infoPanel != null)
            {
                changed |= EnsureSellButton(infoPanel, controller);
                changed |= BindTowerInfoPanelReferences(controller, infoPanel);
                changed |= ConfigureTowerInfoPanel(infoPanel);
            }

            changed |= EnsurePlayerHealthUI();

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }
        };
    }
    private static bool EnsurePlayerHealthUI()
    {
        PlayerMoney money = Object.FindFirstObjectByType<PlayerMoney>();
        if (money == null) return false;
        PlayerHealth playerHealth = money.GetComponent<PlayerHealth>();
        bool changed = false;
        if (playerHealth == null)
        {
            playerHealth = Undo.AddComponent<PlayerHealth>(money.gameObject);
            changed = true;
        }

        Canvas healthCanvas = null;
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas candidate in canvases)
            if (candidate.name == "Player Health Canvas") { healthCanvas = candidate; break; }

        if (healthCanvas == null)
        {
            GameObject canvasObject = new GameObject("Player Health Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create player health Canvas");
            healthCanvas = canvasObject.GetComponent<Canvas>();
            healthCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            healthCanvas.overrideSorting = true;
            healthCanvas.sortingOrder = 1;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            changed = true;
        }

        Transform panel = healthCanvas.transform.Find("Player Health Panel");
        if (panel == null)
        {
            GameObject panelObject = CreateRect("Player Health Panel", healthCanvas.transform, new Vector2(20f, 20f), new Vector2(320f, 78f));
            Image panelImage = panelObject.AddComponent<Image>();
            panelImage.color = new Color(0.055f, 0.075f, 0.105f, 0.94f);
            panelImage.raycastTarget = false;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text label = CreateText("Player Health Label", panelObject.transform, "BASE HP  100 / 100", font, 18, FontStyle.Bold, new Vector2(14f, 8f), new Vector2(292f, 28f), TextAnchor.MiddleLeft, Color.white);
            GameObject backgroundObject = CreateRect("Health Bar Background", panelObject.transform, new Vector2(14f, 44f), new Vector2(292f, 20f));
            Image background = backgroundObject.AddComponent<Image>();
            background.color = new Color(0.12f, 0.12f, 0.12f, 1f);
            background.raycastTarget = false;
            GameObject fillObject = CreateRect("Health Bar Fill", backgroundObject.transform, Vector2.zero, new Vector2(292f, 20f));
            RectTransform fillRect = (RectTransform)fillObject.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillRect.sizeDelta = Vector2.zero;
            Image fillImage = fillObject.AddComponent<Image>();
            fillImage.color = new Color(0.2f, 0.9f, 0.25f, 1f);
            fillImage.raycastTarget = false;

            SerializedObject serializedHealth = new SerializedObject(playerHealth);
            serializedHealth.FindProperty("healthLabel").objectReferenceValue = label;
            serializedHealth.FindProperty("healthFill").objectReferenceValue = fillImage;
            serializedHealth.FindProperty("healthFillRect").objectReferenceValue = fillRect;
            serializedHealth.ApplyModifiedProperties();
            changed = true;
        }
        else
        {
            SerializedObject serializedHealth = new SerializedObject(playerHealth);
            bool refsChanged = false;
            refsChanged |= AssignReference(serializedHealth, "healthLabel", GetComponentInChild<Text>(panel, "Player Health Label"));
            Transform fillTransform = panel.Find("Health Bar Background/Health Bar Fill");
            Image fill = fillTransform != null ? fillTransform.GetComponent<Image>() : null;
            refsChanged |= AssignReference(serializedHealth, "healthFill", fill);
            refsChanged |= AssignReference(serializedHealth, "healthFillRect", fillTransform != null ? fillTransform.GetComponent<RectTransform>() : null);
            if (refsChanged) serializedHealth.ApplyModifiedProperties();
            changed |= refsChanged;
        }

        return changed;
    }
    private static void BuildCanvas(bool showDialog)
    {
        TowerPlacementController controller = Object.FindFirstObjectByType<TowerPlacementController>();
        if (controller == null)
        {
            if (showDialog)
                EditorUtility.DisplayDialog("Tower Shop", "Open Level1 and make sure the Manager has TowerPlacementController.", "OK");
            return;
        }

        Canvas existingCanvas = FindTowerShopCanvas();
        bool partialShop = existingCanvas != null && existingCanvas.GetComponentInChildren<TowerShopButton>(true) == null;
        if (partialShop)
        {
            Undo.DestroyObjectImmediate(existingCanvas.gameObject);
            existingCanvas = null;
        }

        if (existingCanvas != null)
        {
            if (showDialog)
                EditorUtility.DisplayDialog("Tower Shop", "The Tower Shop Canvas already exists. Use its hierarchy or delete it before rebuilding.", "OK");
            return;
        }

        GameObject canvasObject = new GameObject("Tower Shop Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create tower shop Canvas");
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = CreateRect("Shop Panel", canvasObject.transform, new Vector2(20, 20), new Vector2(310, 500));
        Image panelImage = panel.AddComponent<Image>();
        panelImage.color = new Color(0.055f, 0.075f, 0.105f, 0.94f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CreateText("Title", panel.transform, "TOWER DEFENSE", font, 22, FontStyle.Bold, new Vector2(20, 18), new Vector2(270, 34), TextAnchor.MiddleLeft, Color.white);
        Text cash = CreateText("Cash", panel.transform, "Cash: $650", font, 19, FontStyle.Bold, new Vector2(20, 56), new Vector2(270, 32), TextAnchor.MiddleLeft, new Color(0.45f, 1f, 0.62f));

        string[] names = { "Eagle", "Gorilla", "Habitat", "Lion", "Snake" };
        int[] costs = { 150, 200, 250, 175, 100 };
        for (int i = 0; i < names.Length; i++)
        {
            GameObject buttonObject = CreateRect(names[i] + " Button", panel.transform, new Vector2(20, 105 + i * 54), new Vector2(270, 44));
            Image image = buttonObject.AddComponent<Image>();
            image.color = new Color(0.16f, 0.28f, 0.38f, 1f);
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.24f, 0.43f, 0.54f);
            colors.pressedColor = new Color(0.12f, 0.22f, 0.3f);
            button.colors = colors;

            CreateText("Label", buttonObject.transform, $"{names[i]}     ${costs[i]}", font, 18, FontStyle.Bold, Vector2.zero, new Vector2(270, 44), TextAnchor.MiddleCenter, Color.white);
            TowerShopButton shopButton = buttonObject.AddComponent<TowerShopButton>();
            shopButton.Configure(controller, i);
        }

        Text status = CreateText("Placement Hint", panel.transform, "Drag a tower button to place it. Click any placed tower to view its stats and paths.", font, 14, FontStyle.Normal, new Vector2(20, 386), new Vector2(270, 88), TextAnchor.UpperLeft, new Color(0.8f, 0.86f, 0.92f));
        SerializedObject serializedController = new SerializedObject(controller);
        serializedController.FindProperty("cashLabel").objectReferenceValue = cash;
        serializedController.FindProperty("statusLabel").objectReferenceValue = status;
        serializedController.FindProperty("shopPanel").objectReferenceValue = panel;
        serializedController.ApplyModifiedProperties();

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(eventSystem, "Create tower shop EventSystem");
        }

        BuildTowerInfoPanel(canvas, controller);
        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        EditorSceneManager.SaveScene(controller.gameObject.scene);
        Selection.activeGameObject = canvasObject;
        if (showDialog)
            EditorUtility.DisplayDialog("Tower Shop", "Editable Canvas and EventSystem created in the scene hierarchy.", "OK");
    }

    private static void BuildTowerInfoPanel(Canvas canvas, TowerPlacementController controller)
    {
        if (canvas.transform.Find("Tower Info Panel") != null)
            return;

        GameObject panel = new GameObject("Tower Info Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = new Vector2(1, 1);
        panelRect.anchorMax = new Vector2(1, 1);
        panelRect.pivot = new Vector2(1, 1);
        panelRect.anchoredPosition = new Vector2(-20, -20);
        panelRect.sizeDelta = new Vector2(440, 560);
        panel.GetComponent<Image>().color = new Color(0.055f, 0.075f, 0.105f, 0.96f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Text title = CreateText("Tower Title", panel.transform, "Tower", font, 23, FontStyle.Bold, new Vector2(20, 16), new Vector2(400, 38), TextAnchor.MiddleLeft, Color.white);
        Text stats = CreateText("Tower Stats", panel.transform, "", font, 16, FontStyle.Normal, new Vector2(20, 58), new Vector2(400, 92), TextAnchor.UpperLeft, new Color(0.83f, 0.88f, 0.94f));

        Text pathOneTitle = CreateText("Path One Title", panel.transform, "Path 1", font, 17, FontStyle.Bold, new Vector2(20, 158), new Vector2(400, 30), TextAnchor.MiddleLeft, new Color(0.55f, 0.82f, 1f));
        Text pathOneUpgrade = CreateText("Path One Upgrade", panel.transform, "", font, 14, FontStyle.Normal, new Vector2(20, 190), new Vector2(400, 78), TextAnchor.UpperLeft, new Color(0.83f, 0.88f, 0.94f));
        Button pathOneButton = CreateActionButton("Path One Upgrade Button", panel.transform, "Buy Upgrade", font, new Vector2(20, 272), new Vector2(400, 40));
        UnityEventTools.AddIntPersistentListener(pathOneButton.onClick, controller.BuySelectedUpgrade, 0);

        Text pathTwoTitle = CreateText("Path Two Title", panel.transform, "Path 2", font, 17, FontStyle.Bold, new Vector2(20, 326), new Vector2(400, 30), TextAnchor.MiddleLeft, new Color(0.55f, 0.82f, 1f));
        Text pathTwoUpgrade = CreateText("Path Two Upgrade", panel.transform, "", font, 14, FontStyle.Normal, new Vector2(20, 358), new Vector2(400, 78), TextAnchor.UpperLeft, new Color(0.83f, 0.88f, 0.94f));
        Button pathTwoButton = CreateActionButton("Path Two Upgrade Button", panel.transform, "Buy Upgrade", font, new Vector2(20, 440), new Vector2(400, 40));
        UnityEventTools.AddIntPersistentListener(pathTwoButton.onClick, controller.BuySelectedUpgrade, 1);

        Button sellButton = CreateActionButton("Sell Tower Button", panel.transform, "SELL TOWER   +$0", font, new Vector2(20, 500), new Vector2(400, 44));
        SetRect((RectTransform)sellButton.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(-40f, 46f));
        UnityEventTools.AddPersistentListener(sellButton.onClick, controller.SellSelectedTower);

        Button closeButton = CreateActionButton("Close Tower Info Button", panel.transform, "Close", font, new Vector2(20, 500), new Vector2(400, 38));
        UnityEventTools.AddPersistentListener(closeButton.onClick, controller.CloseTowerInfo);

        SerializedObject serializedController = new SerializedObject(controller);
        serializedController.FindProperty("towerInfoPanel").objectReferenceValue = panel;
        serializedController.FindProperty("towerTitleLabel").objectReferenceValue = title;
        serializedController.FindProperty("towerStatsLabel").objectReferenceValue = stats;
        serializedController.FindProperty("pathOneTitleLabel").objectReferenceValue = pathOneTitle;
        serializedController.FindProperty("pathOneUpgradeLabel").objectReferenceValue = pathOneUpgrade;
        serializedController.FindProperty("pathOneUpgradeButton").objectReferenceValue = pathOneButton;
        serializedController.FindProperty("pathTwoTitleLabel").objectReferenceValue = pathTwoTitle;
        serializedController.FindProperty("pathTwoUpgradeLabel").objectReferenceValue = pathTwoUpgrade;
        serializedController.FindProperty("pathTwoUpgradeButton").objectReferenceValue = pathTwoButton;
        serializedController.FindProperty("sellTowerButton").objectReferenceValue = sellButton;
        serializedController.ApplyModifiedProperties();

        ConfigureTowerInfoPanel(panel.transform);
        panel.SetActive(false);
        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        EditorSceneManager.SaveScene(controller.gameObject.scene);
    }

    private static bool EnsureSellButton(Transform panel, TowerPlacementController controller)
    {
        Transform existing = panel.Find("Sell Tower Button");
        if (existing == null)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Button created = CreateActionButton("Sell Tower Button", panel, "SELL TOWER   +$0", font, Vector2.zero, new Vector2(400f, 46f));
            UnityEventTools.AddPersistentListener(created.onClick, controller.SellSelectedTower);
            existing = created.transform;
            SetRect((RectTransform)existing, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(-40f, 46f));
            return true;
        }

        Button button = existing.GetComponent<Button>();
        if (button != null && button.onClick.GetPersistentEventCount() == 0)
            UnityEventTools.AddPersistentListener(button.onClick, controller.SellSelectedTower);
        return false;
    }
    private static bool ConfigureTowerInfoPanel(Transform panel)
    {
        bool changed = false;
        RectTransform panelRect = panel as RectTransform;
        if (panelRect != null)
            changed |= SetRect(panelRect, new Vector2(0.52f, 0f), Vector2.one, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(-36f, 0f));

        changed |= SetTopStretch(panel, "Tower Title", 22f, 46f);
        changed |= SetTopStretch(panel, "Tower Stats", 82f, 100f);
        changed |= SetTopStretch(panel, "Path One Title", 205f, 36f);
        changed |= SetTopStretch(panel, "Path One Upgrade", 250f, 125f);
        changed |= SetTopStretch(panel, "Path One Upgrade Button", 390f, 50f);
        changed |= SetTopStretch(panel, "Path Two Title", 500f, 36f);
        changed |= SetTopStretch(panel, "Path Two Upgrade", 545f, 125f);
        changed |= SetTopStretch(panel, "Path Two Upgrade Button", 685f, 50f);

        Transform sell = panel.Find("Sell Tower Button");
        if (sell != null && sell is RectTransform sellRect)
            changed |= SetRect(sellRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(-40f, 46f));

        Transform close = panel.Find("Close Tower Info Button");
        if (close != null && close is RectTransform closeRect)
            changed |= SetRect(closeRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(-40f, 46f));

        return changed;
    }

    private static bool SetTopStretch(Transform parent, string childName, float top, float height)
    {
        Transform child = parent.Find(childName);
        return child is RectTransform rect &&
               SetRect(rect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -top), new Vector2(-40f, height));
    }

    private static bool SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        bool changed = rect.anchorMin != anchorMin || rect.anchorMax != anchorMax || rect.pivot != pivot ||
                       rect.anchoredPosition != anchoredPosition || rect.sizeDelta != sizeDelta;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
        return changed;
    }

    private static Button CreateActionButton(string objectName, Transform parent, string label, Font font, Vector2 offset, Vector2 size)
    {
        GameObject buttonObject = CreateRect(objectName, parent, offset, size);
        Image image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.16f, 0.28f, 0.38f, 1f);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.24f, 0.43f, 0.54f);
        colors.pressedColor = new Color(0.12f, 0.22f, 0.3f);
        button.colors = colors;
        CreateText("Label", buttonObject.transform, label, font, 16, FontStyle.Bold, Vector2.zero, size, TextAnchor.MiddleCenter, Color.white);
        return button;
    }

    private static GameObject CreateRect(string objectName, Transform parent, Vector2 topLeftPosition, Vector2 size)
    {
        GameObject gameObject = new GameObject(objectName, typeof(RectTransform));
        gameObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)gameObject.transform;
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(topLeftPosition.x, -topLeftPosition.y);
        rect.sizeDelta = size;
        return gameObject;
    }

    private static Text CreateText(string objectName, Transform parent, string value, Font font, int size, FontStyle style, Vector2 offset, Vector2 dimensions, TextAnchor alignment, Color color)
    {
        GameObject textObject = CreateRect(objectName, parent, offset, dimensions);
        Text text = textObject.AddComponent<Text>();
        text.text = value;
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }
}
