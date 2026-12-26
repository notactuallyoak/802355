using System;
using UnityEngine;

public class ExperienceManager : MonoBehaviour
{
    public static ExperienceManager Instance { get; private set; }

    public static event Action<int, int, int> OnExpUpdated; // (currentExp, expToNext, level)
    public static event Action<int> OnLevelUp;              // (newLevel)

    [Header("Level Curve")]
    [SerializeField] private int startingLevel = 1;
    [SerializeField] private int baseExpToNext = 10;
    [SerializeField] private int expIncreasePerLevel = 6;
    [SerializeField] private float expGrowthMultiplier = 1.15f;

    [Header("Stats")]
    [SerializeField] private float expGainMultiplier = 1f;
    private float expRemainder;

    public int CurrentLevel { get; private set; }
    public int CurrentExp { get; private set; }
    public int ExpToNext { get; private set; }
    public float ExpGainMultiplier => expGainMultiplier;
    public float NormalizedProgress => ExpToNext > 0 ? (float)CurrentExp / ExpToNext : 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        CurrentLevel = startingLevel;
        CurrentExp = 0;
        ExpToNext = CalculateExpForLevel(CurrentLevel);
    }

    private void Start()
    {
        OnExpUpdated?.Invoke(CurrentExp, ExpToNext, CurrentLevel);
    }

    private void OnEnable()
    {
        ExpGem.OnExpCollected += AddExp;
    }

    private void OnDisable()
    {
        ExpGem.OnExpCollected -= AddExp;
    }

    public void AddExpMultiplier(float bonus)
    {
        expGainMultiplier += bonus;
    }

    public void AddExp(int rawAmount)
    {
        float totalGained = rawAmount * expGainMultiplier + expRemainder;
        int gained = Mathf.FloorToInt(totalGained);
        expRemainder = totalGained - gained;

        CurrentExp += gained;

        while (CurrentExp >= ExpToNext)
        {
            CurrentExp -= ExpToNext;
            CurrentLevel++;
            ExpToNext = CalculateExpForLevel(CurrentLevel);
            OnLevelUp?.Invoke(CurrentLevel);
        }

        OnExpUpdated?.Invoke(CurrentExp, ExpToNext, CurrentLevel);
    }

    private int CalculateExpForLevel(int level)
    {
        int step = Mathf.Max(0, level - startingLevel);
        float value = (baseExpToNext + step * expIncreasePerLevel) * Mathf.Pow(expGrowthMultiplier, step);
        return Mathf.Max(5, Mathf.RoundToInt(value));
    }
}