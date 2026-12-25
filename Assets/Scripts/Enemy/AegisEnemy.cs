using UnityEngine;

public class AegisEnemy : EnemyShooterBase
{
    [Header("Aegis")]
    [SerializeField] private float turnSpeed = 90f;
    [SerializeField] private float shieldHalfAngle = 55f;
    [SerializeField] private float fireCooldown = 2.0f;

    private float fireTimer;
    private float shieldDotThreshold;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 6f;
        projectileDamage = 3f;
        fireTimer = fireCooldown;
        shieldDotThreshold = Mathf.Cos(shieldHalfAngle * Mathf.Deg2Rad);
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
        float current = transform.eulerAngles.z;
        float next = Mathf.MoveTowardsAngle(current, targetAngle, turnSpeed * dt);
        transform.rotation = Quaternion.Euler(0f, 0f, next);

        Vector2 forward = transform.right;
        transform.position += (Vector3)(forward * (moveSpeed * dt));

        fireTimer -= dt;
        if (fireTimer <= 0f)
        {
            FireBullet(forward);
            fireTimer = fireCooldown;
        }
    }

    public bool IsBlockedByShield(Vector2 hitWorldPos)
    {
        Vector2 toHit = (hitWorldPos - (Vector2)transform.position).normalized;
        return Vector2.Dot(transform.right, toHit) >= shieldDotThreshold;
    }
}