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
    [SerializeField] private Color openFlashColor = new Color(0.75f, 0.96f, 1f, 0.48f);
    [SerializeField] private float openFlashDuration = 0.30f;

    [Header("Select Juice")]
    [SerializeField] private float selectDuration = 0.22f;
    [SerializeField] private float selectedCardPop = 1.12f;
    [SerializeField] private float selectedIconPop = 1.38f;
    [SerializeField] private int selectSparkCount = 12;

    private List<UpgradeData> currentChoices;
    private RectTransform[] cardRects;
    private CanvasGroup[] cardGroups;
    private Vector2[] basePositions;
    private Vector3[] baseCardScales;
    private Vector3[] baseIconScales;

    private Image flashOverlay;
    private readonly Queue<Image> sparkPool = new Queue<Image>();
    private RectTransform sparkContainer;

    private Coroutine animRoutine;
    private Coroutine flashRoutine;
    private bool isOpen;
    private bool canSelect;
    private bool isClosing;

    private void Awake()
    {
        int len = cards.Length;
        cardRects = new RectTransform[len];
        cardGroups = new CanvasGroup[len];
        basePositions = new Vector2[len];
        baseCardScales = new Vector3[len];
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

                baseCardScales[i] = cards[i].root.transform.localScale;

                cardGroups[i] = cards[i].root.GetComponent<CanvasGroup>();
                if (cardGroups[i] == null)
                    cardGroups[i] = cards[i].root.AddComponent<CanvasGroup>();
            }
            else
            {
                baseCardScales[i] = Vector3.one;
            }

            if (cards[i].icon != null)
                baseIconScales[i] = cards[i].icon.transform.localScale;
            else
                baseIconScales[i] = Vector3.one;
        }

        EnsureFxUI();

        if (panel != null) panel.SetActive(false);
    }

    private void EnsureFxUI()
    {
        if (panel == null) return;

        // Parent flash to root Canvas so it renders cleanly above the panel regardless of hierarchy
        Canvas rootCanvas = panel.GetComponentInParent<Canvas>();
        Transform flashParent = rootCanvas != null ? rootCanvas.transform : panel.transform;

        if (flashOverlay == null)
        {
            GameObject flashGo = new GameObject("LevelUpFlashOverlay", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(flashParent, false);
            flashGo.transform.SetAsLastSibling();

            RectTransform rt = flashGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            flashOverlay = flashGo.GetComponent<Image>();
            flashOverlay.raycastTarget = false;
            flashOverlay.color = new Color(1f, 1f, 1f, 0f);
        }

        if (sparkContainer == null)
        {
            GameObject sc = new GameObject("LevelUpSparkPool", typeof(RectTransform));
            sc.transform.SetParent(panel.transform, false);
            sc.transform.SetAsLastSibling();
            sparkContainer = sc.GetComponent<RectTransform>();
            sparkContainer.anchorMin = Vector2.zero;
            sparkContainer.anchorMax = Vector2.one;
            sparkContainer.offsetMin = Vector2.zero;
            sparkContainer.offsetMax = Vector2.zero;
        }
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

        if (animRoutine != null) { StopCoroutine(animRoutine); animRoutine = null; }
        if (flashRoutine != null) { StopCoroutine(flashRoutine); flashRoutine = null; }
        if (flashOverlay != null) flashOverlay.color = new Color(1f, 1f, 1f, 0f);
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
        EnsureFxUI();

        for (int i = 0; i < cards.Length; i++)
        {
            if (i < choices.Count)
            {
                UpgradeData data = choices[i];
                int nextLvl = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetLevel(data.id) + 1 : 1;

                cards[i].root.SetActive(true);
                cards[i].root.transform.localScale = baseCardScales[i];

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

        // Keep flash on top and trigger immediately
        if (flashOverlay != null) flashOverlay.transform.SetAsLastSibling();
        TriggerFlash(openFlashColor, openFlashDuration);

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(0.14f, 0.12f);

        if (animRoutine != null) StopCoroutine(animRoutine);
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

        if (animRoutine != null) StopCoroutine(animRoutine);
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

        if (cardRects[pickedIndex] != null)
            SpawnUiSparks(cardRects[pickedIndex].position, selectSparkCount, new Color(0.55f, 0.95f, 1f, 1f));
        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(0.12f, 0.1f);

        Vector3 startPickedScale = cardRects[pickedIndex] != null ? cardRects[pickedIndex].localScale : baseCardScales[pickedIndex];
        float elapsed = 0f;
        while (elapsed < selectDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, selectDuration));

            for (int i = 0; i < activeCount; i++)
            {
                if (i == pickedIndex)
                {
                    if (cardRects[i] != null)
                    {
                        cardRects[i].localScale = Vector3.Lerp(startPickedScale, baseCardScales[i] * selectedCardPop, t);
                        cardRects[i].anchoredPosition = Vector2.Lerp(basePositions[i], basePositions[i] + new Vector2(0f, 24f), t);
                    }
                    if (cards[i].icon != null)
                        cards[i].icon.transform.localScale = Vector3.Lerp(baseIconScales[i], baseIconScales[i] * selectedIconPop, t);
                }
                else
                {
                    if (cardGroups[i] != null)
                        cardGroups[i].alpha = 1f - t;

                    if (cardRects[i] != null)
                        cardRects[i].anchoredPosition = Vector2.Lerp(basePositions[i], basePositions[i] + new Vector2(0f, -28f), t);
                }
            }

            yield return null;
        }

        UpgradeData picked = currentChoices[pickedIndex];
        animRoutine = null;
        isClosing = false;

        UpgradeManager.Instance.SelectUpgrade(picked);
    }

    private void TriggerFlash(Color color, float duration)
    {
        if (flashOverlay == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(color, duration));
    }

    private IEnumerator FlashRoutine(Color startColor, float duration)
    {
        flashOverlay.color = startColor;
        float t = 0f;
        while (t < duration && flashOverlay != null)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            flashOverlay.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, p * p));
            yield return null;
        }
        if (flashOverlay != null)
            flashOverlay.color = new Color(startColor.r, startColor.g, startColor.b, 0f);
        flashRoutine = null;
    }

    private void SpawnUiSparks(Vector3 worldPos, int count, Color baseColor)
    {
        if (sparkContainer == null) return;

        for (int i = 0; i < count; i++)
        {
            Image img = sparkPool.Count > 0 ? sparkPool.Dequeue() : CreateSparkImage();
            RectTransform rt = img.rectTransform;
            rt.position = worldPos;
            float size = Random.Range(8f, 16f);
            rt.sizeDelta = new Vector2(size, size);
            img.color = (i % 2 == 0) ? Color.white : baseColor;
            img.gameObject.SetActive(true);

            float angle = (i * (360f / count) + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(180f, 360f);
            StartCoroutine(AnimateSparkRoutine(img, vel, Random.Range(0.22f, 0.34f)));
        }
    }

    private Image CreateSparkImage()
    {
        GameObject go = new GameObject("UISpark", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(sparkContainer, false);
        go.SetActive(false);
        Image img = go.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private IEnumerator AnimateSparkRoutine(Image img, Vector2 velocity, float duration)
    {
        RectTransform rt = img.rectTransform;
        Color startColor = img.color;
        float t = 0f;

        while (t < duration && img != null && img.gameObject.activeSelf)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / duration);
            rt.anchoredPosition += velocity * Time.unscaledDeltaTime;
            velocity *= Mathf.Clamp01(1f - 5f * Time.unscaledDeltaTime);
            rt.localScale = Vector3.Lerp(Vector3.one, Vector3.zero, p);
            img.color = new Color(startColor.r, startColor.g, startColor.b, 1f - p);
            yield return null;
        }

        if (img != null)
        {
            img.gameObject.SetActive(false);
            sparkPool.Enqueue(img);
        }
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