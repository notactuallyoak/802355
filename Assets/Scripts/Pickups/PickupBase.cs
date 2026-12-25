using UnityEngine;

public abstract class PickupBase : MonoBehaviour
{
    [Header("Pickup Motion")]
    [SerializeField] protected float magnetRadius = 2.6f;
    [SerializeField] protected float collectRadius = 0.55f;
    [SerializeField] protected float pullSpeed = 13f;
    [SerializeField] protected float popDrag = 6f;

    [Header("Lifetime (0 = Never Despawn)")]
    [SerializeField] protected float lifetime = 25f;

    protected static PlayerStats playerStats;
    protected static Transform playerTransform;
    protected static PlayerController playerController;

    private Vector2 velocity;
    private bool magnetized;
    private float lifeTimer;

    protected void ForceMagnet() => magnetized = true;

    public void Launch(Vector2 popVelocity)
    {
        velocity = popVelocity;
        magnetized = false;
        lifeTimer = lifetime;
    }

    protected virtual void OnEnable()
    {
        velocity = Vector2.zero;
        magnetized = false;
        lifeTimer = lifetime;

        if (playerController == null)
        {
            playerController = FindFirstObjectByType<PlayerController>();
            if (playerController != null)
            {
                playerTransform = playerController.transform;
                playerStats = playerController.GetComponent<PlayerStats>();
            }
        }
    }

    protected virtual void Update()
    {
        float dt = Time.deltaTime;

        if (lifetime > 0f)
        {
            lifeTimer -= dt;
            if (lifeTimer <= 0f)
            {
                Despawn();
                return;
            }
        }

        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
            return;

        Vector2 pos = transform.position;
        Vector2 toPlayer = (Vector2)playerTransform.position - pos;
        float sqrDist = toPlayer.sqrMagnitude;

        if (sqrDist <= collectRadius * collectRadius)
        {
            OnCollected(playerController);
            Despawn();
            return;
        }

        float effectiveMagnetRadius = playerStats != null ? playerStats.pickupRadius : magnetRadius;
        if (!magnetized && sqrDist <= effectiveMagnetRadius * effectiveMagnetRadius)
            magnetized = true;

        if (magnetized)
        {
            float dist = Mathf.Sqrt(sqrDist);
            Vector2 dir = dist > 0.001f ? toPlayer / dist : Vector2.zero;
            pos += dir * (pullSpeed * dt);
        }
        else if (velocity.sqrMagnitude > 0.01f)
        {
            pos += velocity * dt;
            velocity = Vector2.Lerp(velocity, Vector2.zero, popDrag * dt);
        }

        if (ArenaBounds.Instance != null)
            pos = ArenaBounds.Instance.ClampPosition(pos, 0.4f);

        transform.position = pos;
    }

    protected abstract void OnCollected(PlayerController player);

    protected void Despawn()
    {
        if (ObjectPoolManager.Instance != null)
            ObjectPoolManager.Instance.Despawn(gameObject);
        else
            Destroy(gameObject);
    }
}