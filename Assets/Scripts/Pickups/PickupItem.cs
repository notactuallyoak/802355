using System;
using System.Collections;
using UnityEngine;

public class PickupItem : PickupBase
{
    public enum PickupType
    {
        Heal,           // +5 HP immediately
        Invincible,     // 100% invulnerable for 5s
        Overdrive,      // 2x fire rate + instant dash cooldown reset for 8s
        EMP,            // Clear all enemy bullets + deal player's current damage to all enemies
        Magnet,         // Pull all EXP gems and credits immediately
        Chest           // Trigger free upgrade / chest roll
    }

    public static event Action<float> OnHealCollected;
    public static event Action<float> OnInvincibleCollected;
    public static event Action<float, float> OnOverdriveCollected;
    public static event Action OnEmpClearBullets;
    public static event Action OnMagnetCollected;
    public static event Action OnChestCollected;

    [Header("Pickup Effect")]
    [SerializeField] private PickupType pickupType = PickupType.Heal;

    [Header("Values")]
    [SerializeField] private float healAmount = 5f;
    [SerializeField] private float invincibleDuration = 5f;
    [SerializeField] private float overdriveFireRateMultiplier = 2f;
    [SerializeField] private float overdriveDuration = 8f;

    [Header("EMP Juice")]
    [SerializeField] private float empDamageMultiplier = 1f;
    [SerializeField] private float empShakeIntensity = 0.55f;
    [SerializeField] private float empShakeDuration = 0.38f;
    [SerializeField] private string enemyBulletTag = "EnemyBullet";

    [Header("Pulse & Clarity Visuals")]
    [SerializeField] private float pulseSpeed = 4f;
    [SerializeField] private float pulseAmount = 0.08f;
    [SerializeField] private bool showClarityHalo = true;
    [SerializeField] private float haloScale = 1.2f;
    [SerializeField] private float beaconCycleSpeed = 0.9f;

    private Vector3 baseScale;
    private SpriteRenderer spriteRenderer;
    private SpriteRenderer haloRing;
    private SpriteRenderer beaconRing;
    private Color clarityColor;
    private float beaconPhase;

    private static Sprite cachedEmpRingSprite;
    private static SpriteRenderer pooledEmpRing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEmpPool()
    {
        cachedEmpRingSprite = null;
        pooledEmpRing = null;
    }

    private void Awake()
    {
        baseScale = transform.localScale;
        spriteRenderer = GetComponent<SpriteRenderer>();
        clarityColor = GetClarityColor(pickupType);

        if (showClarityHalo)
            SetupClarityRings();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        transform.localScale = baseScale;
        beaconPhase = UnityEngine.Random.value;

        if (showClarityHalo)
        {
            clarityColor = GetClarityColor(pickupType);
            SetupClarityRings();
            if (haloRing != null) haloRing.gameObject.SetActive(true);
            if (beaconRing != null) beaconRing.gameObject.SetActive(true);
        }
    }

    protected void OnDisable()
    {
        if (haloRing != null) haloRing.gameObject.SetActive(false);
        if (beaconRing != null) beaconRing.gameObject.SetActive(false);
    }

    protected override void Update()
    {
        base.Update();

        float s = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        transform.localScale = baseScale * s;

        if (showClarityHalo && beaconRing != null && haloRing != null)
        {
            bool isChest = pickupType == PickupType.Chest;

            if (isChest)
            {
                float haloPulse = haloScale * (0.97f + 0.04f * Mathf.Sin(Time.time * pulseSpeed * 0.8f));
                haloRing.transform.localScale = new Vector3(haloPulse, haloPulse, 1f);
                haloRing.color = new Color(clarityColor.r, clarityColor.g, clarityColor.b, 0.35f);

                beaconRing.gameObject.SetActive(true);
                beaconPhase = Mathf.Repeat(beaconPhase + Time.deltaTime * beaconCycleSpeed, 1f);
                float bScale = Mathf.Lerp(haloScale * 0.95f, haloScale * 1.45f, beaconPhase);
                beaconRing.transform.localScale = new Vector3(bScale, bScale, 1f);
                beaconRing.color = new Color(clarityColor.r, clarityColor.g, clarityColor.b, (1f - beaconPhase) * 0.25f);
            }
            else
            {
                // Barely-there static tint ring, no expanding beacon
                haloRing.transform.localScale = new Vector3(haloScale * 0.8f, haloScale * 0.8f, 1f);
                haloRing.color = new Color(clarityColor.r, clarityColor.g, clarityColor.b, 0.08f);
                beaconRing.gameObject.SetActive(false);
            }
        }
    }

