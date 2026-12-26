using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance { get; private set; }

    [Header("Top Stats")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI coinText;
    [SerializeField] private TextMeshProUGUI killText;

    [Header("Timer Settings")]
    [SerializeField] private float matchDurationMinutes = 20f;

    [Header("Current Upgrades Bar")]
    [SerializeField] private Transform upgradesContainer; // Horizontal/Grid Layout Group
    [SerializeField] private GameObject upgradeSlotPrefab; // Prefab with Image + TextMeshProUGUI
    [SerializeField] private List<UpgradeData> upgradeCatalog = new List<UpgradeData>();

    private float elapsedTime;
    private int killCount;
    private int coinCount;

    public float ElapsedTime => elapsedTime;
    public float RemainingTime => Mathf.Max(0f, (matchDurationMinutes * 60f) - elapsedTime);

    private readonly Dictionary<UpgradeId, UpgradeData> catalogLookup = new Dictionary<UpgradeId, UpgradeData>();
    private readonly Dictionary<UpgradeId, TextMeshProUGUI> activeUpgradeLabels = new Dictionary<UpgradeId, TextMeshProUGUI>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        catalogLookup.Clear();
        for (int i = 0; i < upgradeCatalog.Count; i++)
        {
            UpgradeData data = upgradeCatalog[i];
            if (data != null && !catalogLookup.ContainsKey(data.id))
                catalogLookup.Add(data.id, data);
        }

        UpdateTimerUI();
        UpdateCoinUI(0);
        UpdateKillUI(0);
    }

    private void OnEnable()
    {
        PlayerBuffReceiver.OnCreditsChanged += HandleCreditsChanged;
        UpgradeManager.OnUpgradeApplied += HandleUpgradeApplied;
    }

    private void OnDisable()
    {
        PlayerBuffReceiver.OnCreditsChanged -= HandleCreditsChanged;
        UpgradeManager.OnUpgradeApplied -= HandleUpgradeApplied;
    }

    private void Update()
    {
        elapsedTime += Time.deltaTime;
        UpdateTimerUI();
    }

    public void AddKill(int amount = 1)
    {
        killCount += amount;
        UpdateKillUI(killCount);
    }

    private void HandleCreditsChanged(int totalCredits)
    {
        coinCount = totalCredits;
        UpdateCoinUI(coinCount);
    }

    private void HandleUpgradeApplied(UpgradeId id, int newLevel)
    {
        if (upgradesContainer == null || upgradeSlotPrefab == null) return;

        if (activeUpgradeLabels.TryGetValue(id, out TextMeshProUGUI existingLabel))
        {
            if (existingLabel != null)
                existingLabel.text = $"LVL {newLevel}";
            return;
        }

        GameObject slot = Instantiate(upgradeSlotPrefab, upgradesContainer);
        Image iconImg = slot.GetComponentInChildren<Image>();
        TextMeshProUGUI lvlText = slot.GetComponentInChildren<TextMeshProUGUI>();

        if (iconImg != null && catalogLookup.TryGetValue(id, out UpgradeData data) && data.icon != null)
            iconImg.sprite = data.icon;

        if (lvlText != null)
        {
            lvlText.text = $"LVL {newLevel}";
            activeUpgradeLabels[id] = lvlText;
        }
    }

    private void UpdateTimerUI()
    {
        if (timerText == null) return;

        int totalSeconds = Mathf.CeilToInt(RemainingTime);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        timerText.text = $"{minutes:00}:{seconds:00}";
    }

    private void UpdateCoinUI(int total)
    {
        if (coinText != null)
            coinText.text = total.ToString();
    }

    private void UpdateKillUI(int total)
    {
        if (killText != null)
            killText.text = total.ToString();
    }
}