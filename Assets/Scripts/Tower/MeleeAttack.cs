using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A close-range attack: damages enemies directly, with no projectile.
/// Range comes from the tower's Range stat (make it small for a melee tower).
/// For the multi-target modes, the PIERCE stat is the maximum number of enemies one swing can hit.
/// </summary>
public class MeleeAttack : TowerAttackBase
{
    public enum MeleeHitMode
    {
        [Tooltip("Hits only the chosen target.")]
        SingleTarget,

        [Tooltip("Hits the chosen target and enemies within 'Splash Radius' of it (up to 'Pierce' enemies in total).")]
        Cleave,

        [Tooltip("Hits every enemy within range of the tower, nearest first (up to 'Pierce' enemies). Like a spin attack.")]
        AllInRange
    }

    private enum ImpactEffect { None, LionClaws, GorillaSmash, SnakeBite }

    [Header("Melee")]
    [SerializeField] private MeleeHitMode hitMode = MeleeHitMode.SingleTarget;
    [SerializeField] private ImpactEffect impactEffect;

    [Header("Ground Smash Audio")]
    [SerializeField] private AudioClip groundSmashSound;
    [SerializeField, Range(0f, 1f)] private float groundSmashVolume = 0.55f;
    [SerializeField] private AudioClip shockwaveSound;
    [SerializeField, Range(0f, 1f)] private float shockwaveVolume = 0.65f;

    [Header("Snake Audio")]
    [SerializeField] private AudioClip biteSound;
    [SerializeField, Range(0f, 1f)] private float biteVolume = 0.52f;
    [SerializeField] private AudioClip poisonReleaseSound;
    [SerializeField, Range(0f, 1f)] private float poisonReleaseVolume = 0.56f;

    [Header("Debuff: Slow")]
    [Tooltip("If ticked, every enemy hit by a swing is slowed.")]
    [SerializeField] private bool applySlow = false;

    [Tooltip("Speed multiplier while slowed. 0.5 = half speed, 0.25 = a quarter of normal speed.")]
    [SerializeField, Range(0f, 1f)] private float slowMultiplier = 0.5f;

    [Tooltip("Seconds the slow lasts. Each new hit refreshes it.")]
    [SerializeField, Min(0.1f)] private float slowDuration = 2f;

    // Reused each swing so it doesn't create a new list every attack.
    private readonly List<EnemyStats> hitList = new List<EnemyStats>();
    private AudioSource attackAudio;

    protected override void Attack(EnemyStats target, TowerStats stats)
    {
        hitList.Clear();
        int maxTargets = Mathf.Max(1, stats.pierce);

        switch (hitMode)
        {
            case MeleeHitMode.Cleave:
                CollectCleave(target, stats, maxTargets);
                break;

            case MeleeHitMode.AllInRange:
                CollectAllInRange(target, stats, maxTargets);
                break;

            default: // SingleTarget
                hitList.Add(target);
                break;
        }

        int first = tower.GetTiersBought(0);
        int second = tower.GetTiersBought(1);
        int tier = Mathf.Max(first, second);
        if (hitList.Count > 0 && TryGetComponent(out LionSoundEffects lionSounds))
            lionSounds.PlayScratch();

        if (impactEffect == ImpactEffect.GorillaSmash && hitList.Count > 0)
            PlayGroundSmash(transform.position, tier);
        else if (impactEffect == ImpactEffect.SnakeBite && hitList.Count > 0)
            PlayAttackSound(biteSound, biteVolume);

        // Damage only after the list is built, because killing an enemy changes the enemy list.
        foreach (EnemyStats enemy in hitList)
        {
            if (enemy == null)
                continue;

            if (impactEffect == ImpactEffect.LionClaws)
                TowerCombatEffects.Claws(enemy.transform.position, first, second);
            else if (impactEffect == ImpactEffect.SnakeBite)
                TowerCombatEffects.SnakeBite(enemy.transform.position, tier);

            enemy.TakeDamage(stats.damage);

            // No point debuffing an enemy that just died from the hit.
            if (!enemy.IsDead)
                ApplyDebuffs(enemy);
        }

        hitList.Clear();
    }

