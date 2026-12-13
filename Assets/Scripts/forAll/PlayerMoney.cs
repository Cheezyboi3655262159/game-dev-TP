using System;
using UnityEngine;

/// <summary>
/// The player's money. Put this on ONE object in the scene (for example an empty object called "GameManager").
/// Farm towers add to it; later your shop and upgrade buttons can spend from it.
/// </summary>
public class PlayerMoney : MonoBehaviour
{
    /// <summary>The one PlayerMoney in the scene.</summary>
    public static PlayerMoney Instance { get; private set; }

    [Tooltip("Money the player starts with.")]
    [SerializeField, Min(0)] private int startingMoney = 650;

    [Tooltip("Read-only: the current amount (shown here so you can watch it while testing).")]
    [SerializeField] private int money;

    public int Money => money;

    /// <summary>Fired whenever the amount changes. Hook your UI text to this. Passes the new total.</summary>
    public event Action<int> OnMoneyChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[PlayerMoney] There is more than one PlayerMoney in the scene. Only one is needed.", this);
            Destroy(this);
            return;
        }

        Instance = this;
        money = startingMoney;
    }

    private void Start()
    {
        // Lets UI that subscribed in Awake show the starting amount.
        OnMoneyChanged?.Invoke(money);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool CanAfford(int cost)
    {
        return money >= cost;
    }

    /// <summary>Adds money (ignored if the amount is 0 or less).</summary>
    public void Add(int amount)
    {
        if (amount <= 0)
            return;

        money += amount;
        OnMoneyChanged?.Invoke(money);
    }

    /// <summary>Takes the money and returns true if the player can afford it; otherwise changes nothing and returns false.</summary>
    public bool TrySpend(int cost)
    {
        if (cost < 0 || money < cost)
            return false;

        money -= cost;
        OnMoneyChanged?.Invoke(money);
        return true;
    }
}