    private void SetupClarityRings()
    {
        EnsureRingSprite();
        int order = spriteRenderer != null ? spriteRenderer.sortingOrder - 1 : 9;

        if (haloRing == null)
        {
            GameObject go = new GameObject("PickupHaloRing");
            go.transform.SetParent(transform, false);
            haloRing = go.AddComponent<SpriteRenderer>();
            haloRing.sprite = cachedEmpRingSprite;
        }
        haloRing.sortingOrder = order;

        if (beaconRing == null)
        {
            GameObject go = new GameObject("PickupBeaconRing");
            go.transform.SetParent(transform, false);
            beaconRing = go.AddComponent<SpriteRenderer>();
            beaconRing.sprite = cachedEmpRingSprite;
        }
        beaconRing.sortingOrder = order - 1;
    }

    private static Color GetClarityColor(PickupType type)
    {
        switch (type)
        {
            case PickupType.Heal:       return new Color(0.25f, 1.00f, 0.40f, 1f); // Green
            case PickupType.Invincible: return new Color(0.25f, 0.95f, 1.00f, 1f); // Cyan
            case PickupType.Overdrive:  return new Color(1.00f, 0.58f, 0.15f, 1f); // Orange
            case PickupType.EMP:        return new Color(0.55f, 0.85f, 1.00f, 1f); // Electric Blue
            case PickupType.Magnet:     return new Color(0.95f, 0.35f, 1.00f, 1f); // Magenta
            case PickupType.Chest:      return new Color(1.00f, 0.86f, 0.20f, 1f); // Gold
            default:                    return Color.white;
        }
    }

    protected override void OnCollected(PlayerController player)
    {
        switch (pickupType)
        {
            case PickupType.Heal:
                OnHealCollected?.Invoke(healAmount);
                break;

            case PickupType.Invincible:
                OnInvincibleCollected?.Invoke(invincibleDuration);
                break;

            case PickupType.Overdrive:
                OnOverdriveCollected?.Invoke(overdriveFireRateMultiplier, overdriveDuration);
                break;

            case PickupType.EMP:
                TriggerEMP(player);
                break;

            case PickupType.Magnet:
                ExpGem.MagnetAll();
                CreditPickup.MagnetAll();
                OnMagnetCollected?.Invoke();
                break;

            case PickupType.Chest:
                OnChestCollected?.Invoke();
                break;
        }
    }

    private void TriggerEMP(PlayerController player)
    {
        Vector2 center = player != null ? (Vector2)player.transform.position : Vector2.zero;

        float damage = 0f;
        if (player != null && player.TryGetComponent(out PlayerStats stats))
            damage = stats.baseDamage * empDamageMultiplier;

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(empShakeIntensity, empShakeDuration);

        SpawnEmpRing(center);
        OnEmpClearBullets?.Invoke();

        if (!string.IsNullOrEmpty(enemyBulletTag))
        {
            try
            {
                GameObject[] bullets = GameObject.FindGameObjectsWithTag(enemyBulletTag);
                for (int i = 0; i < bullets.Length; i++)
                {
                    if (bullets[i] == null || !bullets[i].activeInHierarchy) continue;

                    if (ObjectPoolManager.Instance != null)
                        ObjectPoolManager.Instance.Despawn(bullets[i]);
                    else
                        Destroy(bullets[i]);
                }
            }
            catch (UnityException)
            {
            }
        }

        EnemyBase[] enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyBase e = enemies[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;

            Vector2 offset = (Vector2)e.transform.position - center;
            Vector2 knockDir = offset.sqrMagnitude > 0.001f ? offset.normalized : Vector2.up;
            e.TakeDamage(damage, knockDir * 6f);
        }
    }

    private static void EnsureRingSprite()
    {
        if (cachedEmpRingSprite != null) return;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, (d >= c - 2.5f && d <= c - 1f) ? 1f : 0f));
            }
        }
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        cachedEmpRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
    }

    private static void SpawnEmpRing(Vector2 center)
    {
        MonoBehaviour runner = CameraShake.Instance != null ? (MonoBehaviour)CameraShake.Instance : EnemyManager.Instance;
        if (runner == null) return;

        EnsureRingSprite();

        if (pooledEmpRing == null)
        {
            GameObject go = new GameObject("EmpShockwaveRing");
            pooledEmpRing = go.AddComponent<SpriteRenderer>();
            pooledEmpRing.sprite = cachedEmpRingSprite;
            pooledEmpRing.sortingOrder = 100;
        }

        pooledEmpRing.transform.position = center;
        pooledEmpRing.gameObject.SetActive(true);
        runner.StartCoroutine(AnimateEmpRing(pooledEmpRing, 0.5f, 28f, 0.45f, new Color(0.75f, 0.96f, 1f, 0.85f)));
    }

    private static IEnumerator AnimateEmpRing(SpriteRenderer sr, float startScale, float endScale, float duration, Color color)
    {
        float t = 0f;
        while (t < duration && sr != null)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / duration);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            float s = Mathf.Lerp(startScale, endScale, ease);
            sr.transform.localScale = new Vector3(s, s, 1f);
            sr.color = new Color(color.r, color.g, color.b, Mathf.Lerp(color.a, 0f, p));
            yield return null;
        }
        if (sr != null)
            sr.gameObject.SetActive(false);
    }
}