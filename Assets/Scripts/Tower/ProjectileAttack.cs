using UnityEngine;

/// <summary>
/// A ranged attack: fires projectiles at an enemy in range.
/// Needs a Projectile Prefab (a prefab with the Projectile component on it).
/// </summary>
public class ProjectileAttack : TowerAttackBase
{
    [Header("Projectile")]
    [Tooltip("A prefab with the Projectile component on it.")]
    [SerializeField] private GameObject projectilePrefab;

    [Tooltip("Where projectiles spawn. Leave empty to use this object's position.")]
    [SerializeField] private Transform firePoint;

    [Tooltip("If ticked, projectiles fly level (ignoring height differences). " +
             "Recommended when towers and enemies are on a flat ground.")]
    [SerializeField] private bool flattenToGround = true;

    [Header("Multiple Projectiles")]
    [Tooltip("Angle (degrees) between projectiles when a tower fires more than one per attack.")]
    [SerializeField, Min(0f)] private float spreadAngle = 8f;

    protected override void Awake()
    {
        base.Awake();

        if (firePoint == null)
            firePoint = transform;

        if (projectilePrefab == null)
            Debug.LogWarning($"[ProjectileAttack] '{name}': no Projectile Prefab assigned - this tower can't shoot.", this);
    }

    protected override bool CanAttack()
    {
        return projectilePrefab != null;
    }

    protected override void Attack(EnemyStats target, TowerStats stats)
    {
        Vector3 origin = firePoint.position;

        Vector3 direction = target.transform.position - origin;
        if (flattenToGround)
            direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
            direction = transform.forward;

        direction.Normalize();

        int count = Mathf.Max(1, stats.projectilesPerShot);
        for (int i = 0; i < count; i++)
        {
            // Spread the projectiles evenly around the aim direction (centred on it).
            float angle = (i - (count - 1) * 0.5f) * spreadAngle;
            Vector3 shotDirection = Quaternion.AngleAxis(angle, Vector3.up) * direction;

            GameObject instance = Instantiate(projectilePrefab, origin, Quaternion.LookRotation(shotDirection));

            Projectile projectile = instance.GetComponent<Projectile>();
            if (projectile == null)
            {
                Debug.LogWarning($"[ProjectileAttack] '{name}': the Projectile Prefab has no Projectile component.", this);
                Destroy(instance);
                return;
            }

            projectile.Initialize(shotDirection, stats, enemyLayer);
        }
    }
}