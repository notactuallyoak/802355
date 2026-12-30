using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ChestUI : MonoBehaviour
{
    [System.Serializable]
    public struct RewardSlotUI
    {
        public GameObject root;
        public Image icon;
        public TMP_Text titleText;
        public TMP_Text levelText;
        public TMP_Text descText;
    }

    [Header("Chest Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private RewardSlotUI[] slots = new RewardSlotUI[3];
    [SerializeField] private GameObject continuePrompt; // Optional "Press any key" text

    [Header("Slot Machine Pool (Optional)")]
    [Tooltip("Drag your UpgradeData assets here for varied spinning icons. If empty, cycles the rolled rewards.")]
    [SerializeField] private List<UpgradeData> spinPool = new List<UpgradeData>();

    [Header("Animation Timing (Unscaled Seconds)")]
    [SerializeField] private float firstSlotSpinTime = 0.85f;
    [SerializeField] private float delayBetweenLocks = 0.55f;
    [SerializeField] private float startSpinInterval = 0.05f;
    [SerializeField] private float endSpinInterval = 0.11f;
    [SerializeField] private float postRevealDelay = 0.25f;

    [Header("Lock-In Juice")]
    [SerializeField] private float lockPopScale = 1.25f;
    [SerializeField] private float popRecoverSpeed = 12f;

    private bool isOpen;
    private bool canClose;
    private Coroutine spinRoutine;
    private Vector3[] baseScales;
    private float[] currentScaleMults;

    private void Awake()
    {
        baseScales = new Vector3[slots.Length];
        currentScaleMults = new float[slots.Length];

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].root != null)
                baseScales[i] = slots[i].root.transform.localScale;
            else
                baseScales[i] = Vector3.one;

            currentScaleMults[i] = 1f;
        }

        if (panel != null) panel.SetActive(false);
        if (continuePrompt != null) continuePrompt.SetActive(false);
    }

    private void OnEnable()
    {
        UpgradeManager.OnChestRewardsGranted += ShowRewards;
    }

    private void OnDisable()
    {
        UpgradeManager.OnChestRewardsGranted -= ShowRewards;
        if (spinRoutine != null)
        {
            StopCoroutine(spinRoutine);
            spinRoutine = null;
        }
    }

    private void Update()
    {
        if (!isOpen) return;

        // Smoothly recover slot pop scales using unscaledDeltaTime (timeScale is 0)
        float t = 1f - Mathf.Exp(-popRecoverSpeed * Time.unscaledDeltaTime);
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].root == null || !slots[i].root.activeSelf) continue;

            currentScaleMults[i] = Mathf.Lerp(currentScaleMults[i], 1f, t);
            slots[i].root.transform.localScale = baseScales[i] * currentScaleMults[i];
        }

        // Ignore all input until the slot machine finishes
        if (!canClose) return;

        if (Input.anyKeyDown || Input.GetMouseButtonDown(0))
        {
            ClosePanel();
        }
    }

    private void ShowRewards(List<UpgradeData> rewards)
    {
        isOpen = true;
        canClose = false;

        if (panel != null) panel.SetActive(true);
        if (continuePrompt != null) continuePrompt.SetActive(false);

        for (int i = 0; i < slots.Length; i++)
        {
            bool active = i < rewards.Count;
            if (slots[i].root != null)
            {
                slots[i].root.SetActive(active);
                slots[i].root.transform.localScale = baseScales[i];
                currentScaleMults[i] = 1f;
            }

            if (active)
            {
                if (slots[i].titleText != null) slots[i].titleText.text = "???";
                if (slots[i].levelText != null) slots[i].levelText.text = "";
                if (slots[i].descText != null) slots[i].descText.text = "";
            }
        }

        if (spinRoutine != null)
            StopCoroutine(spinRoutine);

        spinRoutine = StartCoroutine(SlotMachineRoutine(rewards));
    }

    private IEnumerator SlotMachineRoutine(List<UpgradeData> rewards)
    {
        int count = Mathf.Min(slots.Length, rewards.Count);
        bool[] locked = new bool[count];
        float[] nextSwapTimers = new float[count];

        List<UpgradeData> pool = (spinPool != null && spinPool.Count > 0) ? spinPool : rewards;

        float elapsed = 0f;
        int nextLockIndex = 0;
        float nextLockTime = firstSlotSpinTime;

        while (nextLockIndex < count)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            // Progress from startSpinInterval to endSpinInterval near each lock
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, nextLockTime));
            float swapInterval = Mathf.Lerp(startSpinInterval, endSpinInterval, progress);

            // Cycle icons for all unlocked slots
            for (int i = 0; i < count; i++)
            {
                if (locked[i]) continue;

                nextSwapTimers[i] -= dt;
                if (nextSwapTimers[i] <= 0f)
                {
                    nextSwapTimers[i] = swapInterval;
                    UpgradeData randomPick = pool[Random.Range(0, pool.Count)];
                    if (randomPick != null && slots[i].icon != null)
                    {
                        slots[i].icon.sprite = randomPick.icon;
                        slots[i].icon.enabled = randomPick.icon != null;
                    }
                    // Subtle tick pop while spinning
                    currentScaleMults[i] = 1.04f;
                }
            }

            // Lock the next slot when its timer hits
            if (elapsed >= nextLockTime)
            {
                LockSlot(nextLockIndex, rewards[nextLockIndex]);
                locked[nextLockIndex] = true;
                nextLockIndex++;
                nextLockTime += delayBetweenLocks;
            }

            yield return null;
        }

        // Small buffer so accidental clicks right on the last lock don't skip it
        yield return new WaitForSecondsRealtime(postRevealDelay);

        canClose = true;
        if (continuePrompt != null)
            continuePrompt.SetActive(true);

        spinRoutine = null;
    }

    private void LockSlot(int index, UpgradeData data)
    {
        int newLvl = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetLevel(data.id) : 1;

        if (slots[index].icon != null)
        {
            slots[index].icon.sprite = data.icon;
            slots[index].icon.enabled = data.icon != null;
        }
        if (slots[index].titleText != null) slots[index].titleText.text = data.displayName;
        if (slots[index].levelText != null) slots[index].levelText.text = newLvl == 1 ? "NEW" : $"LVL {newLvl}";
        if (slots[index].descText != null) slots[index].descText.text = data.description;

        // Big pop when locked in
        currentScaleMults[index] = lockPopScale;
    }

    private void ClosePanel()
    {
        isOpen = false;
        canClose = false;

        if (panel != null) panel.SetActive(false);
        if (continuePrompt != null) continuePrompt.SetActive(false);

        if (UpgradeManager.Instance != null)
            UpgradeManager.Instance.CloseChestMenu();
    }
}