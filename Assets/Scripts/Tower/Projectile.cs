using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A projectile fired by a tower. It flies in a straight line, damages the enemies it passes through
/// (up to the tower's pierce), and optionally explodes for splash damage.
/// Hits are found by distance checks against EnemyStats.Active, so no colliders or Rigidbodies are needed.
/// The stats are copied in by TowerAttack through Initialize().
/// </summary>
public class Projectile : MonoBehaviour
{
    [Tooltip("How close (on the ground plane) the projectile must pass to an enemy's centre, on top of the " +
             "enemy's own Body Radius, to count as a hit.")]
    [SerializeField, Min(0f)] private float hitRadius = 0.2f;

    [SerializeField] private Sprite flightSprite;
    [SerializeField] private AudioClip impactSound;
    [SerializeField, Range(0f, 1f)] private float impactVolume = 0.35f;

    private Transform spriteVisual;
    private Transform cameraView;
    private Vector3 direction;
    private int damage;
    private int pierceLeft;
    private float speed;
    private float splashRadius;
    private bool canHitCamo;
    private LayerMask targetLayers;
    private float maxDistance;
    private float travelled;
    private bool initialized;
    private Vector3? nettedTowerImpact;

    // Enemies this projectile has already hit, so one projectile can't hit the same enemy twice.
    private readonly HashSet<EnemyStats> alreadyHit = new HashSet<EnemyStats>();

    /// <summary>Called by TowerAttack right after spawning. Copies the values it needs from the tower's stats.</summary>
    public void Initialize(Vector3 shotDirection, TowerStats stats, LayerMask targetLayers, Vector3? nettedTowerImpact = null)
    {
        this.targetLayers = targetLayers;
        this.nettedTowerImpact = nettedTowerImpact;
        direction = shotDirection.sqrMagnitude > 0.0001f ? shotDirection.normalized : transform.forward;
        damage = stats.damage;
        pierceLeft = Mathf.Max(1, stats.pierce);
        speed = stats.projectileSpeed;
        splashRadius = stats.splashRadius;
        canHitCamo = stats.canHitCamo;

        // Gives up after flying a bit past the tower's range, so misses don't fly forever.
        maxDistance = MaxTravelDistance(stats);

        initialized = true;
        if (flightSprite != null)
        {
            spriteVisual = new GameObject("Projectile Sprite").transform;
            spriteVisual.SetParent(transform, false);
            spriteVisual.gameObject.AddComponent<SpriteRenderer>().sprite = flightSprite;
            if (Camera.main != null)
                cameraView = Camera.main.transform;
            OrientSprite();
        }
    }

    public static float MaxTravelDistance(TowerStats stats) => stats.range * 1.5f + 1f;

    private void Update()
    {
        if (!initialized || Time.deltaTime <= 0f)
            return;

        float step = speed * Time.deltaTime;
        if (nettedTowerImpact is Vector3 impact)
        {
            transform.position = Vector3.MoveTowards(transform.position, impact, step);
            if ((transform.position - impact).sqrMagnitude < 0.000001f || step <= 0f)
            {
                PlayImpact(impact);
                Destroy(gameObject);
            }
            return;
        }

        Vector3 start = transform.position;
        Vector3 end = start + direction * step;

        // Checks the whole stretch travelled this frame (not just the end point),
        // so fast projectiles can't skip over an enemy.
        CheckHits(start, end);

        transform.position = end;
        travelled += step;

        if (pierceLeft <= 0 || travelled >= maxDistance)
            Destroy(gameObject);
    }

    private void LateUpdate()
    {
        OrientSprite();
    }

    private void OrientSprite()
    {
        if (spriteVisual == null || cameraView == null)
            return;

        float x = Vector3.Dot(direction, cameraView.right);
        float y = Vector3.Dot(direction, cameraView.up);
        spriteVisual.rotation = cameraView.rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(y, x) * Mathf.Rad2Deg);
    }

    private void CheckHits(Vector3 start, Vector3 end)
    {
        List<EnemyStats> enemies = EnemyStats.Active;

        // Backwards, because killing an enemy removes it from the list.
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            if (pierceLeft <= 0)
                return;

            if (i >= enemies.Count)
                continue;

            EnemyStats enemy = enemies[i];
            if (!CanAffect(enemy) || alreadyHit.Contains(enemy))
                continue;

            float distance = DistanceToSegment(enemy.transform.position, start, end);
            if (distance <= hitRadius + enemy.BodyRadius)
                HitEnemy(enemy);
        }
    }

    private void HitEnemy(EnemyStats enemy)
    {
        PlayImpact(enemy.transform.position);
        alreadyHit.Add(enemy);
        pierceLeft--;

        if (splashRadius > 0f)
            Explode(enemy.transform.position);
        else
            enemy.TakeDamage(damage);
    }

    private void PlayImpact(Vector3 position)
    {
        TowerCombatEffects.FeatherImpact(flightSprite, position, direction);
        EagleSoundEffects.PlayOneShot(impactSound, impactVolume, gameObject.scene);
    }

    // Damages every valid enemy near the point of impact (including the one that was hit).
    private void Explode(Vector3 center)
    {
        List<EnemyStats> enemies = EnemyStats.Active;

        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            if (i >= enemies.Count)
                continue;

            EnemyStats enemy = enemies[i];
            if (!CanAffect(enemy))
                continue;

            float distance = FlatDistance(center, enemy.transform.position);
            if (distance <= splashRadius + enemy.BodyRadius)
                enemy.TakeDamage(damage);
        }
    }

    private bool CanAffect(EnemyStats enemy)
    {
        if (enemy == null || !enemy.CanBeDetected(canHitCamo))
            return false;

        if ((targetLayers.value & (1 << enemy.gameObject.layer)) == 0)
            return false;

        return true;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // Shortest distance (on the ground plane) from a point to the line segment a -> b.
    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector2 p = new Vector2(point.x, point.z);
        Vector2 start = new Vector2(a.x, a.z);
        Vector2 end = new Vector2(b.x, b.z);

        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;

        float t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(p - start, segment) / lengthSquared) : 0f;
        return Vector2.Distance(p, start + segment * t);
    }
}
