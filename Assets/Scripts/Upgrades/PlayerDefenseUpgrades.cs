using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
public class PlayerDefenseUpgrades : MonoBehaviour
{
    [Header("Auto-Repair (HP Regen)")]
    [SerializeField] private float baseRegenInterval = 6f;
    [SerializeField] private float regenIntervalReductionPerLevel = 0.8f;
    [SerializeField] private float minRegenInterval = 1.5f;

    [Header("Energy Shield (Block 1 Hit)")]
    private GameObject shieldVisual; // Optional custom sprite; leave empty for auto ring
    [SerializeField] private float baseShieldCooldown = 14f;
    [SerializeField] private float shieldCooldownReductionPerLevel = 2f;
    [SerializeField] private float minShieldCooldown = 4f;

    [Header("Auto Shield Ring Visual")]
    [SerializeField] private float shieldRingRadius = 0.85f;
    [SerializeField] private float shieldRingWidth = 0.08f;
    [SerializeField] private int shieldRingSegments = 24;
    [SerializeField] private Color shieldRingColor = new Color(0.25f, 0.9f, 1f, 0.9f);
    [SerializeField] private int shieldRingSortingOrder = 1500;

    [Header("Afterburner (Dash Fire Wave)")]
    [SerializeField] private float afterburnerBaseDamage = 8f;
    [SerializeField] private float afterburnerDamagePerLevel = 4f;
    [SerializeField] private float afterburnerRadius = 2.6f;
    [SerializeField] private float afterburnerKnockback = 6f;

    [Header("Afterburner Runtime FX")]
    [SerializeField] private int afterburnerStreakCount = 6;
    [SerializeField] private int afterburnerSparkCount = 14;
    [SerializeField] private int afterburnerSortingOrder = 25;

    private PlayerStats stats;
    private LineRenderer autoShieldRing;

    private int autoRepairLevel;
    private float regenTimer;

    private int shieldLevel;
    private bool shieldReady;
    private float shieldTimer;

    private int afterburnerLevel;

    // Runtime pooled Afterburner FX
    private static Sprite cachedAfterburnerStreak;
    private static Sprite cachedAfterburnerSpark;
    private static Sprite cachedAfterburnerRing;
    private static readonly Queue<SpriteRenderer> afterburnerPool = new Queue<SpriteRenderer>();
    private static Transform afterburnerContainer;

    public bool IsShieldReady => shieldLevel > 0 && shieldReady;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAfterburnerPool()
    {
        cachedAfterburnerStreak = null;
        cachedAfterburnerSpark = null;
        cachedAfterburnerRing = null;
        afterburnerPool.Clear();
        afterburnerContainer = null;
    }

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();

        if (shieldVisual == null)
            CreateAutoShieldRing();

