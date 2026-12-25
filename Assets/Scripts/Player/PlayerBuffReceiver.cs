using System;
using UnityEngine;

public class PlayerBuffReceiver : MonoBehaviour
{
    public static event Action OnDashResetRequested;
    public static event Action<float> OnHealRequested;
    public static event Action OnChestOpened;
    public static event Action<int> OnExpChanged;
    public static event Action<int> OnCreditsChanged;

    public bool IsInvincible => invincibleTimer > 0f;
    public bool IsOverdriveActive => overdriveTimer > 0f;
    public float FireRateMultiplier => overdriveTimer > 0f ? activeFireRateMultiplier : 1f;

    public int TotalExp { get; private set; }
    public int TotalCredits { get; private set; }

    private float invincibleTimer;
    private float overdriveTimer;
    private float activeFireRateMultiplier = 1f;

    private void OnEnable()
    {
        PickupItem.OnHealCollected += HandleHeal;
        PickupItem.OnInvincibleCollected += HandleInvincible;
        PickupItem.OnOverdriveCollected += HandleOverdrive;
        PickupItem.OnChestCollected += HandleChest;
        ExpGem.OnExpCollected += HandleExp;
        CreditPickup.OnCreditCollected += HandleCredit;
    }

    private void OnDisable()
    {
        PickupItem.OnHealCollected -= HandleHeal;
        PickupItem.OnInvincibleCollected -= HandleInvincible;
        PickupItem.OnOverdriveCollected -= HandleOverdrive;
        PickupItem.OnChestCollected -= HandleChest;
        ExpGem.OnExpCollected -= HandleExp;
        CreditPickup.OnCreditCollected -= HandleCredit;
    }

    private void UpdateCoinUI(int totalCredits)
    {
        // e.g. creditText.text = totalCredits.ToString();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (invincibleTimer > 0f) invincibleTimer -= dt;
        if (overdriveTimer > 0f) overdriveTimer -= dt;
    }

    private void HandleHeal(float amount)
    {
        OnHealRequested?.Invoke(amount);
    }

    private void HandleInvincible(float duration)
    {
        invincibleTimer = Mathf.Max(invincibleTimer, duration);
    }

    private void HandleOverdrive(float fireRateMultiplier, float duration)
    {
        activeFireRateMultiplier = Mathf.Max(activeFireRateMultiplier, fireRateMultiplier);
        overdriveTimer = Mathf.Max(overdriveTimer, duration);
        OnDashResetRequested?.Invoke();
    }

    private void HandleChest()
    {
        OnChestOpened?.Invoke();
    }

    private void HandleExp(int amount)
    {
        TotalExp += amount;
        OnExpChanged?.Invoke(TotalExp);
    }

    private void HandleCredit(int amount)
    {
        TotalCredits += amount;
        OnCreditsChanged?.Invoke(TotalCredits);
    }
}