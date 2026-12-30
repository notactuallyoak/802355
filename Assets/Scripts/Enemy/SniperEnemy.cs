using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class SniperEnemy : EnemyShooterBase
{
    [Header("Sniper")]
    [SerializeField] private float range = 9f;
    [SerializeField] private float cooldown = 3.5f;
    [SerializeField] private float aimTime = 1.0f;
    [SerializeField] private float lockTime = 0.35f;
    [SerializeField] private float telegraphIntensity = 0.05f;
    [SerializeField] private float maxLaserLength = 20f;
    [SerializeField] private bool endAtPlayer = true;

    private LineRenderer laser;
    private float timer;
    private float phaseTimer;
    private int phase; // 0 = move/cd, 1 = tracking, 2 = locked
    private Vector2 lockedDir;
    private float lockedDist;

    protected override void Awake()
    {
        base.Awake();
        laser = GetComponent<LineRenderer>();
        laser.useWorldSpace = true;
        laser.positionCount = 2;
        laser.enabled = false;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        projectileDamage = 8f;
        projectileSpeed = 16f;
        phase = 0;
        timer = Random.Range(1f, cooldown);
        lockedDir = Vector2.right;
        lockedDist = maxLaserLength;
        if (laser != null) laser.enabled = false;
    }

    protected override void OnDisable()
    {
        if (laser != null) laser.enabled = false;
        base.OnDisable();
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 pos = transform.position;
        Vector2 toPlayer = playerPos - pos;
        float sqrDist = toPlayer.sqrMagnitude;
        float dist = Mathf.Sqrt(sqrDist);
        Vector2 dir = sqrDist > 0.001f ? toPlayer / dist : Vector2.right;

        if (phase == 0)
        {
            FaceDirection(dir);
            if (sqrDist > range * range)
                transform.position += (Vector3)(dir * (moveSpeed * dt));

            timer -= dt;
            if (timer <= 0f)
            {
                phase = 1;
                phaseTimer = aimTime;
                laser.enabled = true;
            }
            return;
        }

        if (phase == 1)
        {
            lockedDir = dir;
            lockedDist = dist;
            FaceDirection(lockedDir);

            Vector2 targetPoint = endAtPlayer ? playerPos : pos + lockedDir * maxLaserLength;
            DrawLaser(pos, targetPoint, new Color(1f, 0.25f, 0.25f, 0.6f));

            phaseTimer -= dt;
            if (phaseTimer <= 0f)
            {
                phase = 2;
                phaseTimer = lockTime;
                StartTelegraph(lockTime, telegraphIntensity);
            }
            return;
        }

        Vector2 lockedEnd = endAtPlayer ? pos + lockedDir * lockedDist : pos + lockedDir * maxLaserLength;
        DrawLaser(pos, lockedEnd, Color.white);

        phaseTimer -= dt;
        if (phaseTimer <= 0f)
        {
            laser.enabled = false;
            FireBullet(lockedDir);
            phase = 0;
            timer = cooldown;
        }
    }

    private void DrawLaser(Vector2 origin, Vector2 endPoint, Color col)
    {
        laser.startColor = col;
        laser.endColor = col;
        laser.SetPosition(0, origin);
        laser.SetPosition(1, endPoint);
    }
}