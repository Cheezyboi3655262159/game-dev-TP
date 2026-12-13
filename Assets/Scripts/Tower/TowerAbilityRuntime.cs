using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

[RequireComponent(typeof(Tower))]
public class TowerAbilityRuntime : MonoBehaviour
{
    private Tower tower;
    private readonly float[] cooldowns = new float[2];
    private int interruptionVersion;
    public Tower Tower => tower != null ? tower : (tower = GetComponent<Tower>());

    private void Awake() { tower = GetComponent<Tower>(); }
    private void Update() { for (int i = 0; i < cooldowns.Length; i++) cooldowns[i] = Mathf.Max(0f, cooldowns[i] - Time.deltaTime); }

    public TowerPathAbilitySettings GetAbility(int pathIndex)
    {
        TowerPath path = Tower.GetPath(pathIndex);
        return path != null ? path.GetAbilityForTiersBought(Tower.GetTiersBought(pathIndex)) : null;
    }
    public float GetCooldown(int pathIndex) => pathIndex >= 0 && pathIndex < cooldowns.Length ? cooldowns[pathIndex] : 0f;
    public bool CanUse(int pathIndex) => !Tower.IsDisabled && GetAbility(pathIndex) != null && GetCooldown(pathIndex) <= 0f;

    public void Interrupt()
    {
        interruptionVersion++;
        StopAllCoroutines();
        if (TryGetComponent(out TowerSpriteAnimation visual))
            visual.InterruptAbility();
    }

    public bool Use(int pathIndex, Vector3 targetPosition)
    {
        TowerPathAbilitySettings a = GetAbility(pathIndex);
        if (a == null || !CanUse(pathIndex) || Time.timeScale <= 0f) return false;
        int tier = Tower.GetTiersBought(pathIndex);
        int version = interruptionVersion;
        Func<bool> castActive = () => this != null && isActiveAndEnabled && version == interruptionVersion;
        switch (a.abilityType)
        {
            case TowerPathAbilityType.LionRally: LionRally(a, tier, castActive); break;
            case TowerPathAbilityType.GorillaGroundSlam: GroundSlam(a, tier, castActive); break;
            case TowerPathAbilityType.EagleAirstrike: Airstrike(a, targetPosition, tier, castActive); break;
            case TowerPathAbilityType.SnakePoisonCloud:
                if (!PoisonCloud(a, tier, castActive)) return false;
                break;
            case TowerPathAbilityType.HabitatCoinBurst: CoinBurst(a); break;
            default: return false;
        }
        if (a.abilityType != TowerPathAbilityType.HabitatCoinBurst && TryGetComponent(out TowerSpriteAnimation spriteAnimation))
            spriteAnimation.PlayAction(0.55f, targetPosition, isAbility: true);
        cooldowns[pathIndex] = a.cooldown;
        return true;
    }

    public float GetAbilityRange(int pathIndex)
    {
        TowerPathAbilitySettings a = GetAbility(pathIndex);
        return a != null && a.abilityType == TowerPathAbilityType.EagleAirstrike ? Tower.CombatStats.range * a.rangeMultiplier : 0f;
    }

    private void LionRally(TowerPathAbilitySettings ability, int tier, Func<bool> castActive)
    {
        Tower source = Tower;
        if (source.TryGetComponent(out LionSoundEffects lionSounds))
            lionSounds.PlayRoar();

        float range = source.CurrentStats.range;
        TowerCombatEffects.Rally(source.transform.position, range, ability.duration, castActive);
        if (TryGetComponent(out TowerSpriteAnimation visual))
            visual.PlayRallyGlow(ability.duration);

        foreach (Tower ally in FindObjectsByType<Tower>(FindObjectsSortMode.None))
        {
            if (ally == source || !ally.isActiveAndEnabled) continue;
            if (FlatDistance(source.transform.position, ally.transform.position) <= range)
                ally.ApplyLionRally(ability, tier, castActive);
        }
    }
    private void GroundSlam(TowerPathAbilitySettings ability, int tier, Func<bool> castActive)
    {
        Vector3 center = TowerCombatEffects.GroundAt(Tower.transform.position);
        float radius = Tower.CurrentStats.range;
        float travelTime = tier >= 5 ? 0.65f : 0.5f;
        TowerCombatEffects.Shockwave(center, radius, travelTime, tier, castActive);
        if (TryGetComponent(out MeleeAttack melee))
            melee.PlayShockwaveSound();

        StartCoroutine(PropagateShockwave(center, radius, travelTime, ability));
    }

