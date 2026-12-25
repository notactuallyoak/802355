using UnityEngine;

public class PrismBoss : EnemyShooterBase
{
    [Header("Prism Boss")]
    [SerializeField] private float baseSpinSpeed = 40f;
    [SerializeField] private float maxSpinMultiplier = 3.0f;
    [SerializeField] private float baseFireInterval = 0.22f;
    [SerializeField] private float minFireInterval = 0.08f;

    private float angle;
    private float fireTimer;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 10f;
        projectileDamage = 10f;
        angle = 0f;
        fireTimer = 0.5f;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        float missingHp01 = Mathf.Clamp01(1f - (currentHp / Mathf.Max(1f, maxHp)));
        float spinSpeed = baseSpinSpeed * Mathf.Lerp(1f, maxSpinMultiplier, missingHp01);
        float fireInterval = Mathf.Lerp(baseFireInterval, minFireInterval, missingHp01);

        angle += spinSpeed * dt;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude > 16f)
            transform.position += (Vector3)(toPlayer.normalized * (moveSpeed * dt));

        fireTimer -= dt;
        if (fireTimer <= 0f)
        {
            for (int i = 0; i < 3; i++)
                FireBullet(Rotate(Vector2.right, angle + i * 120f), 6.2f, 10f);

            fireTimer = fireInterval;
        }
    }
}