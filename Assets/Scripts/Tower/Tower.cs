using System;
using UnityEngine;

/// <summary>
/// The core of a tower: holds its base stats and upgrade path, and works out its CURRENT stats.
/// Put this on every tower prefab and type different base stats on each one.
/// Other scripts (like TowerAttack) read CurrentStats.
/// </summary>
public class Tower : MonoBehaviour
{
    [Header("Stats")]
    [Tooltip("The stats this tower starts with, before any upgrades.")]
    [SerializeField] private TowerStats baseStats = TowerStats.Default;

    [Header("Upgrades")]
    [Tooltip("The upgrade path this tower follows. Leave empty for a tower that can't be upgraded.")]
    [SerializeField] private TowerPath path;

    private int tiersBought;
    private TowerStats currentStats;

    /// <summary>The stats typed in the Inspector (before upgrades).</summary>
    public TowerStats BaseStats => baseStats;

    /// <summary>The stats right now: base stats plus every upgrade bought so far.</summary>
    public TowerStats CurrentStats => currentStats;

    public TowerPath Path => path;

    /// <summary>How many upgrades this tower has bought on its path (0-5).</summary>
    public int TiersBought => tiersBought;

    /// <summary>True if the path has another upgrade to buy.</summary>
    public bool CanBuyUpgrade => path != null && path.CanUpgrade(tiersBought);

    /// <summary>The next upgrade on the path (name, cost, description), or null if there isn't one.</summary>
    public UpgradeTier NextUpgrade => path != null ? path.GetTier(tiersBought) : null;

    /// <summary>Fired after an upgrade has been applied.</summary>
    public event Action<Tower> OnUpgraded;

    private void Awake()
    {
        RebuildStats();
    }

    /// <summary>
    /// Applies the next upgrade on the path. Returns false if there is none left.
    /// NOTE: this does not charge any money yet - check/spend NextUpgrade.cost in your
    /// money system before calling it.
    /// </summary>
    public bool BuyUpgrade()
    {
        if (!CanBuyUpgrade)
            return false;

        tiersBought++;
        RebuildStats();
        OnUpgraded?.Invoke(this);
        return true;
    }

    // The working copy is always rebuilt from the base stats, so the shared base values are never changed.
    private void RebuildStats()
    {
        currentStats = path != null ? path.BuildStats(baseStats, tiersBought) : baseStats;
    }

    [ContextMenu("Buy Next Upgrade (Play Mode)")]
    private void BuyNextUpgradeFromMenu()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Tower] Enter Play Mode first, then use this menu item.", this);
            return;
        }

        if (BuyUpgrade())
            Debug.Log($"[Tower] '{name}': bought upgrade {tiersBought}/{TowerPath.TierCount}.", this);
        else
            Debug.Log($"[Tower] '{name}': no upgrade left to buy (or no path assigned).", this);
    }
}