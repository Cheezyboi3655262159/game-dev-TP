using UnityEngine;

[RequireComponent(typeof(EnemyStats), typeof(EnemyMiniBoss))]
public sealed class MafiaBoss : MonoBehaviour
{
    [SerializeField, Min(0f)] private float distanceFromEntrance = 4f;
    [SerializeField, Min(0.1f)] private float dropDuration = 1.4f;
    [SerializeField, Min(0f)] private float dropHeight = 16f;
    [SerializeField, Min(0.1f)] private float reinforcementCooldown = 9f;
    [SerializeField, Min(0.1f)] private float buffCooldown = 12f;
    [SerializeField, Min(0.1f)] private float buffDuration = 25f;
    [SerializeField, Min(1)] private int maxBuffedEnemies = 2;
    [SerializeField] private Sprite buffPose;
    [SerializeField] private Sprite summonPose;
    [SerializeField, Min(0.1f)] private float poseDuration = 1.3f;
    [SerializeField] private GameObject[] reinforcementPrefabs;
    [Tooltip("Called once per Mafia fight, including while the wave Billionaire is alive.")]
    [SerializeField] private GameObject billionairePrefab;

    private EnemyWaveSpawner spawner;
    private EnemyMiniBoss bossHud;
    private Sprite castPose;
    private float poseEndsAt;
    private float landedAt;
    private float nextReinforcement;
    private float nextBuff;
    private bool landed;
    private bool billionaireSummoned;
    private bool lastBuffWasBillionaire;
    private int vulnerableFromWave;
    private bool announceProtectionEnd;

    public float DistanceFromEntrance => distanceFromEntrance;
    public bool IsLanding => !landed;
    public bool IsDamageProtected => IsLanding || (spawner != null && spawner.CurrentWave < vulnerableFromWave);
    public Sprite CastPose => Time.time < poseEndsAt ? castPose : null;
    public float VisualHeight => landed ? 0f : dropHeight *
        (1f - Mathf.Pow(Mathf.InverseLerp(landedAt - dropDuration, landedAt, Time.time), 2f));

    public void SetSpawner(EnemyWaveSpawner source, int firstVulnerableWave)
    {
        spawner = source;
        vulnerableFromWave = firstVulnerableWave;
        announceProtectionEnd = firstVulnerableWave > source.CurrentWave;
    }

    private void Awake()
    {
        bossHud = GetComponent<EnemyMiniBoss>();
    }

    private void OnEnable()
    {
        landed = false;
        poseEndsAt = 0f;
        landedAt = Time.time + dropDuration;
        nextReinforcement = landedAt + 0.8f;
        nextBuff = landedAt + 3f;
    }

    private void Update()
    {
        if (!landed && Time.time >= landedAt)
        {
            landed = true;
            TowerCombatEffects.EnemyRally(transform.position, 2.5f);
        }

        if (!landed || spawner == null || Time.deltaTime <= 0f)
            return;

        if (announceProtectionEnd && !IsDamageProtected)
        {
            announceProtectionEnd = false;
            bossHud.ShowAnnouncement("The Mafia Boss can now take damage", 4f);
            return;
        }

        if (Time.time < poseEndsAt)
            return;

        if (Time.time >= nextReinforcement)
        {
            nextReinforcement = Time.time + reinforcementCooldown;
            SpawnReinforcements();
            return;
        }

        if (Time.time >= nextBuff)
            nextBuff = Time.time + (TryBuffEnemy() ? buffCooldown : 0.5f);
    }

    private void SpawnReinforcements()
    {
        bool summonedBoss = TrySummonBillionaire();
        if (summonedBoss)
        {
            ShowCastPose(summonPose);
            bossHud.ShowAnnouncement("The Mafia called in The Billionaire", 5f);
        }

        if (reinforcementPrefabs == null || reinforcementPrefabs.Length == 0)
            return;

        if (!summonedBoss)
            ShowCastPose(summonPose);
        int count = Random.Range(2, 6);
        for (int i = 0; i < count; i++)
        {
            GameObject prefab = reinforcementPrefabs[Random.Range(0, reinforcementPrefabs.Length)];
            if (prefab != null)
                spawner.SpawnEnemy(prefab);
        }
    }

    private bool TrySummonBillionaire()
    {
        if (billionaireSummoned || billionairePrefab == null)
            return false;

        billionaireSummoned = spawner.SpawnEnemy(billionairePrefab);
        return billionaireSummoned;
    }

    private bool TryBuffEnemy()
    {
        EnemyTraits chosen = null;
        EnemyTraits billionaire = null;
        int candidates = 0;
        int buffedEnemies = 0;
        foreach (EnemyStats enemy in EnemyStats.Active)
        {
            if (enemy == null || enemy.IsDead || enemy.gameObject.scene != gameObject.scene)
                continue;

            if (enemy.HasMafiaBuff)
            {
                if (++buffedEnemies >= maxBuffedEnemies)
                    return false;
                continue;
            }

            if (enemy.HasEmpoweredSupport || !enemy.TryGetComponent(out EnemyTraits traits))
                continue;

            if (traits.UsesMafiaCharge)
            {
                billionaire = traits;
                continue;
            }

            if (enemy.TryGetComponent<EnemyMiniBoss>(out _))
                continue;

            int weight = traits.IsCamo ? 3 : 1;
            candidates += weight;
            if (Random.Range(0, candidates) < weight)
                chosen = traits;
        }

        if (billionaire != null && (!lastBuffWasBillionaire || chosen == null))
            chosen = billionaire;

        if (chosen == null)
            return false;

        float duration = chosen.GetMafiaBuffDuration(buffDuration);
        string buff = chosen.ApplyMafiaBuff(duration);
        if (buff == null)
            return false;

        lastBuffWasBillionaire = chosen.UsesMafiaCharge;
        ShowCastPose(buffPose);
        bossHud.ShowAnnouncement(chosen.UsesMafiaCharge ? buff : $"{buff}  ({duration:0}s)", 5f);
        if (!chosen.IsCamo)
            TowerCombatEffects.EnemyRally(chosen.transform.position, 1.5f);
        return true;
    }

    private void ShowCastPose(Sprite pose)
    {
        castPose = pose;
        poseEndsAt = Time.time + poseDuration;
    }
}
