using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(EnemyStats))]
public sealed class EnemyTraits : MonoBehaviour
{
    private enum Ability { None, DisruptTower, RallyEnemies }
    private enum MafiaBuffRole { Normal, Runner, Brute }
    [SerializeField] private MafiaBuffRole mafiaBuffRole;

    [SerializeField] private Sprite sprite;
    [SerializeField] private Texture2D walkSheet;
    [Tooltip("Walk poses in playback order. Each entry is x, y, width, and height in sheet pixels.")]
    [SerializeField] private Vector4[] walkFrameRects;
    [SerializeField, Min(0)] private int walkFrameCount;
    [SerializeField] private int idleFrameIndex = -1;
    [SerializeField] private int attackFrameIndex = -1;
    [SerializeField, Min(0.1f)] private float spriteSize = 1.6f;
    [Tooltip("Fraction of the idle sprite below its feet.")]
    [SerializeField, Range(0f, 1f)] private float restFootInset = 0.008f;
    [SerializeField] private Ability ability;
    [Tooltip("Support buff radius. Disruptor nets can target any tower in the level.")]
    [SerializeField, Min(0f)] private float abilityRadius = 4f;
    [SerializeField, Min(0.1f)] private float interval = 5f;
    [SerializeField, Min(0.1f)] private float duration = 2f;
    [SerializeField, Min(1f)] private float allySpeedMultiplier = 1.25f;
    [SerializeField, Range(0.1f, 1f)] private float allyDamageTaken = 0.75f;
    [SerializeField, Min(0.1f)] private float runSpeedThreshold = 0.62f;

    private const float DisruptWindup = 0.28f;
    private const float CastFollowThrough = 0.32f;
    private const float SheetFootInset = 0.008f;
    private const float CamoCloakDuration = 5f;
    private const int MaxEmpoweredRallyTargets = 2;
    private readonly List<EnemyStats> empoweredRallyTargets = new(MaxEmpoweredRallyTargets);
    private static readonly Color DisruptColor = new Color(0.78f, 0.29f, 1f);
    private static readonly Color RallyColor = new Color(0.48f, 1f, 0.56f);
    private static readonly Dictionary<Texture2D, Sprite[]> WalkFramesBySheet = new();

    private EnemyStats stats;
    private EnemyMiniBoss miniBoss;
    private MafiaBoss mafiaBoss;
    private BillionaireAbilities billionaire;
    private SpriteRenderer visual;
    private Vector3 priorPosition;
    private float nextPulse;
    private float restScale;
    private float walkScale;
    private Sprite[] walkFrames;
    private float stepPhase;
    private bool faceLeft;
    private float castHitTime = float.NegativeInfinity;
    private Tower pendingTower;
    private Tower thrownNetTarget;

    public Sprite RestingSprite => sprite;
    public bool UsesMafiaCharge => billionaire != null;
    public bool IsCamo => stats.IsCamo;
    public float GetMafiaBuffDuration(float normalDuration) => IsCamo ? CamoCloakDuration : normalDuration;
    public float FootAlignmentLift => sprite == null ? 0f :
        -FootY(sprite, HasFrame(idleFrameIndex) ? SheetFootInset : restFootInset) * restScale;

    private void Awake()
    {
        stats = GetComponent<EnemyStats>();
        miniBoss = GetComponent<EnemyMiniBoss>();
        mafiaBoss = GetComponent<MafiaBoss>();
        billionaire = GetComponent<BillionaireAbilities>();
        LoadWalkFrames();
        bool idleFromSheet = HasFrame(idleFrameIndex);
        if (idleFromSheet) sprite = walkFrames[idleFrameIndex];
        if (sprite == null) return;

        GameObject art = new GameObject("Poacher Sprite");
        art.transform.SetParent(transform, false);
        visual = art.AddComponent<SpriteRenderer>();
        visual.sprite = sprite;
        visual.sortingOrder = 2;
        Vector3 size = sprite.bounds.size;
        restScale = idleFromSheet ? walkScale : spriteSize / Mathf.Max(size.x, size.y);
        art.transform.localScale = Vector3.one * restScale;
        if (TryGetComponent(out MeshRenderer placeholder)) placeholder.enabled = false;
    }

