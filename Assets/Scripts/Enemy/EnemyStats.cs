using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The stats and health of one enemy. Put this on every enemy prefab and type different numbers
/// on each prefab - the script is the same for all enemies.
/// It also keeps a static list of every living enemy, so towers can find targets without physics.
/// </summary>
public class EnemyStats : MonoBehaviour
{
    /// <summary>Every enemy that is currently alive and active in the scene.</summary>
    public static readonly List<EnemyStats> Active = new List<EnemyStats>();

    [Header("Stats")]
    [Tooltip("Health at spawn.")]
    [SerializeField, Min(1)] private int maxHealth = 10;

    [Tooltip("How fast this enemy moves along the path (world units per second). " +
             "Not used yet - the future path-following script will read it.")]
    [SerializeField, Min(0f)] private float moveSpeed = 2f;

    [Header("Abilities")]
    [Tooltip("Camo enemies can only be hit by towers that have 'Can Hit Camo' turned on.")]
    [SerializeField] private bool isCamo = false;

    [Header("Rewards & Damage")]
    [Tooltip("Money the player gets when this enemy is killed.")]
    [SerializeField, Min(0)] private int reward = 1;

    [Tooltip("Damage this enemy deals to the player base when it reaches the end of its spline.")]
    [SerializeField, Min(0)] private int livesDamage = 1;

    [Header("Hit Detection")]
    [Tooltip("Size of this enemy's body (world units, measured on the ground plane). " +
             "A projectile hits when it passes within this distance of the enemy's centre.")]
    [SerializeField, Min(0f)] private float bodyRadius = 0.5f;

    [Header("Health Bar")]
    [Tooltip("Optional. A UI Slider that shows this enemy's health. Its Max Value is set to this enemy's Max Health " +
             "and its Value follows Current Health. If left empty, the script looks for a Slider on this object " +
             "or one of its children.")]
    [SerializeField] private Slider healthBar;

    public int MaxHealth => maxHealth;
    public float MoveSpeed => moveSpeed;
    public bool IsCamo => isCamo;
    public int Reward => reward;
    public int LivesDamage => livesDamage;
    public float BodyRadius => bodyRadius;

    [Header("Runtime (for watching in Play Mode)")]
    [Tooltip("The enemy's health right now. Watch this drop while a tower attacks. " +
             "It is set automatically when the enemy spawns - don't edit it.")]
    [SerializeField] private int currentHealth;

    [Tooltip("Read-only: 1 = normal speed, 0.5 = half speed (while slowed).")]
    [SerializeField] private float speedMultiplier = 1f;

    [Tooltip("Read-only: seconds of damage-over-time left. 0 = no damage-over-time active.")]
    [SerializeField] private float dotTimeLeft;

    public int CurrentHealth => currentHealth;

    /// <summary>1 = normal. Lower while slowed (0.5 = half speed).</summary>
    public float SpeedMultiplier => speedMultiplier;

    /// <summary>Move speed with any slow applied. The path-following script should use this instead of MoveSpeed.</summary>
    public float CurrentMoveSpeed => stunTimeLeft > 0f ? 0f :
        moveSpeed * speedMultiplier * (HasSupportBuff ? supportSpeed : 1f);
    public bool HasSupportBuff => Time.time < supportUntil;

    public bool IsSlowed => slowTimeLeft > 0f;
    public bool HasDamageOverTime => dotTimeLeft > 0f;

    // Debuff bookkeeping.
    private float slowTimeLeft;
    private float stunTimeLeft;
    private float vulnerabilityTimeLeft;
    private float damageTakenMultiplier = 1f;
    private float supportUntil;
    private float supportSpeed = 1f;
    private float supportDamageTaken = 1f;
    private int dotDamagePerTick;
    private float dotTickInterval = 1f;
    private float dotTickTimer;
    public bool IsDead { get; private set; }

    /// <summary>
    /// How far along the path this enemy is. The path-following script should keep this updated
    /// (higher = further along). Towers use it for the 'First' and 'Last' targeting modes.
    /// </summary>
    public float PathProgress { get; set; }

    /// <summary>Fired once when this enemy's health reaches 0 (before it is destroyed).</summary>
    public event Action<EnemyStats> OnDied;

    /// <summary>Fired every time this enemy takes damage.</summary>
    public event Action<EnemyStats> OnDamaged;

    private void Awake()
    {
        // No slider assigned? Use one on this object or its children (e.g. a world-space canvas above the head).
        if (healthBar == null)
            healthBar = GetComponentInChildren<Slider>(true);
    }

