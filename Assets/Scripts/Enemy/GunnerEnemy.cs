using UnityEngine;

public class GunnerEnemy : EnemyShooterBase
{
    [Header("Gunner")]
    [SerializeField] private float fireInterval = 1.8f;    // Time between shots
    [SerializeField] private float preferredRange = 8.0f;  // Stops advancing once in range
    [SerializeField] private float maxShootRange = 11.0f;  // Won't shoot until within this distance
    [SerializeField] private float turnSpeed = 540f;       // Degrees per second

    private float fireTimer;
    private bool telegraphed;

    protected override void OnEnable()
    {
        base.OnEnable();
        telegraphed = false;
        fireTimer = Random.Range(0.4f, fireInterval); // Staggers shots in a Line wave
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        float distSqr = toPlayer.sqrMagnitude;
        Vector2 dir = distSqr > 0.0001f ? toPlayer.normalized : Vector2.right;

        // Rotate to look at the player
        float targetAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Quaternion targetRot = Quaternion.Euler(0f, 0f, targetAngle);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);

        // Keep moving until within preferred range
        if (distSqr > preferredRange * preferredRange)
        {
            transform.position += (Vector3)(dir * (moveSpeed * dt));
        }

        // Only fire when close enough to the player
        if (distSqr <= maxShootRange * maxShootRange)
        {
            fireTimer -= dt;

            // Start anticipation shake right before firing
            if (!telegraphed && fireTimer <= defaultTelegraphDuration)
            {
                StartTelegraph(defaultTelegraphDuration, defaultTelegraphIntensity);
                telegraphed = true;
            }

            if (fireTimer <= 0f)
            {
                transform.rotation = targetRot;
                FireBullet(dir, projectileSpeed, projectileDamage);
                fireTimer = Mathf.Max(0.05f, fireInterval);
                telegraphed = false;
            }
        }
    }
}