    private void LoadWalkFrames()
    {
        if (walkSheet == null || walkFrameRects == null || walkFrameRects.Length < 2) return;

        if (!WalkFramesBySheet.TryGetValue(walkSheet, out walkFrames))
        {
            float tallest = 0f;
            foreach (Vector4 cell in walkFrameRects)
            {
                if (cell.x < 0f || cell.y < 0f || cell.z <= 0f || cell.w <= 0f ||
                    cell.x + cell.z > walkSheet.width || cell.y + cell.w > walkSheet.height)
                {
                    Debug.LogWarning($"Walk frame is outside sprite sheet '{walkSheet.name}'.", this);
                    return;
                }

                tallest = Mathf.Max(tallest, cell.w);
            }

            walkFrames = new Sprite[walkFrameRects.Length];
            for (int i = 0; i < walkFrames.Length; i++)
            {
                Vector4 cell = walkFrameRects[i];
                Rect rect = new Rect(cell.x, cell.y, cell.z, cell.w);
                float pivotY = Mathf.Clamp01(tallest * 0.5f / cell.w);
                walkFrames[i] = Sprite.Create(walkSheet, rect, new Vector2(0.5f, pivotY), 100f, 0, SpriteMeshType.FullRect);
            }
            WalkFramesBySheet.Add(walkSheet, walkFrames);
        }

        float largest = 0f;
        foreach (Sprite frame in walkFrames)
        {
            Vector3 size = frame.bounds.size;
            largest = Mathf.Max(largest, Mathf.Max(size.x, size.y));
        }
        walkScale = spriteSize / largest;
    }

    private bool HasFrame(int index) => walkFrames != null && index >= 0 && index < walkFrames.Length;

    private void OnEnable()
    {
        priorPosition = transform.position;
        nextPulse = Time.time + 0.6f;
        pendingTower = null;
        thrownNetTarget = null;
        stepPhase = 0f;
        castHitTime = float.NegativeInfinity;
    }

    private void Update()
    {
        if (ability == Ability.None || stats.IsDead || !EnemyStats.Active.Contains(stats) ||
            Time.deltaTime <= 0f) return;

        if (ability == Ability.DisruptTower)
        {
            UpdateDisruption();
            return;
        }

        if (Time.time < nextPulse) return;
        bool rallied = RallyNearbyEnemies();
        nextPulse = Time.time + (rallied ? interval : 0.3f);
        if (!rallied) return;

        castHitTime = Time.time;
        TowerCombatEffects.EnemyRally(transform.position, CurrentRallyRadius);
    }

    private void UpdateDisruption()
    {
        if (pendingTower != null)
        {
            if (Time.time < castHitTime) return;

            Tower target = pendingTower;
            pendingTower = null;
            if (!target.CanReceiveNet)
                target = FindRandomTower();

            Vector3 start = visual != null ? visual.transform.position : transform.position;
            if (TowerNetVisual.TryThrow(start, target, duration, stats.HasMafiaBuff))
            {
                thrownNetTarget = target;
                nextPulse = Time.time + interval;
                return;
            }

            nextPulse = Time.time + 0.3f;
        }

        if (Time.time < nextPulse) return;
        pendingTower = FindRandomTower();
        if (pendingTower == null)
        {
            nextPulse = Time.time + 0.3f;
            return;
        }

        thrownNetTarget = null;
        castHitTime = Time.time + DisruptWindup;
        nextPulse = castHitTime + 0.3f;
    }

