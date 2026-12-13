using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MenuSceneNavigation : MonoBehaviour
{
    private const float ReadyToActivateProgress = 0.9f;
    private const float CompletedBarHoldSeconds = 0.25f;
    private bool loading;
    private GameObject loadingCanvas;
    private Image loadingFill;
    private Text loadingLabel;
    private CanvasGroup loadingGroup;

    public void OpenScene(string sceneName)
    {
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Menu scene '{sceneName}' is missing from the build.", this);
            return;
        }
        StartCoroutine(LoadSceneAsync(sceneName));
    }

    private IEnumerator LoadSceneAsync(string sceneName)
    {
        loading = true;
        Time.timeScale = 1f;
        BuildLoadingCanvas(sceneName);
        yield return FadeLoadingIn();

        // Give the fully visible Canvas a render frame before loading starts.
        yield return null;

        AsyncOperation operation;
        try
        {
            operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
            operation = null;
        }

        if (operation == null)
        {
            Debug.LogError($"Could not load scene '{sceneName}'.", this);
            Destroy(loadingCanvas);
            loading = false;
            yield break;
        }

        operation.allowSceneActivation = false;
        while (operation.progress < ReadyToActivateProgress)
        {
            SetProgress(operation.progress / ReadyToActivateProgress);
            yield return null;
        }

        SetProgress(1f);
        yield return new WaitForSecondsRealtime(CompletedBarHoldSeconds);
        operation.allowSceneActivation = true;
    }

    private void BuildLoadingCanvas(string sceneName)
    {
        loadingCanvas = new GameObject("Loading Canvas");
        var canvas = loadingCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        loadingCanvas.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        loadingCanvas.AddComponent<GraphicRaycaster>();
        loadingGroup = loadingCanvas.AddComponent<CanvasGroup>();
        loadingGroup.alpha = 0f;

        var background = CreateImage("Loading Background", loadingCanvas.transform, new Color(0.02f, 0.06f, 0.035f, 1f));
        Stretch(background.rectTransform);
        var panel = CreateImage("Loading Panel", loadingCanvas.transform, new Color(0.08f, 0.20f, 0.12f, 0.98f));
        SetRect(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 220f));
        var title = CreateText("Loading Title", panel.transform, "Entering " + sceneName, 30, Color.white);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(460f, 45f));
        var track = CreateImage("Loading Track", panel.transform, new Color(0.02f, 0.05f, 0.03f, 1f));
        SetRect(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(420f, 28f));
        loadingFill = CreateImage("Loading Fill", track.transform, new Color(0.96f, 0.62f, 0.12f, 1f));
        loadingFill.rectTransform.anchorMin = new Vector2(0f, 0f);
        loadingFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        loadingFill.rectTransform.offsetMin = Vector2.zero;
        loadingFill.rectTransform.offsetMax = Vector2.zero;
        loadingLabel = CreateText("Loading Percent", panel.transform, "Loading... 0%", 22, new Color(1f, 0.9f, 0.55f));
        SetRect(loadingLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -55f), new Vector2(420f, 35f));
    }

    private IEnumerator FadeLoadingIn()
    {
        float elapsed = 0f;
        const float duration = 0.28f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            loadingGroup.alpha = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }
        loadingGroup.alpha = 1f;
    }

    private void SetProgress(float value)
    {
        value = Mathf.Clamp01(value);
        loadingFill.rectTransform.anchorMax = new Vector2(value, 1f);
        loadingLabel.text = $"Loading... {Mathf.FloorToInt(value * 100f)}%";
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>(); image.color = color; return image;
    }

    private static Text CreateText(string name, Transform parent, string value, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>(); text.text = value; text.fontSize = size; text.color = color; text.alignment = TextAnchor.MiddleCenter; text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 anchored, Vector2 size)
    {
        rect.anchorMin = min; rect.anchorMax = max; rect.anchoredPosition = anchored; rect.sizeDelta = size;
    }
}
