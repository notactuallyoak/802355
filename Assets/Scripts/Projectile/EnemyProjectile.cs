using System.Collections.Generic;
using UnityEngine;

public class EnemyProjectile : MonoBehaviour
{
    public static readonly List<EnemyProjectile> Active = new();

    [Header("Despawn Juice")]
    [SerializeField] private float despawnShrinkDuration = 0.09f; // Very fast shrink
    [SerializeField] private bool slowDownWhileShrinking = true;

    private Vector2 dir;
    private float speed;
    private float damage;
    private float life;
    private float hitRadius;
    private PlayerController player;

    private Vector3 baseScale;
    private bool isDespawning;
    private float shrinkTimer;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    public void Init(
        Vector2 origin,
        Vector2 direction,
        float speed,
        float damage,
        float lifetime,
        float hitRadius,
        PlayerController player)
    {
        transform.position = origin;
        transform.localScale = baseScale;
        isDespawning = false;
        shrinkTimer = 0f;

        dir = direction.normalized;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        this.speed = speed;
        this.damage = damage;
        life = lifetime;
        this.hitRadius = hitRadius;
        this.player = player;
    }

    private void OnEnable() => Active.Add(this);
    private void OnDisable() => Active.Remove(this);

    private void Update()
    {
        float dt = Time.deltaTime;

        if (isDespawning)
        {
            shrinkTimer += dt;
            float t = Mathf.Clamp01(shrinkTimer / Mathf.Max(0.01f, despawnShrinkDuration));

            if (slowDownWhileShrinking)
                transform.position += (Vector3)(dir * (speed * (1f - t) * 0.35f * dt));

            transform.localScale = Vector3.Lerp(baseScale, Vector3.zero, t * t);

            if (t >= 1f)
                ReturnToPool();

            return;
        }

        transform.position += (Vector3)(dir * (speed * dt));

        life -= dt;
        if (life <= 0f)
        {
            Despawn();
            return;
        }

        if (player != null && player.gameObject.activeInHierarchy)
        {
            Vector2 diff = (Vector2)transform.position - (Vector2)player.transform.position;
            float r = hitRadius + 0.2f; // 0.2f is player hitbox size
            if (diff.sqrMagnitude <= r * r)
            {
                player.TakeDamage(damage);
                Despawn();
            }
        }
    }

    public void Despawn()
    {
        if (isDespawning) return;

        if (despawnShrinkDuration <= 0f)
        {
            ReturnToPool();
            return;
        }

        isDespawning = true;
        shrinkTimer = 0f;
    }

    private void ReturnToPool()
    {
        isDespawning = false;
        transform.localScale = baseScale;

        if (ObjectPoolManager.Instance != null)
            ObjectPoolManager.Instance.Despawn(gameObject);
        else
            gameObject.SetActive(false);
    }

    public static void ClearAll()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Active[i].Despawn();
        }
    }
}