    private Tower FindRandomTower()
    {
        Tower chosen = null;
        int eligible = 0;
        foreach (Tower tower in FindObjectsByType<Tower>(FindObjectsSortMode.None))
        {
            if (!tower.CanReceiveNet || tower.gameObject.scene != gameObject.scene) continue;

            eligible++;
            if (Random.Range(0, eligible) == 0)
                chosen = tower;
        }
        return chosen;
    }

    public string ApplyMafiaBuff(float seconds)
    {
        if (billionaire != null)
        {
            return billionaire.TryChargeFromMafia() ? "The Billionaire's next attack is empowered" : null;
        }

        if (IsCamo)
            return stats.TryApplyMafiaCloak(seconds) ? "Camo poacher vanished and sped up" : null;

        if (ability != Ability.None)
        {
            stats.ApplyMafiaBuff(seconds);
            return ability == Ability.DisruptTower
                ? "Disruptor buffed  |  Nets draw allied tower fire"
                : "Buffer buffed  |  Double boost and +50% range";
        }

        switch (mafiaBuffRole)
        {
            case MafiaBuffRole.Runner:
                stats.ApplyMafiaBuff(seconds, movement: 2f);
                return "Fast enemy buffed  |  Double movement speed";
            case MafiaBuffRole.Brute:
                stats.ApplyMafiaBuff(seconds, damageTaken: 0.75f);
                return "Slow enemy buffed  |  25% less damage taken";
            default:
                stats.ApplyMafiaBuff(seconds, statsMultiplier: 1.5f, movement: 1.5f);
                return "Normal enemy buffed  |  +50% to stats";
        }
    }

    private float CurrentRallyRadius => abilityRadius * (stats.HasMafiaBuff ? 1.5f : 1f);

    private bool RallyEmpoweredEnemies(float radiusSquared)
    {
        empoweredRallyTargets.RemoveAll(enemy => enemy == null || enemy.IsDead || !enemy.HasEmpoweredSupport);
        bool rallied = false;
        while (empoweredRallyTargets.Count < MaxEmpoweredRallyTargets)
        {
            EnemyStats closest = null;
            float closestDistance = radiusSquared;
            foreach (EnemyStats enemy in EnemyStats.Active)
            {
                if (enemy == null || enemy == stats || enemy.IsDead || enemy.HasMafiaBuff ||
                    enemy.HasEmpoweredSupport || enemy.gameObject.scene != gameObject.scene ||
                    enemy.TryGetComponent<EnemyMiniBoss>(out _))
                    continue;

                float distance = GroundDistanceSquared(transform.position, enemy.transform.position);
                if (distance <= closestDistance)
                {
                    closest = enemy;
                    closestDistance = distance;
                }
            }

            if (closest == null)
                break;

            closest.ApplyEmpoweredSupport(duration, 1f + (allySpeedMultiplier - 1f) * 2f,
                Mathf.Max(0.1f, 1f - (1f - allyDamageTaken) * 2f));
            empoweredRallyTargets.Add(closest);
            rallied = true;
        }
        return rallied;
    }

    private bool RallyNearbyEnemies()
    {
        bool rallied = false;
        float radius = CurrentRallyRadius;
        float radiusSquared = radius * radius;
        if (stats.HasMafiaBuff)
            return RallyEmpoweredEnemies(radiusSquared);

        foreach (EnemyStats enemy in EnemyStats.Active)
        {
            if (enemy == null || enemy == stats || enemy.IsDead ||
                GroundDistanceSquared(transform.position, enemy.transform.position) > radiusSquared) continue;

            enemy.ApplySupportBuff(duration, allySpeedMultiplier, allyDamageTaken);
            rallied = true;
        }
        return rallied;
    }

