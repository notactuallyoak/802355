using UnityEngine;

public class CrossEnemy : EnemyShooterBase
{
    [Header("Cross")]
    [SerializeField] private float fireCooldown = 2.0f;
    [SerializeField] private bool rotateEachShot = false;

    private float timer;
    private float angleOffset;

    protected override void OnEnable()
    {
        base.OnEnable();
        projectileDamage = 4f;
        timer = Random.Range(0.7f, fireCooldown);
        angleOffset = 0f;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        Vector2 dir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.right;
        transform.position += (Vector3)(dir * (moveSpeed * dt));

        timer -= dt;
        if (timer <= 0f)
        {
            for (int i = 0; i < 4; i++)
                FireBullet(Rotate(Vector2.right, angleOffset + i * 90f));

            if (rotateEachShot) angleOffset += 45f;
            timer = fireCooldown;
        }
    }
}