    protected override void AttackNettedTower(Vector3 targetPosition, TowerStats stats)
    {
        int first = tower.GetTiersBought(0);
        int second = tower.GetTiersBought(1);
        int tier = Mathf.Max(first, second);
        switch (impactEffect)
        {
            case ImpactEffect.LionClaws:
                TowerCombatEffects.Claws(targetPosition, first, second);
                if (TryGetComponent(out LionSoundEffects lionSounds))
                    lionSounds.PlayScratch();
                break;
            case ImpactEffect.GorillaSmash:
                PlayGroundSmash(targetPosition, tier);
                break;
            case ImpactEffect.SnakeBite:
                TowerCombatEffects.SnakeBite(targetPosition, tier);
                PlayAttackSound(biteSound, biteVolume);
                break;
        }
    }

    public void PlayShockwaveSound() => PlayAttackSound(shockwaveSound, shockwaveVolume);

    public void PlayPoisonReleaseSound() => PlayAttackSound(poisonReleaseSound, poisonReleaseVolume);

    private void PlayGroundSmash(Vector3 position, int tier)
    {
        TowerCombatEffects.Smash(position, tier);
        PlayAttackSound(groundSmashSound, groundSmashVolume);
    }

    private void PlayAttackSound(AudioClip clip, float volume)
    {
        if (clip == null || volume <= 0f) return;

        if (attackAudio == null)
        {
            attackAudio = gameObject.AddComponent<AudioSource>();
            attackAudio.playOnAwake = false;
            attackAudio.spatialBlend = 0f;
        }

        attackAudio.PlayOneShot(clip, volume * MusicSettings.SoundVolume);
    }

    private void ApplyDebuffs(EnemyStats enemy)
    {
        if (applySlow)
            enemy.ApplySlow(slowMultiplier, slowDuration);

        if (tower.CombatStats.applyDamageOverTime)
        {
            TowerStats stats = tower.CombatStats;
            enemy.ApplyDamageOverTime(stats.dotDamagePerTick, stats.dotDuration, stats.dotTickInterval);
        }
    }

    // The chosen target first, then the enemies nearest to it that are within the splash radius.
    private void CollectCleave(EnemyStats target, TowerStats stats, int maxTargets)
    {
        hitList.Add(target);
        if (stats.splashRadius <= 0f || maxTargets <= 1)
            return;

        Vector3 center = target.transform.position;
        List<EnemyStats> nearby = new List<EnemyStats>();

        foreach (EnemyStats enemy in EnemyStats.Active)
        {
            if (enemy == target || !CanAffect(enemy, stats))
                continue;

            if (FlatDistance(center, enemy.transform.position) <= stats.splashRadius + enemy.BodyRadius)
                nearby.Add(enemy);
        }

        nearby.Sort((a, b) =>
            FlatDistance(center, a.transform.position).CompareTo(FlatDistance(center, b.transform.position)));

        for (int i = 0; i < nearby.Count && hitList.Count < maxTargets; i++)
            hitList.Add(nearby[i]);
    }

    // Every enemy within the tower's range, nearest to the tower first.
    private void CollectAllInRange(EnemyStats target, TowerStats stats, int maxTargets)
    {
        Vector3 origin = transform.position;
        List<EnemyStats> inRange = new List<EnemyStats>();

        foreach (EnemyStats enemy in EnemyStats.Active)
        {
            if (!CanAffect(enemy, stats))
                continue;

            if (FlatDistance(origin, enemy.transform.position) <= stats.range)
                inRange.Add(enemy);
        }

        inRange.Sort((a, b) =>
            FlatDistance(origin, a.transform.position).CompareTo(FlatDistance(origin, b.transform.position)));

        for (int i = 0; i < inRange.Count && hitList.Count < maxTargets; i++)
            hitList.Add(inRange[i]);
    }
}
