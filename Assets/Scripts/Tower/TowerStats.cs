using System;
using UnityEngine;

/// <summary>
/// The numbers that describe a tower. This is plain data - it is not a component, so it is never
/// added to a GameObject. Other scripts hold one of these (the base stats on the tower asset, and a
/// working copy on each tower in the scene).
///
/// It is a STRUCT on purpose: assigning one to another copies all the values, so changing a tower's
/// working copy can never accidentally change the shared base stats.
/// </summary>
[Serializable]
public struct TowerStats
{
    [Header("Damage")]
    [Tooltip("Damage dealt by each hit.")]
    [Min(0)] public int damage;

    [Tooltip("How many enemies one projectile can hit before it is used up.")]
    [Min(1)] public int pierce;

    [Tooltip("Radius of the explosion on hit. 0 = no splash damage.")]
    [Min(0f)] public float splashRadius;

    [Header("Attack")]
    [Tooltip("How far the tower can see and shoot (world units).")]
    [Min(0f)] public float range;

    [Tooltip("Attacks per second. 2 means one attack every 0.5 seconds.")]
    [Min(0.01f)] public float attacksPerSecond;

    [Tooltip("How many projectiles are fired per attack.")]
    [Min(1)] public int projectilesPerShot;

    [Tooltip("How fast projectiles travel (world units per second).")]
    [Min(0f)] public float projectileSpeed;

    [Header("Abilities")]
    [Tooltip("Can this tower target camo enemies?")]
    public bool canHitCamo;

    [Header("Damage Over Time")]
    [Tooltip("Applies damage over time to enemies hit by this tower.")]
    public bool applyDamageOverTime;

    [Tooltip("Damage dealt by each damage-over-time tick.")]
    [Min(1)] public int dotDamagePerTick;

    [Tooltip("Seconds between damage-over-time ticks.")]
    [Min(0.1f)] public float dotTickInterval;

    [Tooltip("How long damage over time lasts after a hit.")]
    [Min(0.1f)] public float dotDuration;

    [Header("Economy (farm towers)")]
    [Tooltip("Money earned each payout. 0 = this tower earns nothing.")]
    [Min(0)] public int incomePerPayout;

    [Tooltip("Seconds between payouts.")]
    [Min(0.1f)] public float incomeInterval;

    /// <summary>Seconds between attacks, worked out from attacksPerSecond.</summary>
    public float AttackInterval => 1f / Mathf.Max(0.01f, attacksPerSecond);

    /// <summary>Seconds between income payouts (never less than 0.1).</summary>
    public float IncomeIntervalSafe => Mathf.Max(0.1f, incomeInterval);

    /// <summary>
    /// Sensible starting values. Used when a new tower asset is created so nothing starts at 0
    /// (a tower with 0 attacks per second or 0 pierce would never work).
    /// </summary>
    public static TowerStats Default => new TowerStats
    {
        damage = 1,
        pierce = 1,
        splashRadius = 0f,
        range = 5f,
        attacksPerSecond = 1f,
        projectilesPerShot = 1,
        projectileSpeed = 10f,
        canHitCamo = false,
        applyDamageOverTime = false,
        dotDamagePerTick = 2,
        dotTickInterval = 1f,
        dotDuration = 3f,
        incomePerPayout = 0,
        incomeInterval = 10f
    };
}
