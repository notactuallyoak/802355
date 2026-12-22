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

    [Header("Performance")]
    [SerializeField, Min(1)] protected int aiUpdateInterval = 4;

    public float HitRadius => hitRadius;

    private static int spawnOffsetCounter;
    private int aiFrameOffset;

    protected float currentHp;
    private Vector2 knockbackVelocity;
    private Vector2 cachedSeparation;
    private SpriteRenderer spriteRenderer;

    protected virtual void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    protected virtual void OnEnable()
    {
        currentHp = maxHp;
        knockbackVelocity = Vector2.zero;
        cachedSeparation = Vector2.zero;

        int id = spawnOffsetCounter++;
        int interval = Mathf.Max(1, aiUpdateInterval);
        aiFrameOffset = id % interval;

        // Prevent Z-fighting / flickering when sprites overlap
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = id & 1023;
        }

        if (EnemyManager.Instance != null) EnemyManager.Instance.Register(this);
    }

    protected virtual void OnDisable()
    {
        if (EnemyManager.Instance != null) EnemyManager.Instance.Unregister(this);
    }

    public void Tick(int enemyIndex, Vector2 playerPos, PlayerController player, float playerHitRadius, float dt)
    {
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

        // Pure math contact damage check
        if (player != null)
        {
            float combinedRadius = hitRadius + playerHitRadius;
            float sqrDist = ((Vector2)transform.position - playerPos).sqrMagnitude;
            if (sqrDist <= combinedRadius * combinedRadius)
            {
                player.TakeDamage(contactDamage);
            }
        }
    }

    protected abstract void OnTick(Vector2 playerPos, float dt, bool updateAI);

    public virtual void TakeDamage(float damage, Vector2 knockback)
    {
        if (!gameObject.activeSelf) return;

        currentHp -= damage;
        knockbackVelocity += knockback;

        if (currentHp <= 0f)
        {
            Die();
        }
    }

    protected virtual void Die()
    {
        // TODO: Drop EXP gem here later
        ObjectPoolManager.Instance.Despawn(gameObject);
    }
}