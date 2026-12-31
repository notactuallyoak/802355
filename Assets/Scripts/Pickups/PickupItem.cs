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

    [Header("Pulse Visual")]
    [SerializeField] private float pulseSpeed = 5f;
    [SerializeField] private float pulseAmount = 0.1f;

    private Vector3 baseScale;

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
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        transform.localScale = baseScale;
    }

    protected override void Update()
    {
        base.Update();

        float s = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        transform.localScale = baseScale * s;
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
                // Tag not defined yet; skip tag lookup so enemies still take EMP damage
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

    private static void SpawnEmpRing(Vector2 center)
    {
        MonoBehaviour runner = CameraShake.Instance != null ? (MonoBehaviour)CameraShake.Instance : EnemyManager.Instance;
        if (runner == null) return;

        if (cachedEmpRingSprite == null)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, (d >= c - 5f && d <= c - 1f) ? 1f : 0f));
                }
            }
            tex.Apply();
            cachedEmpRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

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