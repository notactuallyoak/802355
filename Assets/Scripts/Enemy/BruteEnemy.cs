using UnityEngine;

public class BruteEnemy : EnemyShooterBase
{
    [Header("Brute")]
    [SerializeField] private float fireCooldown = 3.2f;
    private float timer;

    protected override void OnEnable()
    {
        base.OnEnable();
        projectileDamage = 5f;
        projectileSpeed = 3.5f;
        timer = Random.Range(1.2f, fireCooldown);
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        Vector2 dir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.right;
        FaceDirection(dir);

        transform.position += (Vector3)(dir * (moveSpeed * dt));

        timer -= dt;
        if (timer <= 0f)
        {
            FireBullet(dir);
            timer = fireCooldown;
        }
    }
}