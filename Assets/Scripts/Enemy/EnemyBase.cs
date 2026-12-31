using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class EnemyBase : MonoBehaviour
{
    [Header("Base Stats")]
    [SerializeField] protected float maxHp = 5f;
    [SerializeField] protected float moveSpeed = 3f;
    [SerializeField] protected float contactDamage = 1f;
    [SerializeField] protected float hitRadius = 0.45f;

    [Header("Separation")]
    [SerializeField] protected bool useSeparation = true;
    [SerializeField] protected float separationRadius = 0.85f;
    [SerializeField] protected float separationStrength = 3.5f;

    [Header("Hit Flash & Juice")]
    [SerializeField] protected float flashDuration = 0.06f;
    [SerializeField] protected float deathShakeIntensity = 0.06f;
    [SerializeField] protected float deathShakeDuration = 0.07f;

    [Header("Damage Popup")]
    [SerializeField] protected GameObject damagePopupPrefab;
    [SerializeField] protected Vector3 damagePopupOffset = new Vector3(0f, 0.35f, 0f);
    [SerializeField] protected Color damagePopupColor = Color.white;

    [Header("Spawn Effect")]
    [SerializeField] private float spawnDuration = 0.25f;
    [SerializeField] private bool useSpawnOvershoot = true;

    [Header("Performance")]
    [SerializeField, Min(1)] protected int aiUpdateInterval = 4;

    [System.Serializable]
    public struct PickupDrop
    {
        public GameObject prefab;
        [Range(0f, 100f)] public float chancePercent;
    }

    [Header("Drops")]
    [SerializeField] protected GameObject expGemPrefab;
    [SerializeField] protected int expValue = 1;
    [SerializeField] protected PickupDrop[] specialDrops;

    [SerializeField] protected GameObject creditPrefab;
    [SerializeField] protected int creditValue = 1;
    [SerializeField, Range(0f, 100f)] protected float creditDropChance = 15f;

    [Header("Attack Telegraph")]
    [SerializeField] protected float defaultTelegraphDuration = 0.30f;
    [SerializeField] protected float defaultTelegraphIntensity = 0.14f;

    private float activeTelegraphTimer;
    private float activeTelegraphDuration;
    private float activeTelegraphIntensity;
    private Vector3 lastTelegraphOffset;

    private float spawnTimer;
    private Vector3 baseScale;

    public float HitRadius => hitRadius;

    private static int spawnOffsetCounter;
    private static Material sharedFlashMaterial;

    // Self-contained pooled death burst FX
    private static Sprite cachedBurstRingSprite;
    private static Sprite cachedBurstDotSprite;
    private static readonly Queue<SpriteRenderer> ringPool = new Queue<SpriteRenderer>();
    private static readonly Queue<SpriteRenderer> dotPool = new Queue<SpriteRenderer>();
    private static Transform burstPoolContainer;
    private static MonoBehaviour burstRunner;

    private int aiFrameOffset;
    protected float currentHp;
    private Vector2 knockbackVelocity;
    private Vector2 cachedSeparation;

    private SpriteRenderer spriteRenderer;
    private Material defaultMaterial;
    private float flashTimer;

    private float baseMoveSpeed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        spawnOffsetCounter = 0;
        sharedFlashMaterial = null;
        cachedBurstRingSprite = null;
        cachedBurstDotSprite = null;
        ringPool.Clear();
        dotPool.Clear();
        burstPoolContainer = null;
        burstRunner = null;
    }

    protected virtual void Awake()
    {
        baseMoveSpeed = moveSpeed;
        baseScale = transform.localScale;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
            defaultMaterial = spriteRenderer.sharedMaterial;

        if (sharedFlashMaterial == null)
        {
            Shader flashShader = Shader.Find("GUI/Text Shader");
            if (flashShader != null)
            {
                sharedFlashMaterial = new Material(flashShader)
                {
                    color = Color.white
                };
            }
        }
    }

    protected virtual void OnEnable()
    {
        moveSpeed = baseMoveSpeed;
        currentHp = maxHp;
        knockbackVelocity = Vector2.zero;
        cachedSeparation = Vector2.zero;
        flashTimer = 0f;

        int id = spawnOffsetCounter++;
        int interval = Mathf.Max(1, aiUpdateInterval);
        aiFrameOffset = id % interval;

        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = id & 1023;
            spriteRenderer.sharedMaterial = defaultMaterial;
        }

        if (EnemyManager.Instance != null) EnemyManager.Instance.Register(this);

        activeTelegraphTimer = 0f;
        lastTelegraphOffset = Vector3.zero;

        spawnTimer = spawnDuration;
        transform.localScale = spawnDuration > 0f ? Vector3.zero : baseScale;
    }

    protected virtual void OnDisable()
    {
        if (spriteRenderer != null && defaultMaterial != null)
            spriteRenderer.sharedMaterial = defaultMaterial;

        if (EnemyManager.Instance != null) EnemyManager.Instance.Unregister(this);

        if (lastTelegraphOffset.sqrMagnitude > 0f)
        {
            transform.position -= lastTelegraphOffset;
            lastTelegraphOffset = Vector3.zero;
        }

        spawnTimer = 0f;
        transform.localScale = baseScale;
    }

    public void Tick(int enemyIndex, Vector2 playerPos, PlayerController player, float playerHitRadius, float dt)
    {
        if (dt <= 0f) return;

        if (lastTelegraphOffset.sqrMagnitude > 0f)
        {
            transform.position -= lastTelegraphOffset;
            lastTelegraphOffset = Vector3.zero;
        }

        if (flashTimer > 0f)
        {
            flashTimer -= dt;
            if (flashTimer <= 0f && spriteRenderer != null)
                spriteRenderer.sharedMaterial = defaultMaterial;
        }

        if (knockbackVelocity.sqrMagnitude > 0.01f)
        {
            transform.position += (Vector3)(knockbackVelocity * dt);
            knockbackVelocity = Vector2.Lerp(knockbackVelocity, Vector2.zero, 10f * dt);
        }

        int interval = Mathf.Max(1, aiUpdateInterval);
        bool updateAI = ((Time.frameCount + aiFrameOffset) % interval == 0);

        if (useSeparation && updateAI && EnemyManager.Instance != null)
        {
            cachedSeparation = EnemyManager.Instance.ComputeSeparation(enemyIndex, transform.position, separationRadius);
        }

        OnTick(playerPos, dt, updateAI);

        if (useSeparation && cachedSeparation.sqrMagnitude > 0.0001f)
        {
            transform.position += (Vector3)(cachedSeparation * (separationStrength * dt));
        }

        // Keep enemies inside the arena walls
        if (ArenaBounds.Instance != null)
        {
            Vector2 clamped = ArenaBounds.Instance.ClampPosition(transform.position, hitRadius);
            transform.position = new Vector3(clamped.x, clamped.y, transform.position.z);
        }

        if (player != null)
        {
            float combinedRadius = hitRadius + playerHitRadius;
            float sqrDist = ((Vector2)transform.position - playerPos).sqrMagnitude;
            if (sqrDist <= combinedRadius * combinedRadius)
            {
                player.TakeDamage(contactDamage);
            }
        }

        float scaleMultiplier = 1f;

        if (spawnTimer > 0f)
        {
            spawnTimer -= dt;
            float t = 1f - Mathf.Clamp01(spawnTimer / Mathf.Max(0.01f, spawnDuration));

            if (useSpawnOvershoot)
            {
                // Stronger Ease-Out Back: shoots up to ~1.35x then snaps back to 1.0x
                const float c1 = 3.2f;
                const float c3 = c1 + 1f;
                float p = t - 1f;
                scaleMultiplier = 1f + c3 * p * p * p + c1 * p * p;
            }
            else
            {
                // Fast Ease-Out Expo curve (clearly curved, not linear)
                scaleMultiplier = t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
            }
        }

        if (activeTelegraphTimer > 0f)
        {
            activeTelegraphTimer -= dt;
            float progress = 1f - Mathf.Clamp01(activeTelegraphTimer / Mathf.Max(0.01f, activeTelegraphDuration));

            float amp = activeTelegraphIntensity * (0.7f + 0.6f * progress);
            Vector2 jitter = Random.insideUnitCircle.normalized * amp;
            lastTelegraphOffset = new Vector3(jitter.x, jitter.y, 0f);
            transform.position += lastTelegraphOffset;

            scaleMultiplier *= (1f + 0.15f * progress);
        }

        transform.localScale = baseScale * scaleMultiplier;
    }

    protected abstract void OnTick(Vector2 playerPos, float dt, bool updateAI);

    public virtual void TakeDamage(float damage, Vector2 knockback)
    {
        if (!gameObject.activeSelf) return;

        currentHp -= damage;
        knockbackVelocity += knockback;

        // damage popup
        if (damagePopupPrefab != null && ObjectPoolManager.Instance != null)
        {
            Vector3 spawnPos = transform.position + damagePopupOffset;
            GameObject popObj = ObjectPoolManager.Instance.Spawn(damagePopupPrefab, spawnPos, Quaternion.identity);
            if (popObj != null && popObj.TryGetComponent(out DamagePopup popup))
            {
                popup.Setup(damage, damagePopupColor);
            }
        }

        if (spriteRenderer != null && sharedFlashMaterial != null)
        {
            spriteRenderer.sharedMaterial = sharedFlashMaterial;
            flashTimer = flashDuration;
        }

        if (currentHp <= 0f)
        {
            Die();
        }
    }

    protected virtual void Die()
    {
        // Always drop EXP gem
        if (expGemPrefab != null && ObjectPoolManager.Instance != null)
        {
            GameObject gemObj = ObjectPoolManager.Instance.Spawn(expGemPrefab, transform.position, Quaternion.identity);
            if (gemObj != null && gemObj.TryGetComponent(out ExpGem gem))
            {
                Vector2 pop = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.5f);
                gem.Setup(expValue, pop);
            }
        }

        // Coin Drop
        if (creditPrefab != null && ObjectPoolManager.Instance != null && Random.Range(0f, 100f) <= creditDropChance)
        {
            GameObject coinObj = ObjectPoolManager.Instance.Spawn(creditPrefab, transform.position, Quaternion.identity);
            if (coinObj != null && coinObj.TryGetComponent(out CreditPickup coin))
            {
                Vector2 pop = Random.insideUnitCircle.normalized * Random.Range(1.3f, 2.6f);
                coin.Setup(creditValue, pop);
            }
        }

        // Optional roll for special pickups (Heal / Magnet / Bomb / Chest)
        if (specialDrops != null && ObjectPoolManager.Instance != null)
        {
            for (int i = 0; i < specialDrops.Length; i++)
            {
                var drop = specialDrops[i];
                if (drop.prefab == null) continue;

                if (Random.Range(0f, 100f) <= drop.chancePercent)
                {
                    GameObject pObj = ObjectPoolManager.Instance.Spawn(drop.prefab, transform.position, Quaternion.identity);
                    if (pObj != null && pObj.TryGetComponent(out PickupBase pickup))
                    {
                        Vector2 pop = Random.insideUnitCircle.normalized * Random.Range(1.5f, 3.0f);
                        pickup.Launch(pop);
                    }
                    break; // Max 1 special pickup per enemy
                }
            }
        }

        // Self-contained pooled death burst matched to enemy color
        Color burstColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
        float burstSize = Mathf.Max(baseScale.x, baseScale.y);
        SpawnDeathBurst(transform.position, burstColor, burstSize);

        if (CameraShake.Instance != null && deathShakeIntensity > 0f)
            CameraShake.Instance.Shake(deathShakeIntensity, deathShakeDuration);

        ObjectPoolManager.Instance.Despawn(gameObject);
    }

    protected void StartTelegraph(float duration = -1f, float intensity = -1f)
    {
        activeTelegraphDuration = duration > 0f ? duration : defaultTelegraphDuration;
        activeTelegraphIntensity = intensity > 0f ? intensity : defaultTelegraphIntensity;
        activeTelegraphTimer = activeTelegraphDuration;
    }

    public virtual void ApplyDifficultyScaling(float hpMultiplier, float speedMultiplier)
    {
        currentHp = maxHp * Mathf.Max(0.1f, hpMultiplier);
        moveSpeed = baseMoveSpeed * Mathf.Max(0.1f, speedMultiplier);
    }

    private static void SpawnDeathBurst(Vector2 pos, Color color, float baseSize)
    {
        EnsureBurstAssets();
        if (burstRunner == null) return;

        // Subtle, semi-transparent ring behind bullets
        Color ringColor = new Color(color.r, color.g, color.b, 0.35f);
        SpriteRenderer ring = ringPool.Count > 0 ? ringPool.Dequeue() : CreatePooledSprite("DeathRing", cachedBurstRingSprite);
        ring.transform.position = pos;
        ring.color = ringColor;
        ring.sortingOrder = -1;
        ring.gameObject.SetActive(true);
        burstRunner.StartCoroutine(AnimateRing(ring, baseSize * 0.5f, baseSize * 1.6f, 0.14f, ringColor));

        // 3 small, fast-fading sparks
        Color sparkColor = new Color(color.r, color.g, color.b, 0.55f);
        for (int i = 0; i < 3; i++)
        {
            float angle = (i * 120f + Random.Range(-25f, 25f)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            SpriteRenderer dot = dotPool.Count > 0 ? dotPool.Dequeue() : CreatePooledSprite("DeathSpark", cachedBurstDotSprite);
            dot.transform.position = pos;
            dot.transform.localScale = Vector3.one * 0.10f;
            dot.color = sparkColor;
            dot.sortingOrder = -1;
            dot.gameObject.SetActive(true);
            burstRunner.StartCoroutine(AnimateSpark(dot, dir * Random.Range(1.8f, 3.2f) * baseSize, sparkColor, 0.16f));
        }
    }

    private static SpriteRenderer CreatePooledSprite(string name, Sprite sprite)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(burstPoolContainer, false);
        go.SetActive(false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        return sr;
    }

    private static IEnumerator AnimateRing(SpriteRenderer sr, float startScale, float endScale, float duration, Color color)
    {
        float t = 0f;
        while (t < duration && sr != null)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / duration);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            float s = Mathf.Lerp(startScale, endScale, ease);
            sr.transform.localScale = new Vector3(s, s, 1f);
            sr.color = new Color(color.r, color.g, color.b, Mathf.Lerp(color.a, 0f, p));
            yield return null;
        }
        if (sr != null)
        {
            sr.gameObject.SetActive(false);
            ringPool.Enqueue(sr);
        }
    }

    private static IEnumerator AnimateSpark(SpriteRenderer sr, Vector2 velocity, Color color, float duration)
    {
        float t = 0f;
        while (t < duration && sr != null)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / duration);
            sr.transform.position += (Vector3)(velocity * Time.deltaTime);
            velocity *= Mathf.Clamp01(1f - 5f * Time.deltaTime);
            sr.transform.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.02f, p);
            sr.color = new Color(color.r, color.g, color.b, 1f - p);
            yield return null;
        }
        if (sr != null)
        {
            sr.gameObject.SetActive(false);
            dotPool.Enqueue(sr);
        }
    }

    private static void EnsureBurstAssets()
    {
        if (burstPoolContainer == null)
        {
            GameObject container = new GameObject("EnemyDeathBurstPool");
            burstPoolContainer = container.transform;
            burstRunner = EnemyManager.Instance != null ? (MonoBehaviour)EnemyManager.Instance : CameraShake.Instance;
        }

        if (cachedBurstRingSprite == null)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, (d >= center - 5f && d <= center - 1f) ? 1f : 0f));
                }
            }
            tex.Apply();
            cachedBurstRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        if (cachedBurstDotSprite == null)
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, d <= center ? 1f : 0f));
                }
            }
            tex.Apply();
            cachedBurstDotSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }
    }
}