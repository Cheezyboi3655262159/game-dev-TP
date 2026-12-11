using UnityEngine;
using UnityEngine.UI;

public sealed class GameSpeedButton : MonoBehaviour
{
    [SerializeField] private Text label;

    private bool isFast;
    private float normalFixedDeltaTime;

    private void OnEnable()
    {
        normalFixedDeltaTime = Time.fixedDeltaTime;
        SetSpeed(false);
    }

    public void ToggleSpeed()
    {
        if (Time.timeScale == 0f) return;
        SetSpeed(!isFast);
    }

    private void OnDisable()
    {
        SetSpeed(false);
    }

    private void SetSpeed(bool fast)
    {
        isFast = fast;
        float multiplier = fast ? 2f : 1f;
        Time.timeScale = multiplier;
        Time.fixedDeltaTime = normalFixedDeltaTime * multiplier;
        label.text = fast ? "1\u00D7" : "2\u00D7";
    }
}