    private void OnEnable()
    {
        currentHealth = maxHealth;
        IsDead = false;

        speedMultiplier = 1f;
        slowTimeLeft = 0f;
        stunTimeLeft = 0f;
        vulnerabilityTimeLeft = 0f;
        damageTakenMultiplier = 1f;
        supportUntil = 0f;
        dotTimeLeft = 0f;
        dotDamagePerTick = 0;
        dotTickTimer = 0f;

        UpdateHealthBar();

        if (!Active.Contains(this))
            Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    private void Update()
    {
        if (IsDead)
            return;

        if (stunTimeLeft > 0f) stunTimeLeft = Mathf.Max(0f, stunTimeLeft - Time.deltaTime);
        if (vulnerabilityTimeLeft > 0f)
        {
            vulnerabilityTimeLeft -= Time.deltaTime;
            if (vulnerabilityTimeLeft <= 0f) { vulnerabilityTimeLeft = 0f; damageTakenMultiplier = 1f; }
        }
        // Slow wears off when its time runs out.
        if (slowTimeLeft > 0f)
        {
            slowTimeLeft -= Time.deltaTime;
            if (slowTimeLeft <= 0f)
            {
                slowTimeLeft = 0f;
                speedMultiplier = 1f;
            }
        }

        // Damage over time: deals damage every 'dotTickInterval' seconds until its time runs out.
        if (dotTimeLeft > 0f)
        {
            dotTimeLeft -= Time.deltaTime;
            dotTickTimer += Time.deltaTime;

            if (dotTickTimer >= dotTickInterval)
            {
                dotTickTimer -= dotTickInterval;
                TakeDamage(dotDamagePerTick);

                if (IsDead)
                    return;
            }

            if (dotTimeLeft <= 0f)
            {
                dotTimeLeft = 0f;
                dotDamagePerTick = 0;
                dotTickTimer = 0f;
            }
        }
    }

    /// <summary>
    /// Slows this enemy (0.5 = half speed) for 'duration' seconds. If it is already slowed, the stronger
    /// slow is kept and the time is refreshed (slows never stack on top of each other).
    /// </summary>
    public void ApplySlow(float multiplier, float duration)
    {
        if (IsDead || duration <= 0f)
            return;

        multiplier = Mathf.Clamp(multiplier, 0f, 1f);
        bool alreadySlowed = slowTimeLeft > 0f;

        speedMultiplier = alreadySlowed ? Mathf.Min(speedMultiplier, multiplier) : multiplier;
        slowTimeLeft = Mathf.Max(slowTimeLeft, duration);
    }

    /// <summary>
    /// Deals 'damagePerTick' every 'tickInterval' seconds for 'duration' seconds. If it is already active,
    /// the higher damage is kept and the time is refreshed (it never stacks), and the tick timer is NOT
    /// reset - so a fast attacker that keeps re-applying it can't stop it from ticking.
    /// </summary>
    public void ApplyDamageOverTime(int damagePerTick, float duration, float tickInterval)
    {
        if (IsDead || damagePerTick <= 0 || duration <= 0f)
            return;

        bool alreadyActive = dotTimeLeft > 0f;

        dotDamagePerTick = alreadyActive ? Mathf.Max(dotDamagePerTick, damagePerTick) : damagePerTick;
        dotTickInterval = Mathf.Max(0.1f, tickInterval);
        dotTimeLeft = Mathf.Max(dotTimeLeft, duration);

        if (!alreadyActive)
            dotTickTimer = 0f;
    }

    public void ApplyStun(float duration)
    {
        if (!IsDead && duration > 0f) stunTimeLeft = Mathf.Max(stunTimeLeft, duration);
    }
    public void ApplyDamageVulnerability(float multiplier, float duration)
    {
        if (IsDead || duration <= 0f) return;
        damageTakenMultiplier = Mathf.Max(damageTakenMultiplier, Mathf.Max(1f, multiplier));
        vulnerabilityTimeLeft = Mathf.Max(vulnerabilityTimeLeft, duration);
    }
    /// <summary>Reduces health. Does nothing if the enemy is already dead.</summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0)
            return;

        float defense = HasSupportBuff ? supportDamageTaken : 1f;
        int finalDamage = Mathf.Max(1, Mathf.RoundToInt(amount * damageTakenMultiplier * defense));
        currentHealth = Mathf.Max(0, currentHealth - finalDamage);
        UpdateHealthBar();
        OnDamaged?.Invoke(this);

        if (currentHealth <= 0)
            Die();
    }

    public void ApplySupportBuff(float duration, float moveMultiplier, float damageMultiplier)
    {
        supportSpeed = HasSupportBuff ? Mathf.Max(supportSpeed, moveMultiplier) : moveMultiplier;
        supportDamageTaken = HasSupportBuff ? Mathf.Min(supportDamageTaken, damageMultiplier) : damageMultiplier;
        supportUntil = Mathf.Max(supportUntil, Time.time + duration);
    }

    // Keeps the slider in step with this enemy: its max is this enemy's Max Health, its value is Current Health.
    private void UpdateHealthBar()
    {
        if (healthBar == null)
            return;

        healthBar.minValue = 0f;
        healthBar.maxValue = maxHealth;
        healthBar.wholeNumbers = true;
        healthBar.value = currentHealth;
    }

    private void Die()
    {
        IsDead = true;

        // Leave the target list straight away so nothing can hit this enemy again this frame.
        Active.Remove(this);

        OnDied?.Invoke(this);
        Destroy(gameObject);
    }
}
