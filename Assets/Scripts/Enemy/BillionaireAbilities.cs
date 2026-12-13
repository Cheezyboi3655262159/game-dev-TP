using UnityEngine;

[RequireComponent(typeof(EnemyMiniBoss))]
public sealed class BillionaireAbilities : MonoBehaviour
{
    [SerializeField, Min(0)] private int cashStolen = 75;
    [SerializeField, Range(1, 100)] private int empoweredCashPercent = 20;
    [SerializeField, Min(0f)] private float cashCooldown = 18f;
    [SerializeField, Min(0.1f)] private float blockadeDuration = 30f;
    [SerializeField, Min(0f)] private float blockadeCooldown = 15f;
    [SerializeField, Min(0.5f)] private float blockadeRadius = 2.8f;
    [SerializeField, Min(1f)] private float empoweredBlockadeScale = 1.25f;
    [SerializeField] private Sprite bodyguardSprite;

    private EnemyMiniBoss boss;
    private JungleLevelMap map;
    private bool blockadeNext;
    private float nextCashAt;
    public bool HasMafiaCharge { get; private set; }
    public long TotalCashStolen { get; private set; }

    internal bool TryChargeFromMafia()
    {
        if (HasMafiaCharge)
            return false;

        HasMafiaCharge = true;
        return true;
    }

    private void Awake()
    {
        boss = GetComponent<EnemyMiniBoss>();
    }

    private void Start()
    {
        foreach (JungleLevelMap candidate in FindObjectsByType<JungleLevelMap>(FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene == gameObject.scene)
            {
                map = candidate;
                break;
            }
        }
    }

    public void UseNextAttack()
    {
        bool empowered = HasMafiaCharge;
        float radius = empowered ? blockadeRadius * empoweredBlockadeScale : blockadeRadius;
        if (blockadeNext && map != null && BillionaireBlockade.TryDeploy(map,
            radius, blockadeDuration, blockadeCooldown, bodyguardSprite, empowered))
        {
            blockadeNext = false;
            HasMafiaCharge = false;
            boss.ShowAnnouncement(empowered
                ? $"Two blockades. Covered towers sell in {blockadeDuration:0}s."
                : $"Bodyguards block tower placement for {blockadeDuration:0}s", 5f);
            return;
        }

        if (Time.time < nextCashAt)
            return;

        nextCashAt = Time.time + cashCooldown;
        blockadeNext = true;
        PlayerMoney wallet = PlayerMoney.Instance;
        if (wallet == null || wallet.gameObject.scene != gameObject.scene)
            return;

        int stolen = empowered
            ? (int)((wallet.Money * (long)empoweredCashPercent + 99) / 100)
            : Mathf.Min(cashStolen, wallet.Money);
        if (stolen <= 0 || !wallet.TrySpend(stolen))
            return;

        TotalCashStolen += stolen;
        HasMafiaCharge = false;
        boss.ShowAnnouncement(empowered
            ? $"The Billionaire stole {empoweredCashPercent}% of your cash (${stolen:N0})"
            : $"The Billionaire stole ${stolen:N0}", 5f);
    }
}
