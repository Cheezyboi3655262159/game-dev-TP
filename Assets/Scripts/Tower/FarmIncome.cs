using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Makes a tower earn money. Every 'Income Interval' seconds it pays 'Income Per Payout' to the player.
/// Both numbers come from the Tower's CurrentStats, so upgrades (more money, faster payouts) work automatically.
/// A farm tower is just a Tower with this component and NO attack component.
/// Needs a PlayerMoney in the scene.
/// </summary>
[RequireComponent(typeof(Tower))]
public class FarmIncome : MonoBehaviour
{
    [Header("Events")]
    [Tooltip("Invoked after each payout, with the amount paid. Hook a floating '+40' text, a sound or an effect here.")]
    [SerializeField] private UnityEvent<int> onPayout;

    [Header("Debug")]
    [Tooltip("Writes a line to the Console for each payout.")]
    [SerializeField] private bool logPayouts = false;

    private Tower tower;
    private float timer;
    private bool warnedMissingMoney;

    private void Awake()
    {
        tower = GetComponent<Tower>();
    }

    private void Update()
    {
        TowerStats stats = tower.CurrentStats;

        // A tower with no income set (or upgraded down to none) earns nothing.
        if (stats.incomePerPayout <= 0)
            return;

        timer += Time.deltaTime;

        float interval = stats.IncomeIntervalSafe;
        if (timer < interval)
            return;

        timer -= interval;
        Pay(stats.incomePerPayout);
    }

    private void Pay(int amount)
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

        if (logPayouts)
            Debug.Log($"[FarmIncome] '{name}': paid {amount}.", this);

        onPayout?.Invoke(amount);
    }
}