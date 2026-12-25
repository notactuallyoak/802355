using UnityEngine;

public class BruteEnemy : EnemyShooterBase
{
    [Header("Brute")]
    [SerializeField] private float fireCooldown = 3.2f;
    [SerializeField] private float telegraphDuration = 0.35f;
    [SerializeField] private float telegraphIntensity = 0.08f;

    private float timer;
    private bool telegraphed;

    protected override void OnEnable()
    {
        base.OnEnable();
        projectileDamage = 5f;
        projectileSpeed = 3.5f;
        timer = Random.Range(1.2f, fireCooldown);
        telegraphed = false;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        Vector2 dir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.right;
        FaceDirection(dir);

        transform.position += (Vector3)(dir * (moveSpeed * dt));

        timer -= dt;
        if (!telegraphed && timer <= telegraphDuration)
        {
            StartTelegraph(telegraphDuration, telegraphIntensity);
            telegraphed = true;
        }

        if (timer <= 0f)
        {
            FireBullet(dir);
            timer = fireCooldown;
            telegraphed = false;
        }
    }
}