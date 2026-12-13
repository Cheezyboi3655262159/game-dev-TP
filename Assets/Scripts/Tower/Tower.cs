using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The core of a tower: holds its base stats and upgrade paths, and works out its CURRENT stats.
/// Put this on every tower prefab and type different base stats on each one.
/// Other scripts (like the attack scripts and FarmIncome) read CurrentStats.
/// </summary>
public class Tower : MonoBehaviour
{
    [Header("Stats")]
    [Tooltip("The stats this tower starts with, before any upgrades.")]
    [SerializeField] private TowerStats baseStats = TowerStats.Default;

    [Header("Placement")]
    [Tooltip("Radius reserved around this tower when placing other towers.")]
    [SerializeField, Min(0.01f)] private float placementRadius = 1.5f;

    [Header("Upgrades")]
    [Tooltip("The first upgrade path for this tower. Assign a Tower Path asset here.")]
    [SerializeField] private TowerPath pathOne;

    [Tooltip("The second upgrade path for this tower. Leave empty if it only has one path.")]
    [SerializeField] private TowerPath pathTwo;

    private readonly int[] tiersBought = new int[2];
    [Header("Selling")]
    [SerializeField, Min(0)] private int purchaseCost;
    [SerializeField, Min(0)] private int upgradeInvestment;
    private TowerStats currentStats;
    private float disruptedUntil;
    private TowerNetVisual incomingNet;
    private bool redirectsAttacks;
    private static readonly HashSet<Tower> redirectingTowers = new HashSet<Tower>();
    internal static IReadOnlyCollection<Tower> RedirectingTowers => redirectingTowers;

    public bool IsDisrupted => Time.time < disruptedUntil;
    public bool IsBlockaded => BillionaireBlockade.Blocks(gameObject.scene, transform.position, PlacementRadius);
    public bool IsDisabled => IsDisrupted || IsBlockaded;
    public bool CanReceiveNet => isActiveAndEnabled && !IsDisabled && incomingNet == null;

    public bool TryReserveNet(TowerNetVisual net)
    {
        if (!CanReceiveNet || net == null) return false;

        incomingNet = net;
        return true;
    }

    public void LandNet(TowerNetVisual net, float duration, bool redirectAttacks = false)
    {
        if (net == null || incomingNet != net || !isActiveAndEnabled || IsDisabled) return;

        disruptedUntil = Time.time + duration;
        redirectsAttacks = redirectAttacks;
        if (redirectsAttacks)
            redirectingTowers.Add(this);

        if (TryGetComponent(out TowerAbilityRuntime abilities))
            abilities.Interrupt();
    }

    private void OnEnable()
    {
        if (redirectsAttacks && IsDisrupted)
            redirectingTowers.Add(this);
    }

    private void OnDisable()
    {
        redirectingTowers.Remove(this);
    }

    public void ReleaseNet(TowerNetVisual net)
    {
        if (incomingNet == net) incomingNet = null;
    }
    private readonly System.Collections.Generic.List<LionRally> activeRallies = new System.Collections.Generic.List<LionRally>();

    private struct LionRally
    {
        public TowerPathAbilitySettings ability;
        public Func<bool> castActive;
        public int tier;
        public float expiresAt;
    }

    /// <summary>The stats typed in the Inspector (before upgrades).</summary>
    public TowerStats BaseStats => baseStats;

    /// <summary>The stats right now: base stats plus every upgrade bought so far.</summary>
    public TowerStats CurrentStats => currentStats;
    public float PlacementRadius => Mathf.Max(0.01f, placementRadius);
    public int PurchaseCost => purchaseCost;
    public int TotalInvestment => purchaseCost + upgradeInvestment;
    public void RegisterPurchaseCost(int amount) => purchaseCost = Mathf.Max(0, amount);

    public TowerStats CombatStats
    {
        get
        {
            TowerStats result = currentStats;
            LionRally strongest = default;
            foreach (LionRally rally in activeRallies)
            {
                if (rally.expiresAt > Time.time && rally.tier > strongest.tier && rally.castActive())
                    strongest = rally;
            }

            if (strongest.ability != null)
            {
                result.damage = Mathf.RoundToInt(result.damage * strongest.ability.damageMultiplier);
                result.pierce += strongest.ability.pierceBonus;
                result.attacksPerSecond *= strongest.ability.attackSpeedMultiplier;
            }
            return result;
        }
    }

    public void ApplyLionRally(TowerPathAbilitySettings ability, int tier, Func<bool> castActive)
    {
        activeRallies.Add(new LionRally
        {
            ability = ability,
            tier = tier,
            expiresAt = Time.time + ability.duration,
            castActive = castActive
        });
    }

    /// <summary>First upgrade path (kept for compatibility with existing UI/scripts).</summary>
    public TowerPath Path => pathOne;

    public TowerPath PathOne => pathOne;
    public TowerPath PathTwo => pathTwo;

    /// <summary>How many upgrades this tower has bought on its first path (0-5).</summary>
    public int TiersBought => tiersBought[0];

