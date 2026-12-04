using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class RFadeManager : MonoBehaviour
{
    [SerializeField] private Image _fadeImage;
    [SerializeField] private CanvasGroup _fadeCanvasGroup;
    [SerializeField] private bool _autoFadeIn;
    [SerializeField] private float AutStartA;
    [SerializeField] private float AutEndA;
    [SerializeField] private float AutDuration;
    [SerializeField] private float AutdelayBfade;
    private Coroutine _fadeCo;

    // Simple global access point so other systems (e.g. InventoryClearZone)
    // can check fade state without needing a direct scene reference.
    public static RFadeManager Instance { get; private set; }

    /// <summary>
    /// True whenever the fade overlay currently has any visible alpha -
    /// covers the fade-in, the fully-covered hold (e.g. while a pickup
    /// video plays), and the fade-out, right up until alpha reaches 0.
    /// </summary>
    public bool IsScreenObscured =>
        _fadeCanvasGroup != null && _fadeCanvasGroup.alpha > 0f;

    private void Awake()
    {
        Instance = this;

        if (_autoFadeIn)
        {
            DoFade(AutStartA, AutEndA, AutDuration, AutdelayBfade);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void DoFade(float StartA, float EndA, float Duration, float delayBfade)
    {
        if (_fadeCo != null)
        {
            StopCoroutine(_fadeCo);
        }
        _fadeCo = StartCoroutine(AnimFade(StartA, EndA, Duration, delayBfade));
    }

    private IEnumerator AnimFade(float StartA, float EndA, float Duration, float delayBfade)
    {
        _fadeImage.enabled = true;
        _fadeCanvasGroup.alpha = StartA;
        yield return null;
        yield return new WaitForSeconds(delayBfade);
        float TimeElapse = 0;
        while (TimeElapse < Duration)
        {
            TimeElapse += Time.deltaTime;
            float fadeProgress = TimeElapse / Duration;
            fadeProgress = Mathf.Clamp01(fadeProgress);
            _fadeCanvasGroup.alpha = Mathf.Lerp(StartA, EndA, fadeProgress);
            yield return null;
        }

        _fadeCanvasGroup.alpha = EndA;

        if (EndA <= 0)
        {
            _fadeImage.enabled = false;
        }
    }
}