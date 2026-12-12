using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Makes a tower earn money. Every 'Income Interval' seconds it produces 'Income Per Payout'.
/// Both numbers come from the Tower's CurrentStats, so upgrades (more money, faster payouts) work automatically.
///
/// Two ways to get paid:
///  - Drop Currency ON:  the farm drops a currency pickup that the player collects by moving the cursor near it.
///  - Drop Currency OFF: the money goes straight into PlayerMoney.
///
/// A farm tower is just a Tower with this component and NO attack component. Needs a PlayerMoney in the scene.
/// </summary>
[RequireComponent(typeof(Tower))]
public class FarmIncome : MonoBehaviour
{
    [Header("Payout")]
    [Tooltip("If ticked, each payout drops a currency pickup that the player collects with the cursor. " +
             "If unticked, the money is added to the player straight away.")]
    [SerializeField] private bool dropCurrency = true;

    [Tooltip("The prefab to drop (a coin, a sphere...). Required when 'Drop Currency' is ticked. " +
             "The CurrencyPickup component is added to it automatically if it doesn't have one.")]
    [SerializeField] private GameObject pickupPrefab;

    [Tooltip("How many coins pop out for each payout. The payout value is split between them.")]
    [SerializeField, Min(1)] private int pickupsPerPayout = 3;

    [Tooltip("Where the pickup comes out. Leave empty to use this farm's position.")]
    [SerializeField] private Transform dropPoint;

    [Tooltip("Closest a pickup can land to the farm. Keeps pickups from landing right on top of it.")]
    [SerializeField, Min(0f)] private float minScatterDistance = 0.8f;

    [Tooltip("Furthest a pickup can land from the farm. Each pickup pops out in a random direction " +
             "and lands somewhere between the min and max distance.")]
    [SerializeField, Min(0f)] private float maxScatterDistance = 1.8f;

    [Tooltip("Height (relative to the farm's position) where pickups land. 0 = same height as the farm's pivot, " +
             "so use a negative value if your farm's pivot is above the ground.")]
    [SerializeField] private float landHeightOffset = 0f;

    [Header("Events")]
    [Tooltip("Invoked after each payout, with the amount. Hook a sound or an effect here.")]
    [SerializeField] private UnityEvent<int> onPayout;

    [Header("Debug")]
    [Tooltip("Writes a line to the Console for each payout.")]
    [SerializeField] private bool logPayouts = false;

    private Tower tower;
    private TowerSpriteAnimation spriteAnimation;
    private float timer;
    private bool warnedMissingMoney;
    private bool warnedMissingPrefab;
    private bool warnedNoIncome;

    private void Awake()
    {
        tower = GetComponent<Tower>();
        spriteAnimation = GetComponent<TowerSpriteAnimation>();

        if (dropPoint == null)
            dropPoint = transform;

        if (dropCurrency && pickupPrefab == null)
            Debug.LogWarning($"[FarmIncome] '{name}': 'Drop Currency' is ticked but 'Pickup Prefab' is empty - " +
                             "nothing will drop.", this);
    }

    private void Update()
    {
        if (tower.IsDisrupted) return;

        TowerStats stats = tower.CurrentStats;

        // A tower with no income set (or upgraded down to none) earns nothing.
        if (stats.incomePerPayout <= 0)
        {
            if (!warnedNoIncome)
            {
                warnedNoIncome = true;
                Debug.LogWarning($"[FarmIncome] '{name}': Income Per Payout is 0, so this farm earns nothing. " +
                                 "Set it on the Tower component under Base Stats > Economy.", this);
            }
            return;
        }

        timer += Time.deltaTime;

        float interval = stats.IncomeIntervalSafe;
        if (timer < interval)
            return;

        timer -= interval;
        Pay(stats.incomePerPayout);
    }

    private void Pay(int amount)
    {
        spriteAnimation?.PlayAction(0.5f);
        if (dropCurrency && pickupPrefab != null)
        {
            DropPickup(amount);
        }
        else
        {
            if (dropCurrency && !warnedMissingPrefab)
            {
                warnedMissingPrefab = true;
                Debug.LogWarning($"[FarmIncome] '{name}': 'Drop Currency' is ticked but no Pickup Prefab is assigned - " +
                                 "paying straight into the player's money instead.", this);
            }

            PayDirectly(amount);
        }

        if (logPayouts)
            Debug.Log($"[FarmIncome] '{name}': produced {amount}.", this);

        onPayout?.Invoke(amount);
    }

    public void DropBonusCoins(int count, int valuePerCoin)
    {
        if (count <= 0) return;
        spriteAnimation?.PlayAction(0.5f);
        if (!dropCurrency || pickupPrefab == null)
        {
            PayDirectly(count * valuePerCoin);
            return;
        }
        Vector3 start = dropPoint != null ? dropPoint.position : transform.position;
        float firstAngle = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < count; i++)
        {
            float angle = firstAngle + i * (Mathf.PI * 2f / count);
            float distance = Random.Range(minScatterDistance, Mathf.Max(minScatterDistance, maxScatterDistance));
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            Vector3 land = new Vector3(start.x + offset.x, start.y + landHeightOffset, start.z + offset.y);
            SpawnPickup(start, land, valuePerCoin);
        }
    }
    private void DropPickup(int amount)
    {
        Vector3 start = dropPoint.position;
        int count = Mathf.Max(1, Mathf.Min(pickupsPerPayout, amount));
        int baseValue = amount / count;
        int remainder = amount % count;
        float firstAngle = Random.Range(0f, Mathf.PI * 2f);

        for (int i = 0; i < count; i++)
        {
            // Fan the coins out in different directions, with a fresh orientation on each payout.
            float angle = firstAngle + i * (Mathf.PI * 2f / count);
            float distance = Random.Range(minScatterDistance, Mathf.Max(minScatterDistance, maxScatterDistance));
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            Vector3 land = new Vector3(start.x + offset.x, start.y + landHeightOffset, start.z + offset.y);

            SpawnPickup(start, land, baseValue + (i < remainder ? 1 : 0));
        }
    }

    private void SpawnPickup(Vector3 start, Vector3 land, int value)
    {
        GameObject instance = Instantiate(pickupPrefab, start, Quaternion.identity);
        if (instance.TryGetComponent(out TowerSpriteAnimation pickupVisual))
            pickupVisual.SetCoinPath(tower);

        CurrencyPickup pickup = instance.GetComponent<CurrencyPickup>();
        if (pickup == null)
            pickup = instance.AddComponent<CurrencyPickup>();

        pickup.Initialize(value, land);
    }

    private void PayDirectly(int amount)
    {
        if (PlayerMoney.Instance == null)
        {
            if (!warnedMissingMoney)
            {
                warnedMissingMoney = true;
                Debug.LogWarning($"[FarmIncome] '{name}': no PlayerMoney in the scene - nothing to pay into.", this);
            }
            return;
        }

        PlayerMoney.Instance.Add(amount);
    }
}
