using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelUpUI : MonoBehaviour
{
    [System.Serializable]
    public struct CardUI
    {
        public GameObject root;
        public Button button;
        public Image icon;
        public TMP_Text titleText;
        public TMP_Text levelText;
        public TMP_Text descText;
    }

    [Header("Level-Up Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private CardUI[] cards = new CardUI[3];

    [Header("Optional EXP Bar")]
    [SerializeField] private Slider expSlider;
    [SerializeField] private TMP_Text levelText;

    [Header("Entrance Juice (Unscaled Seconds)")]
    [SerializeField] private float cardStagger = 0.08f;
    [SerializeField] private float cardEnterDuration = 0.22f;
    [SerializeField] private float slideOffsetY = -60f;
    [SerializeField] private float inputUnlockDelay = 0.18f;

    [Header("Select Juice")]
    [SerializeField] private float selectDuration = 0.18f;
    [SerializeField] private float selectedIconPop = 1.35f;

    private List<UpgradeData> currentChoices;
    private RectTransform[] cardRects;
    private CanvasGroup[] cardGroups;
    private Vector2[] basePositions;
    private Vector3[] baseIconScales;

    private Coroutine animRoutine;
    private bool isOpen;
    private bool canSelect;
    private bool isClosing;

    private void Awake()
    {
        int len = cards.Length;
        cardRects = new RectTransform[len];
        cardGroups = new CanvasGroup[len];
        basePositions = new Vector2[len];
        baseIconScales = new Vector3[len];

        for (int i = 0; i < len; i++)
        {
            int index = i;
            if (cards[i].button != null)
                cards[i].button.onClick.AddListener(() => OnCardClicked(index));

            if (cards[i].root != null)
            {
                cardRects[i] = cards[i].root.GetComponent<RectTransform>();
                if (cardRects[i] != null)
                    basePositions[i] = cardRects[i].anchoredPosition;

                cardGroups[i] = cards[i].root.GetComponent<CanvasGroup>();
                if (cardGroups[i] == null)
                    cardGroups[i] = cards[i].root.AddComponent<CanvasGroup>();
            }

            if (cards[i].icon != null)
                baseIconScales[i] = cards[i].icon.transform.localScale;
            else
                baseIconScales[i] = Vector3.one;
        }

        if (panel != null) panel.SetActive(false);
    }

    private void OnEnable()
    {
        UpgradeManager.OnUpgradeChoicesReady += ShowChoices;
        UpgradeManager.OnUpgradeMenuClosed += HidePanel;
        ExperienceManager.OnExpUpdated += UpdateExpBar;
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradeChoicesReady -= ShowChoices;
        UpgradeManager.OnUpgradeMenuClosed -= HidePanel;
        ExperienceManager.OnExpUpdated -= UpdateExpBar;

        if (animRoutine != null)
        {
            StopCoroutine(animRoutine);
            animRoutine = null;
        }
    }

    private void Update()
    {
        if (!isOpen || !canSelect || isClosing || currentChoices == null) return;

        // Quick-pick with number keys 1 / 2 / 3
        if (Input.GetKeyDown(KeyCode.Alpha1) && currentChoices.Count > 0) OnCardClicked(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) && currentChoices.Count > 1) OnCardClicked(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) && currentChoices.Count > 2) OnCardClicked(2);
    }

    private void ShowChoices(List<UpgradeData> choices)
    {
        currentChoices = choices;
        isOpen = true;
        isClosing = false;
        canSelect = false;

        if (panel != null) panel.SetActive(true);

        for (int i = 0; i < cards.Length; i++)
        {
            if (i < choices.Count)
            {
                UpgradeData data = choices[i];
                int nextLvl = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetLevel(data.id) + 1 : 1;

                cards[i].root.SetActive(true);
                if (cards[i].icon != null)
                {
                    cards[i].icon.sprite = data.icon;
                    cards[i].icon.enabled = data.icon != null;
                    cards[i].icon.transform.localScale = baseIconScales[i];
                }
                if (cards[i].titleText != null) cards[i].titleText.text = data.displayName;
                if (cards[i].levelText != null) cards[i].levelText.text = nextLvl == 1 ? "NEW" : $"LVL {nextLvl}";
                if (cards[i].descText != null) cards[i].descText.text = data.description;

                if (cardGroups[i] != null)
                {
                    cardGroups[i].alpha = 0f;
                    cardGroups[i].interactable = false;
                    cardGroups[i].blocksRaycasts = false;
                }
                if (cardRects[i] != null)
                    cardRects[i].anchoredPosition = basePositions[i] + new Vector2(0f, slideOffsetY);
            }
            else
            {
                cards[i].root.SetActive(false);
            }
        }

        if (animRoutine != null)
            StopCoroutine(animRoutine);

        animRoutine = StartCoroutine(EntranceRoutine(choices.Count));
    }

    private IEnumerator EntranceRoutine(int count)
    {
        int activeCount = Mathf.Min(count, cards.Length);
        float totalTime = (activeCount - 1) * cardStagger + cardEnterDuration;
        float elapsed = 0f;
        bool unlocked = false;

        while (elapsed < totalTime)
        {
            elapsed += Time.unscaledDeltaTime;

            for (int i = 0; i < activeCount; i++)
            {
                float cardTime = elapsed - (i * cardStagger);
                float t = Mathf.Clamp01(cardTime / Mathf.Max(0.01f, cardEnterDuration));

                // OutBack overshoot curve for snappy slide-up
                float c1 = 1.70158f;
                float c3 = c1 + 1f;
                float eased = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);

                if (cardRects[i] != null)
                    cardRects[i].anchoredPosition = Vector2.LerpUnclamped(
                        basePositions[i] + new Vector2(0f, slideOffsetY),
                        basePositions[i],
                        eased
                    );

                if (cardGroups[i] != null)
                    cardGroups[i].alpha = Mathf.Clamp01(t * 1.4f);
            }

            if (!unlocked && elapsed >= inputUnlockDelay)
            {
                unlocked = true;
                EnableCardInteraction(activeCount);
            }

            yield return null;
        }

        // Snap cleanly to final positions
        for (int i = 0; i < activeCount; i++)
        {
            if (cardRects[i] != null)
                cardRects[i].anchoredPosition = basePositions[i];
            if (cardGroups[i] != null)
                cardGroups[i].alpha = 1f;
        }

        if (!unlocked)
            EnableCardInteraction(activeCount);

        animRoutine = null;
    }

    private void EnableCardInteraction(int activeCount)
    {
        canSelect = true;
        for (int i = 0; i < activeCount; i++)
        {
            if (cardGroups[i] != null)
            {
                cardGroups[i].interactable = true;
                cardGroups[i].blocksRaycasts = true;
            }
        }
    }

    private void OnCardClicked(int index)
    {
        if (!canSelect || isClosing || currentChoices == null || index >= currentChoices.Count) return;

        isClosing = true;
        canSelect = false;

        if (animRoutine != null)
            StopCoroutine(animRoutine);

        animRoutine = StartCoroutine(SelectRoutine(index));
    }

    private IEnumerator SelectRoutine(int pickedIndex)
    {
        int activeCount = Mathf.Min(currentChoices.Count, cards.Length);

        for (int i = 0; i < activeCount; i++)
        {
            if (cardGroups[i] != null)
            {
                cardGroups[i].interactable = false;
                cardGroups[i].blocksRaycasts = false;
            }
        }

        float elapsed = 0f;
        while (elapsed < selectDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, selectDuration));

            for (int i = 0; i < activeCount; i++)
            {
                if (i == pickedIndex)
                {
                    // Pop the chosen card's icon & nudge up
                    if (cards[i].icon != null)
                        cards[i].icon.transform.localScale = Vector3.Lerp(baseIconScales[i], baseIconScales[i] * selectedIconPop, t);

                    if (cardRects[i] != null)
                        cardRects[i].anchoredPosition = Vector2.Lerp(basePositions[i], basePositions[i] + new Vector2(0f, 18f), t);
                }
                else
                {
                    // Fade out & drop unpicked cards
                    if (cardGroups[i] != null)
                        cardGroups[i].alpha = 1f - t;

                    if (cardRects[i] != null)
                        cardRects[i].anchoredPosition = Vector2.Lerp(basePositions[i], basePositions[i] + new Vector2(0f, -24f), t);
                }
            }

            yield return null;
        }

        UpgradeData picked = currentChoices[pickedIndex];
        animRoutine = null;
        isClosing = false;

        UpgradeManager.Instance.SelectUpgrade(picked);
    }

    private void HidePanel()
    {
        isOpen = false;
        canSelect = false;
        isClosing = false;
        if (panel != null) panel.SetActive(false);
    }

    private void UpdateExpBar(int current, int needed, int level)
    {
        if (expSlider != null)
            expSlider.value = needed > 0 ? (float)current / needed : 0f;

        if (levelText != null)
            levelText.text = $"LVL {level}";
    }
}