    private void LateUpdate()
    {
        if (visual == null) return;
        visual.enabled = !stats.IsFullyCloaked;
        if (!visual.enabled || Time.deltaTime <= 0f)
        {
            priorPosition = transform.position;
            return;
        }
        Camera camera = Camera.main;
        if (camera == null) return;

        Transform view = camera.transform;
        Vector3 movement = transform.position - priorPosition;
        priorPosition = transform.position;
        Tower aim = pendingTower != null ? pendingTower : thrownNetTarget;
        float castAge = Time.time - castHitTime;
        bool casting = castAge >= -DisruptWindup && castAge < CastFollowThrough;
        Vector3 facing = casting && aim != null ? aim.transform.position - transform.position : movement;
        float sideways = Vector3.Dot(facing, view.right);
        if (Mathf.Abs(sideways) > 0.0001f) faceLeft = sideways < 0f;

        float speed = stats.CurrentMoveSpeed;
        bool moving = speed > 0f && movement.sqrMagnitude > 0.0000001f;
        bool running = moving && speed >= runSpeedThreshold;
        float gaitRate = running ? 2.9f : miniBoss != null ? 1.05f : 1.65f;
        if (moving)
            stepPhase = Mathf.Repeat(stepPhase + Time.deltaTime * gaitRate, 1f);
        float direction = faceLeft ? -1f : 1f;
        float step = moving ? Mathf.Sin(stepPhase * Mathf.PI * 2f) : 0f;
        float bob = Mathf.Abs(step) * (running ? 0.14f : 0.055f);
        float windup = casting && castAge < 0f ? Mathf.InverseLerp(-DisruptWindup, 0f, castAge) : 0f;
        float release = casting && castAge >= 0f ? 1f - castAge / CastFollowThrough : 0f;
        float lean = direction * (step * (running ? 5f : 3f) - (running ? 13f : 0f) + 10f * windup - 16f * release);
        bool useWalkFrames = moving && !casting && walkFrames != null;
        bool useAttackPose = miniBoss != null && miniBoss.ShowAttackPose && HasFrame(attackFrameIndex);
        int frameCount = useWalkFrames
            ? (walkFrameCount > 0 ? Mathf.Min(walkFrameCount, walkFrames.Length) : walkFrames.Length)
            : 0;
        int frame = useWalkFrames ? Mathf.Min((int)(stepPhase * frameCount), frameCount - 1) : 0;
        Sprite mafiaPose = mafiaBoss != null ? mafiaBoss.CastPose : null;
        visual.sprite = mafiaPose != null ? mafiaPose :
            useAttackPose ? walkFrames[attackFrameIndex] : useWalkFrames ? walkFrames[frame] : sprite;
        bool fromSheet = useWalkFrames || useAttackPose;
        float scale = fromSheet ? walkScale : restScale;
        if (useWalkFrames) bob *= 0.35f;

        Transform art = visual.transform;
        art.rotation = view.rotation * Quaternion.Euler(0f, 0f, lean);
        art.localScale = new Vector3(
            direction * scale * (1f + 0.09f * windup),
            scale * (1f - 0.12f * windup + 0.08f * release + bob / spriteSize), scale);

        float footInset = fromSheet || HasFrame(idleFrameIndex) ? SheetFootInset : restFootInset;
        Vector3 feet = art.TransformVector(Vector3.up * FootY(visual.sprite, footInset));
        float landingHeight = mafiaBoss != null ? mafiaBoss.VisualHeight : 0f;
        art.position = transform.position - feet - view.forward * 0.15f + view.up * landingHeight;

        Color tint = stats.HasMafiaBuff ? new Color(1f, 0.81f, 0.52f) :
            stats.HasSupportBuff ? new Color(0.77f, 1f, 0.78f) : Color.white;
        tint = Color.Lerp(tint, ability == Ability.DisruptTower ? DisruptColor : RallyColor, (windup + release) * 0.65f);
        if (stats.IsCamo)
            tint.a = 0.76f;
        visual.color = tint;
    }

    private static float FootY(Sprite frame, float inset)
    {
        Bounds bounds = frame.bounds;
        return bounds.min.y + bounds.size.y * inset;
    }

    private static float GroundDistanceSquared(Vector3 first, Vector3 second)
    {
        float x = first.x - second.x;
        float z = first.z - second.z;
        return x * x + z * z;
    }
}
