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
    [SerializeField] private CurrencyPickup rewardPickup;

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

    public int MaxHealth => Mathf.RoundToInt(maxHealth * mafiaStatMultiplier);
    public float MoveSpeed => moveSpeed;
    public bool IsCamo => isCamo;
    public bool IsFullyCloaked => Time.time < cloakUntil;
    public bool CanBeDetected(bool detectsCamo) =>
        !IsDead && !IsDamageProtected && !IsFullyCloaked && (!IsCamo || detectsCamo);
    private bool IsDamageProtected => mafiaBoss != null && mafiaBoss.IsDamageProtected;
    public int Reward => (int)Math.Min(int.MaxValue,
        (long)Mathf.RoundToInt(reward * mafiaStatMultiplier) + (billionaire != null ? billionaire.TotalCashStolen : 0L));
    public int LivesDamage => Mathf.RoundToInt(livesDamage * mafiaStatMultiplier);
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
    public float CurrentMoveSpeed => stunTimeLeft > 0f || (miniBoss != null && miniBoss.HoldingPosition) ? 0f :
        moveSpeed * speedMultiplier * Mathf.Max(
            IsFullyCloaked ? Mathf.Lerp(1.8f, 1f, Mathf.InverseLerp(cloakStartedAt, cloakUntil, Time.time)) :
                HasMafiaBuff ? mafiaSpeedMultiplier : 1f,
            Mathf.Max(Time.time < supportUntil ? supportSpeed : 1f,
                HasEmpoweredSupport ? empoweredSupportSpeed : 1f));
    public bool HasSupportBuff => Time.time < supportUntil || HasEmpoweredSupport;
    public bool HasEmpoweredSupport => Time.time < empoweredSupportUntil;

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
    private float empoweredSupportUntil;
    private float empoweredSupportSpeed = 1f;
    private float empoweredSupportDamageTaken = 1f;
    private EnemyMiniBoss miniBoss;
    private MafiaBoss mafiaBoss;
    private BillionaireAbilities billionaire;
    private float mafiaBuffUntil;
    private float cloakStartedAt;
    private float cloakUntil;
    private float mafiaStatMultiplier = 1f;
    private float mafiaSpeedMultiplier = 1f;
    private float mafiaDamageTaken = 1f;
    public bool HasMafiaBuff => IsFullyCloaked || mafiaBuffUntil > Time.time ||
        (billionaire != null && billionaire.HasMafiaCharge);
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
        miniBoss = GetComponent<EnemyMiniBoss>();
        mafiaBoss = GetComponent<MafiaBoss>();
        billionaire = GetComponent<BillionaireAbilities>();
        // No slider assigned? Use one on this object or its children (e.g. a world-space canvas above the head).
        if (healthBar == null)
            healthBar = GetComponentInChildren<Slider>(true);
    }

    private void OnEnable()
    {
        mafiaBuffUntil = 0f;
        cloakStartedAt = 0f;
        cloakUntil = 0f;
        mafiaStatMultiplier = mafiaSpeedMultiplier = mafiaDamageTaken = 1f;
        currentHealth = maxHealth;
        IsDead = false;

        speedMultiplier = 1f;
        slowTimeLeft = 0f;
        stunTimeLeft = 0f;
        vulnerabilityTimeLeft = 0f;
        damageTakenMultiplier = 1f;
        supportUntil = 0f;
        empoweredSupportUntil = 0f;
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

        if (mafiaBuffUntil > 0f && !HasMafiaBuff)
        {
            mafiaBuffUntil = 0f;
            mafiaStatMultiplier = mafiaSpeedMultiplier = mafiaDamageTaken = 1f;
            currentHealth = Mathf.Min(currentHealth, MaxHealth);
            UpdateHealthBar();
            OnDamaged?.Invoke(this);
        }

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
        if (IsDead || IsDamageProtected || damagePerTick <= 0 || duration <= 0f)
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
    /// <summary>Reduces health if the enemy is alive and can take damage.</summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || IsDamageProtected || amount <= 0)
            return;

        float defense = Mathf.Min(
            HasMafiaBuff ? mafiaDamageTaken : 1f,
            Mathf.Min(Time.time < supportUntil ? supportDamageTaken : 1f,
                HasEmpoweredSupport ? empoweredSupportDamageTaken : 1f));
        int finalDamage = Mathf.Max(1, Mathf.RoundToInt(amount * damageTakenMultiplier * defense));
        currentHealth = Mathf.Max(0, currentHealth - finalDamage);
        UpdateHealthBar();
        OnDamaged?.Invoke(this);

        if (currentHealth <= 0)
            Die();
    }

    internal bool TryApplyMafiaCloak(float duration)
    {
        if (!IsCamo || IsDead || duration <= 0f || HasMafiaBuff || HasEmpoweredSupport)
            return false;

        cloakStartedAt = Time.time;
        cloakUntil = Time.time + duration;
        return true;
    }

    public void ApplyMafiaBuff(float duration, float statsMultiplier = 1f, float movement = 1f, float damageTaken = 1f)
    {
        if (IsDead || duration <= 0f || HasMafiaBuff || HasEmpoweredSupport)
            return;

        int previousMaxHealth = MaxHealth;
        mafiaBuffUntil = Time.time + duration;
        mafiaStatMultiplier = statsMultiplier;
        mafiaSpeedMultiplier = movement;
        mafiaDamageTaken = damageTaken;
        currentHealth = Mathf.Clamp(currentHealth + Mathf.Max(0, MaxHealth - previousMaxHealth), 0, MaxHealth);
        UpdateHealthBar();
        OnDamaged?.Invoke(this);
    }

    public void ApplySupportBuff(float duration, float moveMultiplier, float damageMultiplier)
    {
        bool alreadySupported = Time.time < supportUntil;
        supportSpeed = alreadySupported ? Mathf.Max(supportSpeed, moveMultiplier) : moveMultiplier;
        supportDamageTaken = alreadySupported ? Mathf.Min(supportDamageTaken, damageMultiplier) : damageMultiplier;
        supportUntil = Mathf.Max(supportUntil, Time.time + duration);
    }

    public void ApplyEmpoweredSupport(float duration, float moveMultiplier, float damageMultiplier)
    {
        if (IsDead || duration <= 0f || HasMafiaBuff || HasEmpoweredSupport)
            return;

        empoweredSupportUntil = Time.time + duration;
        empoweredSupportSpeed = moveMultiplier;
        empoweredSupportDamageTaken = damageMultiplier;
    }

    // Keeps the slider in step with this enemy: its max is this enemy's Max Health, its value is Current Health.
    private void UpdateHealthBar()
    {
        if (healthBar == null)
            return;

        healthBar.minValue = 0f;
        healthBar.maxValue = MaxHealth;
        healthBar.wholeNumbers = true;
        healthBar.value = currentHealth;
    }

    private void Die()
    {
        if (IsDead)
            return;

        IsDead = true;
        Active.Remove(this);
        DropReward();
        OnDied?.Invoke(this);
        Destroy(gameObject);
    }

    private void DropReward()
    {
        int amount = Reward;
        if (amount <= 0)
            return;

        if (rewardPickup == null)
        {
            PlayerMoney.Instance?.Add(amount);
            return;
        }

        int count = miniBoss != null ? Mathf.Min(8, amount) : 1;
        int valuePerCoin = amount / count;
        int extraCoins = amount % count;
        Vector3 start = transform.position + Vector3.up * 0.2f;
        float firstAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < count; i++)
        {
            float angle = firstAngle + i * Mathf.PI * 2f / count;
            float scatter = count > 1 ? UnityEngine.Random.Range(0.8f, 1.5f) : 0.4f;
            Vector3 landing = start + new Vector3(Mathf.Cos(angle) * scatter, 0f, Mathf.Sin(angle) * scatter);
            CurrencyPickup coin = Instantiate(rewardPickup, start, Quaternion.identity);
            if (coin.gameObject.scene != gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(coin.gameObject, gameObject.scene);
            if (coin.TryGetComponent(out Collider hitbox))
                hitbox.enabled = false;

            coin.Initialize(valuePerCoin + (i < extraCoins ? 1 : 0), landing, autoCollect: true);
        }
    }
}
