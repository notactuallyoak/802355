using UnityEngine;

public class SweeperEnemy : EnemyShooterBase
{
    [Header("Sweeper")]
    [SerializeField] private float fireRange = 7.5f;
    [SerializeField] private float cooldown = 3.5f;
    [SerializeField] private int sweepCount = 10;
    [SerializeField] private float stepAngle = 10f;
    [SerializeField] private float shotInterval = 0.08f;
    [SerializeField] private float telegraphDuration = 0.35f;
    [SerializeField] private float telegraphIntensity = 0.10f;

    private float timer;
    private float shotTimer;
    private int shotsLeft;
    private float baseAngle;
    private bool telegraphed;

    protected override void OnEnable()
    {
        base.OnEnable();
        projectileDamage = 9f;
        projectileSpeed = 9f;
        timer = Random.Range(1f, cooldown);
        shotsLeft = 0;
        telegraphed = false;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        float sqrDist = toPlayer.sqrMagnitude;
        Vector2 dir = sqrDist > 0.001f ? toPlayer / Mathf.Sqrt(sqrDist) : Vector2.right;

        if (shotsLeft > 0)
        {
            shotTimer -= dt;
            if (shotTimer <= 0f)
            {
                int idx = sweepCount - shotsLeft;
                float angle = baseAngle + idx * stepAngle;
                FireBullet(Rotate(Vector2.right, angle));
                shotsLeft--;
                shotTimer = shotInterval;
            }
            return;
        }

        FaceDirection(dir);
        if (sqrDist > fireRange * fireRange)
            transform.position += (Vector3)(dir * (moveSpeed * dt));

        timer -= dt;
        if (!telegraphed && timer <= telegraphDuration)
        {
            StartTelegraph(telegraphDuration, telegraphIntensity);
            telegraphed = true;
        }

        if (timer <= 0f)
        {
            baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 45f;
            shotsLeft = sweepCount;
            shotTimer = 0f;
            timer = cooldown;
            telegraphed = false;
        }
    }
}