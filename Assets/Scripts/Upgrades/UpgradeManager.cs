using System;
using System.Collections.Generic;
using UnityEngine;

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    // UI listens to these
    public static event Action<List<UpgradeData>> OnUpgradeChoicesReady;
    public static event Action OnUpgradeMenuClosed;

    // Add this event at the top of UpgradeManager
    public static event Action<List<UpgradeData>> OnChestRewardsGranted;

    // Hook your future Ordnance / Mobility / Defense scripts to these
    public static event Action<UpgradeId, int> OnUpgradeApplied; // (id, newLevel)

    [Header("References")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private ExperienceManager experienceManager;
    [SerializeField] private List<UpgradeData> allUpgrades = new List<UpgradeData>();

    [Header("Weighted Roll Settings")]
    [SerializeField] private int choicesPerLevelUp = 3;
    [Tooltip("Multiplies weight if the player already owns this upgrade")]
    [SerializeField] private float ownedWeightMultiplier = 2.5f;
    [Tooltip("Extra flat weight per current level already owned")]
    [SerializeField] private float bonusWeightPerOwnedLevel = 0.5f;

    [Header("Chest Settings")]
    [SerializeField] private int chestRewardCount = 3;

    private readonly Dictionary<UpgradeId, int> ownedLevels = new Dictionary<UpgradeId, int>();
    private int pendingPopups;
    private bool isShowingChoices;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (playerStats == null)
            playerStats = FindFirstObjectByType<PlayerStats>();
        if (experienceManager == null)
            experienceManager = FindFirstObjectByType<ExperienceManager>();
    }

    private void OnEnable()
    {
        ExperienceManager.OnLevelUp += HandleLevelUp;
        PlayerBuffReceiver.OnChestOpened += HandleChestOpened;
    }

    private void OnDisable()
    {
        ExperienceManager.OnLevelUp -= HandleLevelUp;
        PlayerBuffReceiver.OnChestOpened -= HandleChestOpened;
    }

    public int GetLevel(UpgradeId id)
    {
        return ownedLevels.TryGetValue(id, out int lvl) ? lvl : 0;
    }

    private void HandleLevelUp(int newLevel)
    {
        QueueUpgradePopup();
    }

    private void HandleChestOpened()
    {
        List<UpgradeData> rewards = RollChoices(chestRewardCount);
        if (rewards.Count == 0) return; // All upgrades already maxed

        // Immediately grant all rolled upgrades
        for (int i = 0; i < rewards.Count; i++)
        {
            UpgradeData data = rewards[i];
            int newLevel = GetLevel(data.id) + 1;
            ownedLevels[data.id] = newLevel;

            ApplyUpgradeEffect(data.id, newLevel);
            OnUpgradeApplied?.Invoke(data.id, newLevel);
        }

        isShowingChoices = true;
        Time.timeScale = 0f;
        OnChestRewardsGranted?.Invoke(rewards);
    }

    public void CloseChestMenu()
    {
        if (pendingPopups > 0)
        {
            ShowNextPopup();
        }
        else
        {
            CloseMenu();
        }
    }

    public void QueueUpgradePopup()
    {
        pendingPopups++;
        if (!isShowingChoices)
            ShowNextPopup();
    }

    private void ShowNextPopup()
    {
        List<UpgradeData> choices = RollChoices(choicesPerLevelUp);
        if (choices.Count == 0)
        {
            // All upgrades maxed out
            pendingPopups = 0;
            CloseMenu();
            return;
        }

        isShowingChoices = true;
        Time.timeScale = 0f;
        OnUpgradeChoicesReady?.Invoke(choices);
    }

    public void SelectUpgrade(UpgradeData data)
    {
        if (data == null) return;

        int newLevel = GetLevel(data.id) + 1;
        ownedLevels[data.id] = newLevel;

        ApplyUpgradeEffect(data.id, newLevel);
        OnUpgradeApplied?.Invoke(data.id, newLevel);

        pendingPopups = Mathf.Max(0, pendingPopups - 1);
        if (pendingPopups > 0)
        {
            ShowNextPopup();
        }
        else
        {
            CloseMenu();
        }
    }

    private void CloseMenu()
    {
        isShowingChoices = false;
        Time.timeScale = 1f;
        OnUpgradeMenuClosed?.Invoke();
    }

    private List<UpgradeData> RollChoices(int count)
    {
        List<UpgradeData> pool = new List<UpgradeData>();
        for (int i = 0; i < allUpgrades.Count; i++)
        {
            UpgradeData u = allUpgrades[i];
            if (u == null) continue;
            if (GetLevel(u.id) < u.maxLevel)
                pool.Add(u);
        }

        List<UpgradeData> result = new List<UpgradeData>(count);
        int picks = Mathf.Min(count, pool.Count);

        for (int p = 0; p < picks; p++)
        {
            float totalWeight = 0f;
            for (int i = 0; i < pool.Count; i++)
                totalWeight += GetWeight(pool[i]);

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            int pickedIndex = 0;

            for (int i = 0; i < pool.Count; i++)
            {
                cumulative += GetWeight(pool[i]);
                if (roll <= cumulative)
                {
                    pickedIndex = i;
                    break;
                }
            }

            result.Add(pool[pickedIndex]);
            pool.RemoveAt(pickedIndex);
        }

        return result;
    }

    private float GetWeight(UpgradeData data)
    {
        int lvl = GetLevel(data.id);
        float w = Mathf.Max(0.1f, data.baseWeight);
        if (lvl > 0)
        {
            w = w * ownedWeightMultiplier + (lvl * bonusWeightPerOwnedLevel);
        }
        return w;
    }

    private void ApplyUpgradeEffect(UpgradeId id, int newLevel)
    {
        if (playerStats == null) return;

        switch (id)
        {
            // Weapon
            case UpgradeId.RapidFire:
                playerStats.fireRate *= 1.18f;
                break;
            case UpgradeId.HeavyCaliber:
                playerStats.baseDamage *= 1.2f;
                playerStats.knockbackForce += 0.8f;
                break;
            case UpgradeId.MultiShot:
                playerStats.projectileCount += 1;
                playerStats.baseDamage *= 0.95f;
                break;
            case UpgradeId.PiercingRounds:
                playerStats.pierceCount += 1;
                break;
            case UpgradeId.Ricochet:
                playerStats.bounceCount += 1;
                break;

            // Mobility
            case UpgradeId.Thruster:
                playerStats.moveSpeed *= 1.12f;
                break;
            case UpgradeId.Capacitor:
                playerStats.dashCooldown = Mathf.Max(0.4f, playerStats.dashCooldown * 0.85f);
                break;
            case UpgradeId.Booster:
                playerStats.dashSpeed *= 1.15f;
                break;

            // Defense
            case UpgradeId.HullPlating:
                playerStats.maxHp += 4f;
                playerStats.Heal(4f);
                break;

            // Utility
            case UpgradeId.MagnetCore:
                playerStats.pickupRadius += 0.9f;
                break;
            case UpgradeId.DataSiphon:
                ExperienceManager expMgr = experienceManager != null ? experienceManager : ExperienceManager.Instance;
                if (expMgr != null)
                    expMgr.AddExpMultiplier(0.20f);
                break;

            // Ordnance / Afterburner / AutoRepair / EnergyShield:
            // Handled via UpgradeManager.OnUpgradeApplied(id, newLevel)
            case UpgradeId.Wingman:
            case UpgradeId.Orbitals:
            case UpgradeId.HomingMissiles:
            case UpgradeId.ShockwavePulse:
            case UpgradeId.Afterburner:
            case UpgradeId.AutoRepair:
            case UpgradeId.EnergyShield:
                break;
        }
    }
}