    /// <summary>True if the first path has another upgrade to buy.</summary>
    public bool CanBuyUpgrade => CanBuyUpgradeOnPath(0);

    /// <summary>The next upgrade on the first path (name, cost, description), or null if there isn't one.</summary>
    public UpgradeTier NextUpgrade => GetNextUpgrade(0);

    /// <summary>Fired after an upgrade has been applied.</summary>
    public event Action<Tower> OnUpgraded;

    private void Update()
    {
        if (redirectsAttacks && !IsDisrupted)
        {
            redirectsAttacks = false;
            redirectingTowers.Remove(this);
        }

        for (int i = activeRallies.Count - 1; i >= 0; i--)
            if (activeRallies[i].expiresAt <= Time.time)
                activeRallies.RemoveAt(i);
    }

    private void Awake()
    {
        if (GetComponent<TowerAbilityRuntime>() == null) gameObject.AddComponent<TowerAbilityRuntime>();
        RebuildStats();
    }

    /// <summary>
    /// Applies the next upgrade on the first path. Returns false if there is none left.
    /// NOTE: this does not charge any money yet - check/spend NextUpgrade.cost in your
    /// money system before calling it.
    /// </summary>
    public bool BuyUpgrade()
    {
        return BuyUpgrade(0);
    }

    /// <summary>Applies the next tier from path 0 (first) or path 1 (second). Returns false if there is none left.</summary>
    public bool BuyUpgrade(int pathIndex)
    {
        if (!CanBuyUpgradeOnPath(pathIndex))
            return false;

        TowerPath selectedPath = GetPath(pathIndex);
        if (selectedPath == null || !selectedPath.CanUpgrade(tiersBought[pathIndex]))
            return false;

        UpgradeTier purchasedTier = selectedPath.GetTier(tiersBought[pathIndex]);
        if (purchasedTier == null) return false;
        upgradeInvestment += purchasedTier.cost;
        tiersBought[pathIndex]++;
        RebuildStats();
        OnUpgraded?.Invoke(this);
        return true;
    }

    /// <summary>The path at this index: 0 = first, 1 = second. Null if there isn't one.</summary>
    public TowerPath GetPath(int pathIndex)
    {
        if (pathIndex == 0) return pathOne;
        if (pathIndex == 1) return pathTwo;
        return null;
    }

    /// <summary>How many upgrades have been bought on the given path (0-5).</summary>
    public int GetTiersBought(int pathIndex)
    {
        return pathIndex >= 0 && pathIndex < tiersBought.Length ? tiersBought[pathIndex] : 0;
    }

    /// <summary>True if the given path (0 = first, 1 = second) has another upgrade to buy.</summary>
    public bool CanBuyUpgradeOnPath(int pathIndex)
    {
        if (IsDisabled || pathIndex < 0 || pathIndex >= tiersBought.Length)
            return false;

        TowerPath selectedPath = GetPath(pathIndex);
        if (selectedPath == null || !selectedPath.CanUpgrade(tiersBought[pathIndex]))
            return false;

        int otherPathIndex = 1 - pathIndex;
        return tiersBought[pathIndex] < 2 || tiersBought[otherPathIndex] < 3;
    }

    /// <summary>The next upgrade on the given path, or null if there isn't one.</summary>
    public UpgradeTier GetNextUpgrade(int pathIndex)
    {
        TowerPath selectedPath = GetPath(pathIndex);
        return selectedPath != null ? selectedPath.GetTier(tiersBought[pathIndex]) : null;
    }

    // The working copy is always rebuilt from the base stats, so the shared base values are never changed.
    private void RebuildStats()
    {
        currentStats = baseStats;

        if (pathOne != null)
            currentStats = pathOne.BuildStats(currentStats, tiersBought[0]);

        if (pathTwo != null)
            currentStats = pathTwo.BuildStats(currentStats, tiersBought[1]);
    }

    [ContextMenu("Buy Next Upgrade on Path 1 (Play Mode)")]
    private void BuyNextUpgradeFromMenu()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Tower] Enter Play Mode first, then use this menu item.", this);
            return;
        }

        if (BuyUpgrade(0))
            Debug.Log($"[Tower] '{name}': bought upgrade {GetTiersBought(0)}/{TowerPath.TierCount} on path 1.", this);
        else
            Debug.Log($"[Tower] '{name}': no upgrade left to buy on path 1 (or no path assigned).", this);
    }

    [ContextMenu("Buy Next Upgrade on Path 2 (Play Mode)")]
    private void BuyNextUpgradeOnPathTwoFromMenu()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Tower] Enter Play Mode first, then use this menu item.", this);
            return;
        }

        if (BuyUpgrade(1))
            Debug.Log($"[Tower] '{name}': bought upgrade {GetTiersBought(1)}/{TowerPath.TierCount} on path 2.", this);
        else
            Debug.Log($"[Tower] '{name}': no upgrade left to buy on path 2 (or no path assigned).", this);
    }
}
