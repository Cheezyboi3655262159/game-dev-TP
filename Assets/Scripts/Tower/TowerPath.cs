using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One tier (upgrade) on a path: a name, a cost, and the stat changes it makes.</summary>
[Serializable]
public class UpgradeTier
{
    public string upgradeName = "Upgrade";

    [TextArea(1, 3)]
    public string description;

    [Min(0)] public int cost = 100;

    [Tooltip("Everything this upgrade changes. Add as many entries as you like. " +
             "They are applied in order, top to bottom.")]
    public List<StatChange> changes = new List<StatChange>();
}

/// <summary>
/// One upgrade path with exactly 5 tiers. Create one per path via
/// Right-click > Create > Tower Defense > Tower Path, then fill in each tier in the Inspector.
/// This is an asset (shared data) - towers read from it but never modify it.
/// </summary>
[CreateAssetMenu(fileName = "NewTowerPath", menuName = "Tower Defense/Tower Path")]
public class TowerPath : ScriptableObject
{
    public const int TierCount = 5;

    [Tooltip("Name of this path, for the UI (e.g. 'Sharp Shots').")]
    public string pathName = "New Path";

    [Tooltip("The 5 upgrades, in the order they are bought. The size is fixed at 5.")]
    [SerializeField] private UpgradeTier[] tiers = new UpgradeTier[TierCount];

    /// <summary>The upgrade at this index (0 = first upgrade), or null if out of range.</summary>
    public UpgradeTier GetTier(int index)
    {
        if (tiers == null || index < 0 || index >= tiers.Length)
            return null;

        return tiers[index];
    }

    /// <summary>True if a tower that has bought this many tiers can still buy another one on this path.</summary>
    public bool CanUpgrade(int tiersBought)
    {
        return tiersBought >= 0 && tiersBought < TierCount;
    }

    /// <summary>
    /// Works out a tower's stats from scratch: starts from the base stats and applies the first
    /// 'tiersBought' upgrades in order. Rebuilding (instead of adding onto the current stats)
    /// keeps the result predictable and makes refunds/selling easy later.
    /// Does not modify baseStats (it's a struct, so this works on a copy).
    /// </summary>
    public TowerStats BuildStats(TowerStats baseStats, int tiersBought)
    {
        TowerStats result = baseStats;
        int count = Mathf.Clamp(tiersBought, 0, TierCount);

        for (int i = 0; i < count; i++)
        {
            UpgradeTier tier = GetTier(i);
            if (tier == null || tier.changes == null)
                continue;

            foreach (StatChange change in tier.changes)
                change.ApplyTo(ref result);
        }

        return result;
    }

    // Keeps the array at exactly 5 entries and never null, whenever the asset is created or edited.
    private void Reset() { EnsureTiers(); }
    private void OnValidate() { EnsureTiers(); }

    private void EnsureTiers()
    {
        if (tiers == null)
            tiers = new UpgradeTier[TierCount];

        if (tiers.Length != TierCount)
            Array.Resize(ref tiers, TierCount);

        for (int i = 0; i < tiers.Length; i++)
        {
            if (tiers[i] == null)
                tiers[i] = new UpgradeTier { upgradeName = $"Upgrade {i + 1}" };
        }
    }
}