    private IEnumerator PropagateShockwave(Vector3 center, float range, float travelTime, TowerPathAbilitySettings ability)
    {
        var hit = new HashSet<EnemyStats>();
        bool detectsCamo = Tower.CombatStats.canHitCamo;
        float elapsed = 0f;
        float previousRadius = 0f;
        while (true)
        {
            float radius = range * Mathf.Clamp01(elapsed / travelTime);
            for (int i = EnemyStats.Active.Count - 1; i >= 0; i--)
            {
                if (i >= EnemyStats.Active.Count) continue;
                EnemyStats enemy = EnemyStats.Active[i];
                if (enemy == null || !enemy.CanBeDetected(detectsCamo)) continue;

                float distance = FlatDistance(center, enemy.transform.position);
                if (distance + enemy.BodyRadius < previousRadius || distance - enemy.BodyRadius > radius || !hit.Add(enemy))
                    continue;

                enemy.TakeDamage(ability.damage);
                if (!enemy.IsDead) enemy.ApplyStun(ability.stunDuration);
            }

            if (elapsed >= travelTime) yield break;
            previousRadius = radius;
            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    private void Airstrike(TowerPathAbilitySettings ability, Vector3 center, int tier, Func<bool> castActive)
    {
        TryGetComponent(out EagleSoundEffects sounds);
        bool detectsCamo = Tower.CombatStats.canHitCamo;
        int count = tier >= 5 ? 5 : 2;
        Camera view = Camera.main;
        Vector3 screenRight = view != null ? view.transform.right : Vector3.right;
        Vector3 groundRight = Vector3.ProjectOnPlane(screenRight, Vector3.up).normalized;
        if (groundRight.sqrMagnitude < 0.001f) groundRight = Vector3.right;
        float sweepWidth = Mathf.Min(ability.radius * 0.95f, 6f);

        for (int i = 0; i < count; i++)
        {
            float offset = Mathf.Lerp(-sweepWidth * 0.5f, sweepWidth * 0.5f, i / (float)(count - 1));
            Vector3 impact = TowerCombatEffects.GroundAt(center + groundRight * offset);
            int damage = ability.damage / count + (i < ability.damage % count ? 1 : 0);
            TowerCombatEffects.DropEgg(impact, i * 0.13f,
                () => DamageAirstrikeArea(center, ability.radius, damage, detectsCamo), castActive, sounds);
        }
    }

    private static void DamageAirstrikeArea(Vector3 center, float radius, int damage, bool detectsCamo)
    {
        foreach (EnemyStats enemy in EnemyStats.Active.ToArray())
            if (enemy != null && enemy.CanBeDetected(detectsCamo) && FlatDistance(center, enemy.transform.position) <= radius + enemy.BodyRadius)
                enemy.TakeDamage(damage);
    }

    private bool PoisonCloud(TowerPathAbilitySettings ability, int tier, Func<bool> castActive)
    {
        if (!TryFindNearestLanePoint(Tower.transform.position, out Vector3 lanePoint)) return false;

        Vector3 center = TowerCombatEffects.GroundAt(lanePoint);
        TowerCombatEffects.PoisonCloud(center, ability.radius, ability.duration, tier, castActive);
        if (TryGetComponent(out MeleeAttack melee))
            melee.PlayPoisonReleaseSound();

        StartCoroutine(CloudRoutine(center, ability));
        return true;
    }

    private bool TryFindNearestLanePoint(Vector3 origin, out Vector3 center)
    {
        const int samples = 96;
        center = origin;
        float nearest = float.PositiveInfinity;
        foreach (EnemyWaveSpawner spawner in FindObjectsByType<EnemyWaveSpawner>(FindObjectsSortMode.None))
        {
            SplineContainer path = spawner.EnemyPath;
            if (path == null || path.Spline == null || path.Spline.Count < 2) continue;

            Vector3 previous = path.transform.TransformPoint(SplineUtility.EvaluatePosition(path.Spline, 0f));
            for (int i = 1; i <= samples; i++)
            {
                Vector3 next = path.transform.TransformPoint(SplineUtility.EvaluatePosition(path.Spline, i / (float)samples));
                Vector2 segment = new Vector2(next.x - previous.x, next.z - previous.z);
                Vector2 offset = new Vector2(origin.x - previous.x, origin.z - previous.z);
                float fraction = segment.sqrMagnitude > 0f
                    ? Mathf.Clamp01(Vector2.Dot(offset, segment) / segment.sqrMagnitude)
                    : 0f;
                Vector3 point = Vector3.Lerp(previous, next, fraction);
                float distance = FlatDistance(origin, point);
                if (distance < nearest)
                {
                    nearest = distance;
                    center = point;
                }
                previous = next;
            }
        }

        if (nearest < float.PositiveInfinity) return true;

        foreach (EnemyStats enemy in EnemyStats.Active)
        {
            if (enemy == null || !enemy.CanBeDetected(Tower.CombatStats.canHitCamo)) continue;
            float distance = FlatDistance(origin, enemy.transform.position);
            if (distance >= nearest) continue;
            nearest = distance;
            center = enemy.transform.position;
        }
        return nearest < float.PositiveInfinity;
    }
    private IEnumerator CloudRoutine(Vector3 center, TowerPathAbilitySettings a)
    {
        bool detectsCamo = Tower.CombatStats.canHitCamo;
        float elapsed = 0f;
        while (elapsed < a.duration)
        {
            foreach (EnemyStats enemy in EnemyStats.Active.ToArray())
                if (enemy != null && enemy.CanBeDetected(detectsCamo) && FlatDistance(center, enemy.transform.position) <= a.radius + enemy.BodyRadius)
                { enemy.ApplyDamageVulnerability(a.damageTakenMultiplier, a.pulseInterval * 1.5f); enemy.ApplySlow(a.slowMultiplier, a.slowDuration); enemy.ApplyDamageOverTime(a.dotDamagePerTick, a.pulseInterval * 2f, a.dotTickInterval); }
            yield return new WaitForSeconds(Mathf.Max(0.1f, a.pulseInterval)); elapsed += Mathf.Max(0.1f, a.pulseInterval);
        }
    }
    private void CoinBurst(TowerPathAbilitySettings a)
    {
        FarmIncome farm = GetComponent<FarmIncome>();
        if (farm == null) return;
        farm.DropBonusCoins(a.coinCount, a.coinValue);
        if (a.coinRainCount > 0 && a.coinRainDuration > 0f) StartCoroutine(CoinRainRoutine(farm, a));
    }
    private IEnumerator CoinRainRoutine(FarmIncome farm, TowerPathAbilitySettings a)
    {
        float elapsed = 0f;
        while (elapsed < a.coinRainDuration)
        { yield return new WaitForSeconds(Mathf.Max(0.1f, a.coinRainInterval)); elapsed += Mathf.Max(0.1f, a.coinRainInterval); if (farm != null) farm.DropBonusCoins(a.coinRainCount, a.coinValue); }
    }
    private static float FlatDistance(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x*x + z*z); }
}
