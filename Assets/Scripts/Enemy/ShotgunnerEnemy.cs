using UnityEngine;

public class ShotgunnerEnemy : EnemyShooterBase
{
    [Header("Shotgunner")]
    [SerializeField] private float fireRange = 6.5f;
    [SerializeField] private float cooldown = 3f;
    [SerializeField] private float chargeTime = 0.65f;
    [SerializeField] private int pellets = 5;
    [SerializeField] private float totalSpreadAngle = 48f;
    [SerializeField] private float telegraphIntensity = 0.09f;

    private float timer;
    private float chargeTimer;
    private bool charging;

    protected override void OnEnable()
    {
        base.OnEnable();
        projectileDamage = 3f;
        timer = Random.Range(1f, cooldown);
        charging = false;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        float sqrDist = toPlayer.sqrMagnitude;
        Vector2 dir = sqrDist > 0.001f ? toPlayer / Mathf.Sqrt(sqrDist) : Vector2.right;
        FaceDirection(dir);

        if (charging)
        {
            chargeTimer -= dt;
            if (chargeTimer <= 0f)
            {
                float start = -totalSpreadAngle * 0.5f;
                float step = pellets > 1 ? totalSpreadAngle / (pellets - 1) : 0f;
                for (int i = 0; i < pellets; i++)
                    FireBullet(Rotate(dir, start + step * i));

                charging = false;
                timer = cooldown;
            }
            return;
        }

        if (sqrDist > fireRange * fireRange)
        {
            transform.position += (Vector3)(dir * (moveSpeed * dt));
            return;
        }

        timer -= dt;
        if (timer <= 0f)
        {
            charging = true;
            chargeTimer = chargeTime;
            StartTelegraph(chargeTime, telegraphIntensity);
        }
    }
}