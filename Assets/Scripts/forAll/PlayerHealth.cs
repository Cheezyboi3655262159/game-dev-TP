using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Player base health, reduced when enemies reach the end of their spline.</summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Base Health")]
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField] private int currentHealth;

    [Header("Screen Space UI Canvas")]
    [SerializeField] private Text healthLabel;
    [SerializeField] private Image healthFill;
    [SerializeField] private RectTransform healthFillRect;
    [SerializeField] private Color healthyColor = new Color(0.2f, 0.9f, 0.25f, 1f);
    [SerializeField] private Color injuredColor = new Color(0.95f, 0.12f, 0.08f, 1f);

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDefeated => currentHealth <= 0;
    public event Action<int, int> OnHealthChanged;

    private void Awake()
    {
        currentHealth = maxHealth;
        RefreshUI();
    }

    private void OnEnable()
    {
        EnemyPathFollower.EnemyReachedEnd += HandleEnemyReachedEnd;
    }

    private void OnDisable()
    {
        EnemyPathFollower.EnemyReachedEnd -= HandleEnemyReachedEnd;
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || currentHealth <= 0) return;
        currentHealth = Mathf.Max(0, currentHealth - amount);
        RefreshUI();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void HandleEnemyReachedEnd(EnemyStats enemy)
    {
        if (enemy != null)
            TakeDamage(enemy.LivesDamage);
    }

    private void RefreshUI()
    {
        float fraction = maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
        if (healthLabel != null)
            healthLabel.text = $"BASE HP  {currentHealth} / {maxHealth}";
        if (healthFill != null)
            healthFill.color = Color.Lerp(injuredColor, healthyColor, fraction);
        if (healthFillRect != null)
        {
            healthFillRect.anchorMin = Vector2.zero;
            healthFillRect.anchorMax = new Vector2(fraction, 1f);
            healthFillRect.offsetMin = Vector2.zero;
            healthFillRect.offsetMax = Vector2.zero;
        }
    }

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
    }
}
