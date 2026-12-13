using UnityEngine;
using UnityEngine.Events;

/// <summary>How a tower chooses which enemy to attack.</summary>
public enum TowerTargetMode
{
    [Tooltip("The enemy nearest to the tower.")]
    Closest,
    [Tooltip("The enemy furthest along the path (needs EnemyStats.PathProgress to be updated).")]
    First,
    [Tooltip("The enemy least far along the path (needs EnemyStats.PathProgress to be updated).")]
    Last,
    [Tooltip("The enemy with the most current health.")]
    Strongest
}

/// <summary>
/// The shared part of every tower attack: the attack timer, finding a target in range, and the range gizmo.
/// You never add this directly - add ProjectileAttack or MeleeAttack (which build on it).
/// To make a new kind of attack, inherit from this and implement Attack().
/// All numbers come from the Tower's CurrentStats, so upgrades take effect automatically.
/// </summary>
[RequireComponent(typeof(Tower))]
public abstract class TowerAttackBase : MonoBehaviour
{
    [Header("Targeting")]
    [SerializeField] protected TowerTargetMode targetMode = TowerTargetMode.Closest;

    [Tooltip("Only enemies on these layers can be targeted and hit. Set this to your Enemy layer. " +
             "'Everything' (the default) attacks enemies on any layer.")]
    [SerializeField] protected LayerMask enemyLayer = ~0;

    [Header("Events")]
    [Tooltip("Invoked every time the tower attacks. Hook an Animator trigger, a sound or an effect here.")]
    [SerializeField] private UnityEvent onAttack;

    [Header("Debug")]
    [Tooltip("Draws the tower's range in the Scene view when selected.")]
    [SerializeField] private bool drawRange = true;

    protected Tower tower;
    private float cooldown;
    private TowerSpriteAnimation spriteAnimation;

    protected virtual void Awake()
    {
        tower = GetComponent<Tower>();
        spriteAnimation = GetComponent<TowerSpriteAnimation>();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f || tower.IsDisabled) return;

        // Counts down to 0 and stays there, so the tower attacks the moment an enemy enters range.
        cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
        if (cooldown > 0f || !CanAttack())
            return;

        TowerStats stats = tower.CombatStats;

        Vector3 targetPosition;
        Tower nettedTower = FindAttackRedirect(stats.range);
        if (nettedTower != null)
        {
            targetPosition = nettedTower.TryGetComponent(out TowerSpriteAnimation art)
                ? art.NetCenter : nettedTower.transform.position;
            AttackNettedTower(targetPosition, stats);
        }
        else
        {
            EnemyStats target = FindTarget(stats);
            if (target == null)
                return;

            targetPosition = target.transform.position;
            Attack(target, stats);
        }
        spriteAnimation?.PlayAction(Mathf.Min(0.52f, stats.AttackInterval * 0.9f), targetPosition);
        onAttack?.Invoke();

        cooldown = stats.AttackInterval;
    }

    /// <summary>Return false if this attack isn't set up properly (e.g. a missing prefab). Default: always ready.</summary>
    protected virtual bool CanAttack()
    {
        return true;
    }

    /// <summary>Carry out one attack on the chosen target. Called once per attack interval.</summary>
    protected abstract void Attack(EnemyStats target, TowerStats stats);

    protected abstract void AttackNettedTower(Vector3 targetPosition, TowerStats stats);

    private Tower FindAttackRedirect(float range)
    {
        Tower best = null;
        float bestDistance = range;
        foreach (Tower candidate in Tower.RedirectingTowers)
        {
            if (candidate == null || candidate == tower || !candidate.IsDisrupted ||
                candidate.gameObject.scene != gameObject.scene)
                continue;

            float distance = FlatDistance(transform.position, candidate.transform.position);
            if (distance <= bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Picks an enemy in range using the chosen targeting mode, or null if there is none.</summary>
    protected EnemyStats FindTarget(TowerStats stats)
    {
        Vector3 origin = transform.position;
        EnemyStats best = null;
        float bestScore = float.NegativeInfinity;

        foreach (EnemyStats enemy in EnemyStats.Active)
        {
            if (!CanAffect(enemy, stats))
                continue;

            float distance = FlatDistance(origin, enemy.transform.position);
            if (distance > stats.range)
                continue;

            float score;
            switch (targetMode)
            {
                case TowerTargetMode.First: score = enemy.PathProgress; break;
                case TowerTargetMode.Last: score = -enemy.PathProgress; break;
                case TowerTargetMode.Strongest: score = enemy.CurrentHealth; break;
                default: score = -distance; break; // Closest
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = enemy;
            }
        }

        return best;
    }

    /// <summary>
    /// True if this tower is allowed to damage the enemy: it is alive, it is on the Enemy Layer,
    /// and (if it is camo) the tower can see camo.
    /// </summary>
    protected bool CanAffect(EnemyStats enemy, TowerStats stats)
    {
        if (enemy == null || enemy.IsDead)
            return false;

        if ((enemyLayer.value & (1 << enemy.gameObject.layer)) == 0)
            return false;

        return !enemy.IsCamo || stats.canHitCamo;
    }

    /// <summary>Distance on the ground plane only (ignores height).</summary>
    protected static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    protected virtual void OnDrawGizmosSelected()
    {
        if (!drawRange) return;

        Tower t = GetComponent<Tower>();
        if (t == null) return;

        float range = Application.isPlaying ? t.CombatStats.range : t.BaseStats.range;

        Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, range);
    }
}
