using UnityEngine;

public class CoreBoss : EnemyShooterBase
{
    [Header("Core Boss")]
    [SerializeField] private int bulletsPerRing = 14;
    [SerializeField] private float ringCooldown = 2.0f;
    [SerializeField] private float ringSpinStep = 12f;
    [SerializeField] private GameObject minionPrefab;
    [SerializeField] private int minionsPerSummon = 4;
    [SerializeField] private float summonCooldown = 9f;

    private float ringTimer;
    private float summonTimer;
    private float angleA;
    private float angleB;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 10f;
        projectileDamage = 6f;
        ringTimer = 1.5f;
        summonTimer = 5f;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude > 4f)
            transform.position += (Vector3)(toPlayer.normalized * (moveSpeed * dt));

        ringTimer -= dt;
        if (ringTimer <= 0f)
        {
            float step = 360f / bulletsPerRing;
            for (int i = 0; i < bulletsPerRing; i++)
            {
                FireBullet(Rotate(Vector2.right, angleA + i * step), 4.8f, 6f);
                FireBullet(Rotate(Vector2.right, angleB + i * step), 3.6f, 6f);
            }
            angleA += ringSpinStep;
            angleB -= ringSpinStep;
            ringTimer = ringCooldown;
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
}