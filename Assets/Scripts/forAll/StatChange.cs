using System;
using UnityEngine;

/// <summary>Which stat of a tower an upgrade changes. Matches the fields in TowerStats.</summary>
public enum StatType
{
    Damage,
    Pierce,
    SplashRadius,
    Range,
    AttacksPerSecond,
    ProjectilesPerShot,
    ProjectileSpeed,
    CanHitCamo,
    IncomePerPayout,
    IncomeInterval,
    ApplyDamageOverTime,
    DotDamagePerTick,
    DotTickInterval,
    DotDuration
}

/// <summary>How the value is applied to the stat.</summary>
public enum ChangeMode
{
    [Tooltip("Adds the value to the stat. Use a negative value to subtract.")]
    Add,

    [Tooltip("Multiplies the stat by the value (1.2 = +20%, 0.8 = -20%).")]
    Multiply,

    [Tooltip("Replaces the stat with the value.")]
    Set
}

/// <summary>
/// One change an upgrade makes to a tower: "Pierce  Add  2" or "AttacksPerSecond  Multiply  1.25".
/// An upgrade can hold several of these.
/// </summary>
[Serializable]
public struct StatChange
{
    [Tooltip("The stat this change affects.")]
    public StatType stat;

    [Tooltip("How the value is applied: Add, Multiply or Set.")]
    public ChangeMode mode;

    [Tooltip("The amount. Whole-number stats are rounded. 'Can Hit Camo' and 'Apply Damage Over Time' turn on above 0.5; the mode is ignored for these toggles.")]
    public float value;

    /// <summary>Applies this change to the given stats. Results are kept within sensible limits.</summary>
    public void ApplyTo(ref TowerStats stats)
    {
        switch (stat)
        {
            case StatType.Damage:
                stats.damage = Mathf.Max(0, ApplyInt(stats.damage));
                break;
            case StatType.Pierce:
                stats.pierce = Mathf.Max(1, ApplyInt(stats.pierce));
                break;
            case StatType.SplashRadius:
                stats.splashRadius = Mathf.Max(0f, ApplyFloat(stats.splashRadius));
                break;
            case StatType.Range:
                stats.range = Mathf.Max(0f, ApplyFloat(stats.range));
                break;
            case StatType.AttacksPerSecond:
                stats.attacksPerSecond = Mathf.Max(0.01f, ApplyFloat(stats.attacksPerSecond));
                break;
            case StatType.ProjectilesPerShot:
                stats.projectilesPerShot = Mathf.Max(1, ApplyInt(stats.projectilesPerShot));
                break;
            case StatType.ProjectileSpeed:
                stats.projectileSpeed = Mathf.Max(0f, ApplyFloat(stats.projectileSpeed));
                break;
            case StatType.CanHitCamo:
                stats.canHitCamo = value > 0.5f;
                break;
            case StatType.IncomePerPayout:
                stats.incomePerPayout = Mathf.Max(0, ApplyInt(stats.incomePerPayout));
                break;
            case StatType.IncomeInterval:
                stats.incomeInterval = Mathf.Max(0.1f, ApplyFloat(stats.incomeInterval));
                break;
            case StatType.ApplyDamageOverTime:
                stats.applyDamageOverTime = value > 0.5f;
                break;
            case StatType.DotDamagePerTick:
                stats.dotDamagePerTick = Mathf.Max(1, ApplyInt(stats.dotDamagePerTick));
                break;
            case StatType.DotTickInterval:
                stats.dotTickInterval = Mathf.Max(0.1f, ApplyFloat(stats.dotTickInterval));
                break;
            case StatType.DotDuration:
                stats.dotDuration = Mathf.Max(0.1f, ApplyFloat(stats.dotDuration));
                break;
        }
    }

    private float ApplyFloat(float current)
    {
        switch (mode)
        {
            case ChangeMode.Add: return current + value;
            case ChangeMode.Multiply: return current * value;
            default: return value;
        }
    }

    private int ApplyInt(int current)
    {
        return Mathf.RoundToInt(ApplyFloat(current));
    }
}
