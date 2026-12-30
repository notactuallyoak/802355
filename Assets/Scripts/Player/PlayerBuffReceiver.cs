using System;
using UnityEngine;

public class PlayerBuffReceiver : MonoBehaviour
{
    public static event Action OnDashResetRequested;
    public static event Action<float> OnHealRequested;
    public static event Action OnChestOpened;
    public static event Action<int> OnExpChanged;
    public static event Action<int> OnCreditsChanged;

    [Header("Buff Visuals")]
    [SerializeField] private SpriteRenderer playerSprite;
    [SerializeField] private Color invincibleColor = new Color(0.25f, 0.75f, 1f, 1f); // Blue
    [SerializeField] private Color overdriveColor = new Color(1f, 0.9f, 0.2f, 1f);   // Yellow
    [SerializeField] private float warnTime = 1.2f;       // Blink when remaining time < warnTime
    [SerializeField] private float blinkSpeed = 14f;
    [SerializeField] private float dualSwapSpeed = 8f;    // Alternates blue/yellow if both are active

    public bool IsInvincible => invincibleTimer > 0f;
    public bool IsOverdriveActive => overdriveTimer > 0f;
    public float FireRateMultiplier => overdriveTimer > 0f ? activeFireRateMultiplier : 1f;

    public int TotalExp { get; private set; }
    public int TotalCredits { get; private set; }

    private Color baseColor;
    private float invincibleTimer;
    private float overdriveTimer;
    private float activeFireRateMultiplier = 1f;
    private bool wasTinted;

    private void Awake()
    {
        if (playerSprite == null)
            playerSprite = GetComponent<SpriteRenderer>();

        if (playerSprite != null)
            baseColor = playerSprite.color;
    }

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

        if (playerSprite != null && wasTinted)
        {
            playerSprite.color = baseColor;
            wasTinted = false;
        }
    }

    private void UpdateCoinUI(int totalCredits)
    {
        // e.g. creditText.text = totalCredits.ToString();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (invincibleTimer > 0f) invincibleTimer -= dt;
        if (overdriveTimer > 0f)
        {
            overdriveTimer -= dt;
            if (overdriveTimer <= 0f)
                activeFireRateMultiplier = 1f;
        }

        UpdateBuffVisuals();
    }

    private void UpdateBuffVisuals()
    {
        if (playerSprite == null) return;

        bool hasInv = invincibleTimer > 0f;
        bool hasOvd = overdriveTimer > 0f;

        if (!hasInv && !hasOvd)
        {
            if (wasTinted)
            {
                playerSprite.color = baseColor;
                wasTinted = false;
            }
            return;
        }

        wasTinted = true;
        Color targetColor;
        float relevantTimer;

        if (hasInv && hasOvd)
        {
            bool showInv = Mathf.Sin(Time.time * dualSwapSpeed) >= 0f;
            targetColor = showInv ? invincibleColor : overdriveColor;
            relevantTimer = showInv ? invincibleTimer : overdriveTimer;
        }
        else if (hasInv)
        {
            targetColor = invincibleColor;
            relevantTimer = invincibleTimer;
        }
        else
        {
            targetColor = overdriveColor;
            relevantTimer = overdriveTimer;
        }

        if (relevantTimer <= warnTime)
        {
            bool flashOn = Mathf.Sin(Time.time * blinkSpeed) >= 0f;
            playerSprite.color = flashOn ? targetColor : baseColor;
        }
        else
        {
            playerSprite.color = targetColor;
        }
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