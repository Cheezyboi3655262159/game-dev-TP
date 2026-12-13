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

        Vector3 direction = GetAimOffset(target, stats, origin);

        if (direction.sqrMagnitude < 0.0001f)
            direction = transform.forward;

        direction.Normalize();

        int count = Mathf.Max(1, stats.projectilesPerShot);
        for (int i = 0; i < count; i++)
        {
            // Spread the projectiles evenly around the aim direction (centred on it).
            float angle = (i - (count - 1) * 0.5f) * spreadAngle;
            Vector3 shotDirection = Quaternion.AngleAxis(angle, Vector3.up) * direction;

            if (!Launch(origin, shotDirection, stats))
                return;

            if (i == 0 && TryGetComponent(out EagleSoundEffects sounds))
                sounds.PlayLaunch();
        }
    }

    protected override void AttackNettedTower(Vector3 targetPosition, TowerStats stats)
    {
        Vector3 origin = firePoint.position;
        Vector3 offset = targetPosition - origin;
        Vector3 direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : transform.forward;
        if (Launch(origin, direction, stats, targetPosition) && TryGetComponent(out EagleSoundEffects sounds))
            sounds.PlayLaunch();
    }

    private bool Launch(Vector3 origin, Vector3 direction, TowerStats stats, Vector3? nettedTowerImpact = null)
    {
        GameObject instance = Instantiate(projectilePrefab, origin, Quaternion.LookRotation(direction));
        if (!instance.TryGetComponent(out Projectile projectile))
        {
            Debug.LogWarning($"[ProjectileAttack] '{name}': the Projectile Prefab has no Projectile component.", this);
            Destroy(instance);
            return false;
        }

        projectile.Initialize(direction, stats, enemyLayer, nettedTowerImpact);
        return true;
    }

    private Vector3 GetAimOffset(EnemyStats target, TowerStats stats, Vector3 origin)
    {
        Vector3 currentOffset = GetShotOffset(origin, target.transform.position);
        float projectileSpeed = stats.projectileSpeed;
        if (projectileSpeed <= 0f || !target.TryGetComponent(out EnemyPathFollower follower))
            return currentOffset;

        float maxFlightTime = Projectile.MaxTravelDistance(stats) / projectileSpeed;
        float flightTime = Mathf.Min(currentOffset.magnitude / projectileSpeed, maxFlightTime);
        Vector3 aimOffset = currentOffset;

        // The enemy's future position changes the distance the feather must travel.
        // Refine the estimate until both agree to within a few milliseconds.
        for (int i = 0; i < 6; i++)
        {
            aimOffset = GetShotOffset(origin, follower.PredictPosition(flightTime));
            float revisedTime = Mathf.Min(aimOffset.magnitude / projectileSpeed, maxFlightTime);
            if (Mathf.Abs(revisedTime - flightTime) < 0.005f)
                break;

            flightTime = revisedTime;
        }

        return aimOffset;
    }

    private Vector3 GetShotOffset(Vector3 origin, Vector3 aimPoint)
    {
        Vector3 offset = aimPoint - origin;
        if (flattenToGround)
            offset.y = 0f;
        return offset;
    }
}
