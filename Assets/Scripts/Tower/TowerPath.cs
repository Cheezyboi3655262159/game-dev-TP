using System;
using System.Collections.Generic;
using UnityEngine;

public enum TowerPathAbilityType
{
    None,
    LionRally,
    GorillaGroundSlam,
    EagleAirstrike,
    SnakePoisonCloud,
    HabitatCoinBurst
}

[Serializable]
public class TowerPathAbilitySettings
{
    public TowerPathAbilityType abilityType;
    public string abilityName = "Path Ability";
    [TextArea(1, 3)] public string description;
    [Min(0f)] public float cooldown = 20f;

    [Header("Area and timing")]
    [Min(0f)] public float radius = 5f;
    [Min(0f)] public float duration = 4f;
    [Min(0f)] public float pulseInterval = 0.5f;

    [Header("Damage and crowd control")]
    [Min(0)] public int damage = 20;
    [Min(0f)] public float stunDuration = 1.5f;
    [Min(0f)] public float damageTakenMultiplier = 1.25f;
    [Min(1)] public int dotDamagePerTick = 3;
    [Min(0.1f)] public float dotTickInterval = 0.5f;
    [Range(0f, 1f)] public float slowMultiplier = 0.7f;
    [Min(0f)] public float slowDuration = 2f;

    [Header("Lion rally")]
    [Min(1f)] public float damageMultiplier = 1.25f;
    [Min(0)] public int pierceBonus = 1;
    [Min(1f)] public float attackSpeedMultiplier = 1.25f;

    [Header("Eagle airstrike")]
    [Min(1f)] public float rangeMultiplier = 1.5f;

    [Header("Habitat coin burst and rain")]
    [Min(0)] public int coinCount = 6;
    [Min(1)] public int coinValue = 5;
    [Min(0)] public int coinRainCount = 0;
    [Min(0f)] public float coinRainDuration = 0f;
    [Min(0.1f)] public float coinRainInterval = 0.5f;
}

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

    [Header("Ability unlocked at tier 4")]
    [SerializeField] private TowerPathAbilitySettings tier4Ability = new TowerPathAbilitySettings();

    [Header("Ability upgrade at tier 5")]
    [SerializeField] private TowerPathAbilitySettings tier5Ability = new TowerPathAbilitySettings();

    public TowerPathAbilitySettings Tier4Ability => tier4Ability;
    public TowerPathAbilitySettings Tier5Ability => tier5Ability;

    /// <summary>Tier 4 unlocks the ability; tier 5 replaces it with its stronger settings.</summary>
    public TowerPathAbilitySettings GetAbilityForTiersBought(int tiersBought)
    {
        if (tiersBought >= 5 && tier5Ability != null && tier5Ability.abilityType != TowerPathAbilityType.None)
            return tier5Ability;
        if (tiersBought >= 4 && tier4Ability != null && tier4Ability.abilityType != TowerPathAbilityType.None)
            return tier4Ability;
        return null;
    }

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