        SetShieldVisualActive(false);
    }

    private void OnEnable()
    {
        UpgradeManager.OnUpgradeApplied += HandleUpgradeApplied;
        SetShieldVisualActive(IsShieldReady);
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradeApplied -= HandleUpgradeApplied;
    }

    private void CreateAutoShieldRing()
    {
        GameObject ringObj = new GameObject("AutoShieldRingFX");
        ringObj.transform.SetParent(transform, false);

        autoShieldRing = ringObj.AddComponent<LineRenderer>();
        autoShieldRing.useWorldSpace = false; // Follows the player automatically
        autoShieldRing.loop = true;
        autoShieldRing.positionCount = shieldRingSegments;
        autoShieldRing.startWidth = shieldRingWidth;
        autoShieldRing.endWidth = shieldRingWidth;
        autoShieldRing.startColor = shieldRingColor;
        autoShieldRing.endColor = shieldRingColor;
        autoShieldRing.sortingOrder = shieldRingSortingOrder;
        autoShieldRing.material = new Material(Shader.Find("Sprites/Default"));

        for (int i = 0; i < shieldRingSegments; i++)
        {
            float rad = (i * (360f / shieldRingSegments)) * Mathf.Deg2Rad;
            autoShieldRing.SetPosition(i, new Vector3(
                Mathf.Cos(rad) * shieldRingRadius,
                Mathf.Sin(rad) * shieldRingRadius,
                0f
            ));
        }

        autoShieldRing.enabled = false;
    }

    private void SetShieldVisualActive(bool active)
    {
        if (shieldVisual != null)
            shieldVisual.SetActive(active);
        if (autoShieldRing != null)
            autoShieldRing.enabled = active;
    }

    private void HandleUpgradeApplied(UpgradeId id, int newLevel)
    {
        switch (id)
        {
            case UpgradeId.AutoRepair:
                autoRepairLevel = newLevel;
                break;

            case UpgradeId.EnergyShield:
                shieldLevel = newLevel;
                if (!shieldReady)
                {
                    shieldReady = true;
                    shieldTimer = 0f;
                    SetShieldVisualActive(true);
                }
                break;

            case UpgradeId.Afterburner:
                afterburnerLevel = newLevel;
                break;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // Auto-Repair: +1 HP periodically
        if (autoRepairLevel > 0 && stats.currentHp < stats.maxHp)
        {
            float interval = Mathf.Max(minRegenInterval, baseRegenInterval - (autoRepairLevel - 1) * regenIntervalReductionPerLevel);
            regenTimer += dt;
            if (regenTimer >= interval)
            {
                regenTimer = 0f;
                stats.Heal(1f);
            }
        }

        // Energy Shield recharge
        if (shieldLevel > 0 && !shieldReady)
        {
            shieldTimer -= dt;
            if (shieldTimer <= 0f)
            {
                shieldReady = true;
                SetShieldVisualActive(true);
            }
        }
    }

    /// Call this at the top of PlayerController.TakeDamage(). Returns true if the hit was blocked.
    public bool TryAbsorbHit()
    {
        if (!IsShieldReady) return false;

        shieldReady = false;
        shieldTimer = Mathf.Max(minShieldCooldown, baseShieldCooldown - (shieldLevel - 1) * shieldCooldownReductionPerLevel);
        SetShieldVisualActive(false);
        return true;
    }

    /// Call this in PlayerController when Dash starts.
    public void TriggerAfterburner(Vector2 dashOrigin, Vector2 dashDir)
    {
        if (afterburnerLevel <= 0 || EnemyManager.Instance == null) return;

        Vector2 safeDir = dashDir.sqrMagnitude > 0.001f ? dashDir.normalized : Vector2.right;
        float damage = afterburnerBaseDamage + (afterburnerLevel - 1) * afterburnerDamagePerLevel;
        float radius = afterburnerRadius + (afterburnerLevel - 1) * 0.3f;
        float sqrRadius = radius * radius;
        Vector2 blastCenter = dashOrigin - safeDir * 0.8f;

        var enemies = EnemyManager.Instance.ActiveEnemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyBase e = enemies[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;

            Vector2 offset = (Vector2)e.transform.position - blastCenter;
            if (offset.sqrMagnitude <= sqrRadius)
            {
                Vector2 dir = offset.sqrMagnitude > 0.001f ? offset.normalized : -safeDir;
                e.TakeDamage(damage, dir * afterburnerKnockback);
            }
        }

        float scaleFactor = radius / Mathf.Max(0.1f, afterburnerRadius);
        SpawnAfterburnerBurst(blastCenter, safeDir, radius, scaleFactor);
    }

    private void SpawnAfterburnerBurst(Vector2 pos, Vector2 dashDir, float worldRadius, float scaleFactor)
    {
        EnsureAfterburnerAssets();

        Vector2 backDir = -dashDir;
        float baseAngle = Mathf.Atan2(backDir.y, backDir.x) * Mathf.Rad2Deg;

        // 1. Expanding AoE blast ring matching actual damage radius
        SpriteRenderer ring = GetAfterburnerSprite(cachedAfterburnerRing, afterburnerSortingOrder - 1);
        ring.transform.position = pos;
        ring.transform.rotation = Quaternion.identity;
        ring.transform.localScale = Vector3.one * (worldRadius * 0.35f);
        Color ringColor = new Color(1f, 0.52f, 0.12f, 0.95f);
        ring.color = ringColor;
        ring.gameObject.SetActive(true);
        StartCoroutine(AnimateAfterburner(
            ring,
            Vector2.zero,
            Vector3.one * (worldRadius * 2.0f), // diameter = 2 * radius
            0.28f,
            ringColor
        ));

        // 2. White-hot inner flash core
        SpriteRenderer core = GetAfterburnerSprite(cachedAfterburnerSpark, afterburnerSortingOrder + 2);
        core.transform.position = pos;
        core.transform.rotation = Quaternion.Euler(0f, 0f, baseAngle);
        core.transform.localScale = new Vector3(1.8f, 1.3f, 1f) * scaleFactor;
        Color coreColor = new Color(1f, 0.98f, 0.8f, 1f);
        core.color = coreColor;
        core.gameObject.SetActive(true);
        StartCoroutine(AnimateAfterburner(
            core,
            backDir * (2f * scaleFactor),
            new Vector3(0.4f, 0.2f, 1f) * scaleFactor,
            0.14f,
            coreColor
        ));

        // 3. Big thruster flame streaks blasting behind the ship
        for (int i = 0; i < afterburnerStreakCount; i++)
        {
            float spread = (afterburnerStreakCount > 1)
                ? Mathf.Lerp(-32f, 32f, i / (float)(afterburnerStreakCount - 1)) + Random.Range(-8f, 8f)
                : Random.Range(-8f, 8f);

            float rad = (baseAngle + spread) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            bool isCenter = Mathf.Abs(spread) < 12f;
            Color col = isCenter
                ? new Color(1f, 0.95f, 0.45f, 1f)    // bright yellow-white core
                : new Color(1f, 0.38f, 0.08f, 0.95f); // punchy orange outer jet

            SpriteRenderer sr = GetAfterburnerSprite(cachedAfterburnerStreak, afterburnerSortingOrder + 1);
            sr.transform.position = pos + backDir * (0.05f * scaleFactor);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, baseAngle + spread);
            sr.transform.localScale = new Vector3(2.1f, 1.25f, 1f) * scaleFactor;
            sr.color = col;
            sr.gameObject.SetActive(true);

            StartCoroutine(AnimateAfterburner(
                sr,
                dir * (Random.Range(6.5f, 11.5f) * scaleFactor),
                new Vector3(3.0f, 0.25f, 1f) * scaleFactor,
                Random.Range(0.22f, 0.32f),
                col
            ));
        }

        // 4. Chunky retro pixel sparks fanning out
        for (int i = 0; i < afterburnerSparkCount; i++)
        {
            float spread = Random.Range(-65f, 65f);
            float rad = (baseAngle + spread) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            Color col = (i % 3 == 0)
                ? new Color(1f, 0.98f, 0.72f, 1f)
                : (i % 2 == 0)
                    ? new Color(1f, 0.75f, 0.18f, 0.95f)
                    : new Color(1f, 0.28f, 0.06f, 0.95f);

            SpriteRenderer sr = GetAfterburnerSprite(cachedAfterburnerSpark, afterburnerSortingOrder);
            sr.transform.position = pos + Random.insideUnitCircle * (0.2f * scaleFactor);
            sr.transform.rotation = Quaternion.identity;
            sr.transform.localScale = Vector3.one * (Random.Range(0.45f, 0.85f) * scaleFactor);
            sr.color = col;
            sr.gameObject.SetActive(true);

            StartCoroutine(AnimateAfterburner(
                sr,
                dir * (Random.Range(4.5f, 10.5f) * scaleFactor),
                Vector3.one * (0.08f * scaleFactor),
                Random.Range(0.24f, 0.38f),
                col
            ));
        }
    }

    private static SpriteRenderer GetAfterburnerSprite(Sprite sprite, int sortingOrder)
    {
        SpriteRenderer sr;
        if (afterburnerPool.Count > 0)
        {
            sr = afterburnerPool.Dequeue();
        }
        else
        {
            GameObject go = new GameObject("AfterburnerFX");
            go.transform.SetParent(afterburnerContainer, false);
            go.SetActive(false);
            sr = go.AddComponent<SpriteRenderer>();
        }

        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    private static IEnumerator AnimateAfterburner(
        SpriteRenderer sr,
        Vector2 velocity,
        Vector3 endScale,
        float duration,
        Color startColor)
    {
        Vector3 startScale = sr.transform.localScale;
        float t = 0f;

        while (t < duration && sr != null && sr.gameObject.activeSelf)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / duration);
            float ease = 1f - Mathf.Pow(1f - p, 2f);
            sr.transform.position += (Vector3)(velocity * Time.deltaTime);
            velocity *= Mathf.Clamp01(1f - 6f * Time.deltaTime);
            sr.transform.localScale = Vector3.Lerp(startScale, endScale, ease);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, p * p));
            yield return null;
        }

        if (sr != null)
        {
            sr.gameObject.SetActive(false);
            afterburnerPool.Enqueue(sr);
        }
    }

    private static void EnsureAfterburnerAssets()
    {
        if (afterburnerContainer == null)
        {
            GameObject container = new GameObject("AfterburnerPool");
            afterburnerContainer = container.transform;
        }

        if (cachedAfterburnerStreak == null)
        {
            const int w = 16;
            const int h = 8;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float normX = x / (float)(w - 1);
                    float distY = Mathf.Abs(y - (h - 1) * 0.5f) / ((h - 1) * 0.5f);
                    float a = distY <= (1f - normX * 0.8f) ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedAfterburnerStreak = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.15f, 0.5f), 16f);
        }

        if (cachedAfterburnerSpark == null)
        {
            const int size = 4;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedAfterburnerSpark = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 8f);
        }

        if (cachedAfterburnerRing == null)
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
            cachedAfterburnerRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }
    }
}