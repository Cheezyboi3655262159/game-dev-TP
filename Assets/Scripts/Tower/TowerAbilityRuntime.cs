using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Tower))]
public class TowerAbilityRuntime : MonoBehaviour
{
    private Tower tower;
    private readonly float[] cooldowns = new float[2];
    public Tower Tower => tower != null ? tower : (tower = GetComponent<Tower>());

    private void Awake() { tower = GetComponent<Tower>(); }
    private void Update() { for (int i = 0; i < cooldowns.Length; i++) cooldowns[i] = Mathf.Max(0f, cooldowns[i] - Time.deltaTime); }

    public TowerPathAbilitySettings GetAbility(int pathIndex)
    {
        TowerPath path = Tower.GetPath(pathIndex);
        return path != null ? path.GetAbilityForTiersBought(Tower.GetTiersBought(pathIndex)) : null;
    }
    public float GetCooldown(int pathIndex) => pathIndex >= 0 && pathIndex < cooldowns.Length ? cooldowns[pathIndex] : 0f;
    public bool CanUse(int pathIndex) => GetAbility(pathIndex) != null && GetCooldown(pathIndex) <= 0f;

    public bool Use(int pathIndex, Vector3 targetPosition)
    {
        TowerPathAbilitySettings a = GetAbility(pathIndex);
        if (a == null || !CanUse(pathIndex)) return false;
        switch (a.abilityType)
        {
            case TowerPathAbilityType.LionRally: LionRally(a); break;
            case TowerPathAbilityType.GorillaGroundSlam: GroundSlam(a); break;
            case TowerPathAbilityType.EagleAirstrike: Airstrike(a, targetPosition); break;
            case TowerPathAbilityType.SnakePoisonCloud: PoisonCloud(a); break;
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

    private void LionRally(TowerPathAbilitySettings a)
    {
        foreach (Tower ally in FindObjectsByType<Tower>(FindObjectsSortMode.None))
            if (ally != null && ally.isActiveAndEnabled && FlatDistance(Tower.transform.position, ally.transform.position) <= a.radius)
                ally.ApplyTemporaryCombatBuff(a.duration, a.damageMultiplier, a.pierceBonus, a.attackSpeedMultiplier);
    }
    private void GroundSlam(TowerPathAbilitySettings a)
    {
        foreach (EnemyStats enemy in EnemyStats.Active.ToArray())
            if (enemy != null && FlatDistance(Tower.transform.position, enemy.transform.position) <= a.radius + enemy.BodyRadius)
            { enemy.TakeDamage(a.damage); if (!enemy.IsDead) enemy.ApplyStun(a.stunDuration); }
    }
    private void Airstrike(TowerPathAbilitySettings a, Vector3 point)
    {
        foreach (EnemyStats enemy in EnemyStats.Active.ToArray())
            if (enemy != null && FlatDistance(point, enemy.transform.position) <= a.radius + enemy.BodyRadius) enemy.TakeDamage(a.damage);
    }
    private void PoisonCloud(TowerPathAbilitySettings a)
    {
        EnemyStats nearest = null; float nearestDistance = float.PositiveInfinity;
        foreach (EnemyStats enemy in EnemyStats.Active)
        { if (enemy == null) continue; float d = FlatDistance(Tower.transform.position, enemy.transform.position); if (d < nearestDistance) { nearest = enemy; nearestDistance = d; } }
        if (nearest != null) StartCoroutine(CloudRoutine(nearest.transform.position, a));
    }
    private IEnumerator CloudRoutine(Vector3 center, TowerPathAbilitySettings a)
    {
        float elapsed = 0f;
        while (elapsed < a.duration)
        {
            foreach (EnemyStats enemy in EnemyStats.Active.ToArray())
                if (enemy != null && FlatDistance(center, enemy.transform.position) <= a.radius + enemy.BodyRadius)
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
