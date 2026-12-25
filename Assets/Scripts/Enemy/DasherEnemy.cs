using UnityEngine;

public class DasherEnemy : EnemyBase
{
    private enum State { Chase, Charge, Dash, Recover }

    [Header("Dasher")]
    [SerializeField] private float chaseSpeedMultiplier = 1.35f;
    [SerializeField] private float dashTriggerRange = 7.5f;
    [SerializeField] private float chargeTime = 0.5f;
    [SerializeField] private float dashSpeed = 22f;
    [SerializeField] private float dashDuration = 0.4f;
    [SerializeField] private float recoverTime = 0.45f;
    [SerializeField] private float dashTelegraphIntensity = 0.24f;

    private State state;
    private float stateTimer;
    private Vector2 dashDir;
    private bool baseUseSeparation;

    protected override void Awake()
    {
        base.Awake();
        baseUseSeparation = useSeparation;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 5f;
        state = State.Chase;
        stateTimer = 0f;
        useSeparation = baseUseSeparation;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        float sqrDist = toPlayer.sqrMagnitude;
        Vector2 dir = sqrDist > 0.001f ? toPlayer / Mathf.Sqrt(sqrDist) : Vector2.right;

        switch (state)
        {
            case State.Chase:
                transform.position += (Vector3)(dir * (moveSpeed * chaseSpeedMultiplier * dt));
                RotateToward(dir);
                if (sqrDist <= dashTriggerRange * dashTriggerRange)
                {
                    dashDir = dir;
                    state = State.Charge;
                    stateTimer = chargeTime;
                    StartTelegraph(chargeTime, dashTelegraphIntensity);
                }
                break;

            case State.Charge:
                RotateToward(dashDir);
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    state = State.Dash;
                    stateTimer = dashDuration;
                    useSeparation = false; // Slice cleanly through crowds
                }
                break;

            case State.Dash:
                transform.position += (Vector3)(dashDir * (dashSpeed * dt));
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    state = State.Recover;
                    stateTimer = recoverTime;
                    useSeparation = baseUseSeparation;
                }
                break;

            case State.Recover:
                stateTimer -= dt;
                if (stateTimer <= 0f)
                    state = State.Chase;
                break;
        }
    }

    private void RotateToward(Vector2 dir)
    {
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
    }
}