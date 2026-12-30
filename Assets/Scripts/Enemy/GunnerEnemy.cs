using UnityEngine;

public class GunnerEnemy : EnemyShooterBase
{
    [Header("Gunner Combat")]
    [SerializeField] private float fireRange = 11f;
    [SerializeField] private float fireCooldown = 1.6f;
    [SerializeField] private float telegraphDuration = 0.28f;
    [SerializeField] private float telegraphIntensity = 0.14f;

    [Header("Flanking & Bounds")]
    [SerializeField] private float preferredRange = 7.5f;
    [SerializeField] private float rangeTolerance = 1.25f;
    [SerializeField] private float flankStrafeWeight = 0.4f;
    [SerializeField] private float strafeSpeedMultiplier = 0.45f; // Actual speed while circling
    [SerializeField] private float screenPadding = 1.0f;

    private float fireTimer;
    private float flankSide; // -1 = clockwise, 1 = counter-clockwise
    private bool telegraphed;
    private Camera mainCam;

    protected override void Awake()
    {
        base.Awake();
        mainCam = Camera.main;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        fireTimer = Random.Range(0.5f, fireCooldown);
        flankSide = Random.value < 0.5f ? -1f : 1f;
        telegraphed = false;
        if (mainCam == null) mainCam = Camera.main;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 pos = transform.position;
        Vector2 toPlayer = playerPos - pos;
        float dist = toPlayer.magnitude;
        Vector2 dirToPlayer = dist > 0.001f ? toPlayer / dist : Vector2.right;

        // Always aim at the player
        FaceDirection(dirToPlayer);

        // Check if Gunner is inside the visible screen area
        bool onScreen = true;
        if (mainCam != null && mainCam.orthographic)
        {
            float halfH = mainCam.orthographicSize - screenPadding;
            float halfW = mainCam.orthographicSize * mainCam.aspect - screenPadding;
            Vector2 camPos = mainCam.transform.position;

            onScreen = Mathf.Abs(pos.x - camPos.x) <= halfW &&
                       Mathf.Abs(pos.y - camPos.y) <= halfH;
        }

        Vector2 moveDir;
        float speedMult = 1f;

        if (onScreen)
        {
            // Radial push/pull to hold preferred flanking distance
            float radialWeight = 0f;
            if (dist > preferredRange + rangeTolerance)
                radialWeight = 1f;
            else if (dist < preferredRange - rangeTolerance)
                radialWeight = -0.7f;

            // Tangent direction to circle around the player
            Vector2 tangent = new Vector2(-dirToPlayer.y, dirToPlayer.x) * flankSide;
            moveDir = (dirToPlayer * radialWeight + tangent * flankStrafeWeight).normalized;

            // Slow down sideways speed when holding range so shots hit more consistently
            speedMult = Mathf.Approximately(radialWeight, 0f) ? strafeSpeedMultiplier : 0.75f;
        }
        else
        {
            // Off-screen: skip flanking and fly straight back toward the player
            moveDir = dirToPlayer;
        }

        transform.position = pos + moveDir * (moveSpeed * speedMult * dt);

        // Continuous fire gated by fireRange
        if (dist <= fireRange)
        {
            fireTimer -= dt;
            if (!telegraphed && fireTimer <= telegraphDuration)
            {
                StartTelegraph(telegraphDuration, telegraphIntensity);
                telegraphed = true;
            }

            if (fireTimer <= 0f)
            {
                FireBullet(dirToPlayer);
                fireTimer = fireCooldown;
                telegraphed = false;
            }
        }
        else
        {
            telegraphed = false;
            fireTimer = Mathf.Max(fireTimer, telegraphDuration);
        }
    }
}