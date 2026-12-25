using UnityEngine;

public abstract class EnemyShooterBase : EnemyBase
{
    [Header("Shooting")]
    [SerializeField] protected GameObject projectilePrefab;
    [SerializeField] protected float projectileSpeed = 6f;
    [SerializeField] protected float projectileDamage = 3f;
    [SerializeField] protected float projectileLifetime = 5f;
    [SerializeField] protected float projectileRadius = 0.18f;

    private static PlayerController cachedPlayer;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (cachedPlayer == null)
            cachedPlayer = FindAnyObjectByType<PlayerController>();
    }

    protected void FaceDirection(Vector2 dir)
    {
        if (dir.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    protected void FireBullet(Vector2 dir, float speedOverride = -1f, float dmgOverride = -1f)
    {
        if (projectilePrefab == null) return;

        if (cachedPlayer == null)
            cachedPlayer = FindAnyObjectByType<PlayerController>();

        GameObject go = ObjectPoolManager.Instance != null
            ? ObjectPoolManager.Instance.Spawn(projectilePrefab, transform.position, Quaternion.identity)
            : Instantiate(projectilePrefab, transform.position, Quaternion.identity);

        if (go != null && go.TryGetComponent(out EnemyProjectile proj))
        {
            proj.Init(
                transform.position,
                dir,
                speedOverride > 0f ? speedOverride : projectileSpeed,
                dmgOverride > 0f ? dmgOverride : projectileDamage,
                projectileLifetime,
                projectileRadius,
                cachedPlayer
            );
        }
    }

    protected static Vector2 Rotate(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(rad);
        float s = Mathf.Sin(rad);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}