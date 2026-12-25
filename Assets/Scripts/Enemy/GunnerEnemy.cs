using UnityEngine;

public class GunnerEnemy : EnemyShooterBase
{
    [Header("Gunner")]
    [SerializeField] private float preferredRange = 6f;
    [SerializeField] private float fireCooldown = 2.2f;
    [SerializeField] private int burstCount = 3;
    [SerializeField] private float burstInterval = 0.14f;

    private float timer;
    private int shotsLeft;
    private float burstTimer;
    private Vector2 lockedDir;

    protected override void OnEnable()
    {
        base.OnEnable();
        projectileDamage = 3f;
        timer = Random.Range(0.8f, fireCooldown);
        shotsLeft = 0;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        float sqrDist = toPlayer.sqrMagnitude;
        Vector2 dir = sqrDist > 0.001f ? toPlayer / Mathf.Sqrt(sqrDist) : Vector2.right;
        FaceDirection(dir);

        if (sqrDist > preferredRange * preferredRange)
            transform.position += (Vector3)(dir * (moveSpeed * dt));

        if (shotsLeft > 0)
        {
            burstTimer -= dt;
            if (burstTimer <= 0f)
            {
                FireBullet(lockedDir);
                shotsLeft--;
                burstTimer = burstInterval;
            }
            return;
        }

        timer -= dt;
        if (timer <= 0f)
        {
            lockedDir = dir;
            shotsLeft = burstCount;
            burstTimer = 0f;
            timer = fireCooldown;
        }
    }
}