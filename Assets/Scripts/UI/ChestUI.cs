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
    [SerializeField] private float postRevealDelay = 0.35f;

    [Header("Lock-In Juice")]
    [SerializeField] private float lockPopScale = 1.42f;
    [SerializeField] private float popRecoverSpeed = 10f;
    [SerializeField] private float spinJitterAmount = 9f;
    [SerializeField] private int sparksPerLock = 26;
    [SerializeField] private float sparkGravity = 520f;
    [SerializeField] private Color lockFlashColor = new Color(1f, 0.9f, 0.25f, 0.45f);

    private bool isOpen;
    private bool canClose;
    private Coroutine spinRoutine;
    private Coroutine flashRoutine;

    private RectTransform[] slotRects;
    private Vector2[] basePositions;
    private Vector3[] baseScales;
    private float[] currentScaleMults;
    private Vector3 basePromptScale = Vector3.one;

    private Image flashOverlay;
    private RectTransform fxContainer;
    private readonly Queue<Image> sparkPool = new Queue<Image>();
    private readonly Queue<Image> ringPool = new Queue<Image>();
    private static Sprite cachedRingSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedRingSprite = null;
    }

    private void Awake()
    {
        int len = slots.Length;
        slotRects = new RectTransform[len];
        basePositions = new Vector2[len];
        baseScales = new Vector3[len];
        currentScaleMults = new float[len];

        for (int i = 0; i < len; i++)
        {
            if (slots[i].root != null)
            {
                slotRects[i] = slots[i].root.GetComponent<RectTransform>();
                if (slotRects[i] != null)
                    basePositions[i] = slotRects[i].anchoredPosition;

                baseScales[i] = slots[i].root.transform.localScale;
            }
            else
            {
                baseScales[i] = Vector3.one;
            }

            currentScaleMults[i] = 1f;
        }

        if (continuePrompt != null)
            basePromptScale = continuePrompt.transform.localScale;

        EnsureFxUI();

        if (panel != null) panel.SetActive(false);
        if (continuePrompt != null) continuePrompt.SetActive(false);
    }

    private void EnsureFxUI()
    {
        if (panel == null) return;

        // Parent FX to root Canvas so flashes and rings render above everything
        Canvas rootCanvas = panel.GetComponentInParent<Canvas>();
        Transform fxParent = rootCanvas != null ? rootCanvas.transform : panel.transform;

        if (cachedRingSprite == null)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    float a = (d >= center - 6f && d <= center - 1f) ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        if (fxContainer == null)
        {
            GameObject sc = new GameObject("ChestFxPool", typeof(RectTransform));
            sc.transform.SetParent(fxParent, false);
            sc.transform.SetAsLastSibling();
            fxContainer = sc.GetComponent<RectTransform>();
            fxContainer.anchorMin = Vector2.zero;
            fxContainer.anchorMax = Vector2.one;
            fxContainer.offsetMin = Vector2.zero;
            fxContainer.offsetMax = Vector2.zero;
        }

        if (flashOverlay == null)
        {
            GameObject flashGo = new GameObject("ChestFlashOverlay", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(fxParent, false);
            flashGo.transform.SetAsLastSibling();

            RectTransform rt = flashGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            flashOverlay = flashGo.GetComponent<Image>();
            flashOverlay.raycastTarget = false;
            flashOverlay.color = new Color(1f, 0.9f, 0.25f, 0f);
        }
    }

    private void OnEnable()
    {
        UpgradeManager.OnChestRewardsGranted += ShowRewards;
    }

    private void OnDisable()
    {
        UpgradeManager.OnChestRewardsGranted -= ShowRewards;
        if (spinRoutine != null) { StopCoroutine(spinRoutine); spinRoutine = null; }
        if (flashRoutine != null) { StopCoroutine(flashRoutine); flashRoutine = null; }
        if (flashOverlay != null) flashOverlay.color = new Color(1f, 0.9f, 0.25f, 0f);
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

        // Gentle pulse on continue prompt
        if (canClose && continuePrompt != null && continuePrompt.activeSelf)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.08f;
            continuePrompt.transform.localScale = basePromptScale * pulse;
        }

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
        EnsureFxUI();

        if (fxContainer != null) fxContainer.SetAsLastSibling();
        if (flashOverlay != null) flashOverlay.transform.SetAsLastSibling();

        for (int i = 0; i < slots.Length; i++)
        {
            bool active = i < rewards.Count;
            if (slots[i].root != null)
            {
                slots[i].root.SetActive(active);
                slots[i].root.transform.localScale = baseScales[i];
                if (slotRects[i] != null) slotRects[i].anchoredPosition = basePositions[i];
                currentScaleMults[i] = 1f;
            }

            if (active)
            {
                if (slots[i].titleText != null) slots[i].titleText.text = "???";
                if (slots[i].levelText != null) slots[i].levelText.text = "";
                if (slots[i].descText != null) slots[i].descText.text = "";
            }
        }

        // Golden opening flash
        TriggerFlash(new Color(1f, 0.92f, 0.4f, 0.38f), 0.3f);

        if (spinRoutine != null) StopCoroutine(spinRoutine);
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

            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, nextLockTime));
            float swapInterval = Mathf.Lerp(startSpinInterval, endSpinInterval, progress);

            for (int i = 0; i < count; i++)
            {
                if (locked[i]) continue;

                // Escalating anticipation shake on the slot about to lock
                if (slotRects[i] != null && i == nextLockIndex)
                {
                    float jitterAmp = spinJitterAmount * (0.25f + 0.75f * progress);
                    slotRects[i].anchoredPosition = basePositions[i] + Random.insideUnitCircle * jitterAmp;
                }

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
                    currentScaleMults[i] = 1.07f;
                }
            }

            if (elapsed >= nextLockTime)
            {
                bool isFinal = nextLockIndex == count - 1;
                LockSlot(nextLockIndex, rewards[nextLockIndex], isFinal);
                locked[nextLockIndex] = true;
                nextLockIndex++;
                nextLockTime += delayBetweenLocks;
            }

            yield return null;
        }

        // Grand finale ring + extra fountain across all slots
        for (int i = 0; i < count; i++)
        {
            if (slotRects[i] != null)
                SpawnUiSparks(slotRects[i].position, 14, new Color(1f, 0.82f, 0.15f, 1f), 1.15f);
        }

        yield return new WaitForSecondsRealtime(postRevealDelay);

        canClose = true;
        if (continuePrompt != null)
            continuePrompt.SetActive(true);

        spinRoutine = null;
    }

    private void LockSlot(int index, UpgradeData data, bool isFinalSlot)
    {
        int newLvl = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetLevel(data.id) : 1;

        if (slotRects[index] != null)
            slotRects[index].anchoredPosition = basePositions[index];

        if (slots[index].icon != null)
        {
            slots[index].icon.sprite = data.icon;
            slots[index].icon.enabled = data.icon != null;
        }
        if (slots[index].titleText != null) slots[index].titleText.text = data.displayName;
        if (slots[index].levelText != null) slots[index].levelText.text = newLvl == 1 ? "NEW" : $"LVL {newLvl}";
        if (slots[index].descText != null) slots[index].descText.text = data.description;

        // Big pop + escalating shake
        currentScaleMults[index] = isFinalSlot ? lockPopScale * 1.18f : lockPopScale;

        float shakeIntensity = 0.18f + index * 0.10f;
        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(shakeIntensity, isFinalSlot ? 0.28f : 0.16f);

        if (slotRects[index] != null)
        {
            Vector3 pos = slotRects[index].position;
            Color gold = new Color(1f, 0.84f, 0.18f, 1f);

            // Expanding pixel-crisp shockwave ring(s)
            SpawnUiRing(pos, isFinalSlot ? 420f : 280f, isFinalSlot ? 0.48f : 0.34f, gold);
            if (isFinalSlot)
                SpawnUiRing(pos, 580f, 0.58f, Color.white);

            // Big firework spark burst with gravity
            int sparkCount = isFinalSlot ? Mathf.RoundToInt(sparksPerLock * 1.6f) : sparksPerLock;
            SpawnUiSparks(pos, sparkCount, gold, isFinalSlot ? 1.35f : 1.0f);
        }

        if (flashOverlay != null) flashOverlay.transform.SetAsLastSibling();
        TriggerFlash(
            isFinalSlot ? lockFlashColor : new Color(1f, 0.94f, 0.5f, 0.22f),
            isFinalSlot ? 0.40f : 0.18f
        );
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

    private void SpawnUiRing(Vector3 worldPos, float endSize, float duration, Color color)
    {
        if (fxContainer == null || cachedRingSprite == null) return;

        Image img = ringPool.Count > 0 ? ringPool.Dequeue() : CreateRingImage();
        RectTransform rt = img.rectTransform;
        rt.position = worldPos;
        rt.sizeDelta = new Vector2(40f, 40f);
        rt.localScale = Vector3.one;
        img.color = color;
        img.gameObject.SetActive(true);

        StartCoroutine(AnimateRingRoutine(img, endSize, duration));
    }

    private Image CreateRingImage()
    {
        GameObject go = new GameObject("ChestRing", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(fxContainer, false);
        go.SetActive(false);
        Image img = go.GetComponent<Image>();
        img.sprite = cachedRingSprite;
        img.raycastTarget = false;
        return img;
    }

    private IEnumerator AnimateRingRoutine(Image img, float endSize, float duration)
    {
        RectTransform rt = img.rectTransform;
        Color startColor = img.color;
        float t = 0f;

        while (t < duration && img != null && img.gameObject.activeSelf)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            float size = Mathf.Lerp(40f, endSize, ease);
            rt.sizeDelta = new Vector2(size, size);
            img.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, p));
            yield return null;
        }

        if (img != null)
        {
            img.gameObject.SetActive(false);
            ringPool.Enqueue(img);
        }
    }

    private void SpawnUiSparks(Vector3 worldPos, int count, Color baseColor, float powerMult)
    {
        if (fxContainer == null) return;

        for (int i = 0; i < count; i++)
        {
            Image img = sparkPool.Count > 0 ? sparkPool.Dequeue() : CreateSparkImage();
            RectTransform rt = img.rectTransform;
            rt.position = worldPos;

            float size = Random.Range(14f, 28f) * powerMult;
            rt.sizeDelta = new Vector2(size, size);
            rt.localRotation = Quaternion.Euler(0f, 0f, Random.value > 0.5f ? 45f : 0f);
            rt.localScale = Vector3.one;

            img.color = (i % 3 == 0)
                ? Color.white
                : (i % 3 == 1)
                    ? baseColor
                    : new Color(1f, 0.55f, 0.12f, 1f); // warm orange accent
            img.gameObject.SetActive(true);

            float angle = (i * (360f / count) + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            float speed = Random.Range(320f, 720f) * powerMult;
            Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + new Vector2(0f, 140f * powerMult);
            float rotSpeed = Random.Range(-360f, 360f);

            StartCoroutine(AnimateSparkRoutine(img, vel, rotSpeed, Random.Range(0.45f, 0.78f)));
        }
    }

    private Image CreateSparkImage()
    {
        GameObject go = new GameObject("ChestSpark", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(fxContainer, false);
        go.SetActive(false);
        Image img = go.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private IEnumerator AnimateSparkRoutine(Image img, Vector2 velocity, float rotSpeed, float duration)
    {
        RectTransform rt = img.rectTransform;
        Color startColor = img.color;
        float t = 0f;

        while (t < duration && img != null && img.gameObject.activeSelf)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float p = Mathf.Clamp01(t / duration);

            // Arcing firework motion with gravity and slight drag
            velocity.y -= sparkGravity * dt;
            velocity *= Mathf.Clamp01(1f - 1.6f * dt);
            rt.anchoredPosition += velocity * dt;
            rt.Rotate(0f, 0f, rotSpeed * dt);

            rt.localScale = Vector3.Lerp(Vector3.one, Vector3.zero, p * p);
            img.color = new Color(startColor.r, startColor.g, startColor.b, 1f - p * p);
            yield return null;
        }

        if (img != null)
        {
            img.gameObject.SetActive(false);
            sparkPool.Enqueue(img);
        }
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