using UnityEngine;

public class CoreBoss : EnemyShooterBase
{
    [Header("Core Boss")]
    [SerializeField] private GameObject projectilePrefabB;
    [SerializeField] private float ringASpeed = 4.8f;
    [SerializeField] private float ringBSpeed = 3.6f;
    [SerializeField] private int bulletsPerRing = 14;
    [SerializeField] private float ringCooldown = 2.0f;
    [SerializeField] private float ringSpinStep = 12f;
    [SerializeField] private GameObject minionPrefab;
    [SerializeField] private int minionsPerSummon = 4;
    [SerializeField] private float summonCooldown = 9f;
    [SerializeField] private float telegraphDuration = 0.45f;
    [SerializeField] private float telegraphIntensity = 0.14f;

    private float ringTimer;
    private float summonTimer;
    private float angleA;
    private float angleB;
    private bool telegraphed;

    private static PlayerController cachedPlayerB;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 10f;
        projectileDamage = 6f;
        ringTimer = 1.5f;
        summonTimer = 5f;
        telegraphed = false;
        if (cachedPlayerB == null)
            cachedPlayerB = FindAnyObjectByType<PlayerController>();
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude > 4f)
            transform.position += (Vector3)(toPlayer.normalized * (moveSpeed * dt));

        ringTimer -= dt;
        if (!telegraphed && ringTimer <= telegraphDuration)
        {
            StartTelegraph(telegraphDuration, telegraphIntensity);
            telegraphed = true;
        }

        if (ringTimer <= 0f)
        {
            float step = 360f / bulletsPerRing;
            for (int i = 0; i < bulletsPerRing; i++)
            {
                FireBullet(Rotate(Vector2.right, angleA + i * step), ringASpeed, projectileDamage);
                FireBulletB(Rotate(Vector2.right, angleB + i * step), ringBSpeed, projectileDamage);
            }
            angleA += ringSpinStep;
            angleB -= ringSpinStep;
            ringTimer = ringCooldown;
            telegraphed = false;
        }

        summonTimer -= dt;
        if (summonTimer <= 0f && minionPrefab != null)
        {
            for (int i = 0; i < minionsPerSummon; i++)
            {
                Vector2 offset = Rotate(Vector2.right, i * (360f / minionsPerSummon)) * 1.8f;
                Vector2 spawnPos = (Vector2)transform.position + offset;
                if (ObjectPoolManager.Instance != null)
                    ObjectPoolManager.Instance.Spawn(minionPrefab, spawnPos, Quaternion.identity);
                else
                    Instantiate(minionPrefab, spawnPos, Quaternion.identity);
            }
            summonTimer = summonCooldown;
        }
    }

    private void FireBulletB(Vector2 dir, float speed, float dmg)
    {
        GameObject prefab = projectilePrefabB != null ? projectilePrefabB : projectilePrefab;
        if (prefab == null) return;

        if (cachedPlayerB == null)
            cachedPlayerB = FindAnyObjectByType<PlayerController>();

        GameObject go = ObjectPoolManager.Instance != null
            ? ObjectPoolManager.Instance.Spawn(prefab, transform.position, Quaternion.identity)
            : Instantiate(prefab, transform.position, Quaternion.identity);

        if (go != null && go.TryGetComponent(out EnemyProjectile proj))
        {
            proj.Init(
                transform.position,
                dir,
                speed,
                dmg,
                projectileLifetime,
                projectileRadius,
                cachedPlayerB
            );
        }
    }
}