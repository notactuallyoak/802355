using UnityEngine;

public class OrbiterEnemy : EnemyBase
{
    [Header("Orbiter")]
    [SerializeField] private float orbitSpeedDeg = 25f;
    [SerializeField] private float shrinkRate = 0f;
    [SerializeField] private float minRadius = 0.6f;

    private float angleDeg;
    private float currentRadius;
    private Vector2 orbitCenter;
    private bool initialized;
    private bool hasCenter;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 1f;
        initialized = false;
        hasCenter = false;
    }

    public void SetupOrbit(float startAngleDeg, float startRadius)
    {
        angleDeg = startAngleDeg;
        currentRadius = startRadius;
        initialized = true;
        hasCenter = false;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        // Lock the center once to where the player was on spawn
        if (!hasCenter)
        {
            orbitCenter = playerPos;
            hasCenter = true;
        }

        if (!initialized)
        {
            Vector2 offset = (Vector2)transform.position - orbitCenter;
            currentRadius = Mathf.Max(offset.magnitude, minRadius);
            angleDeg = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            initialized = true;
        }

        angleDeg += orbitSpeedDeg * dt;
        if (shrinkRate > 0f)
            currentRadius = Mathf.Max(minRadius, currentRadius - shrinkRate * dt);

        float rad = angleDeg * Mathf.Deg2Rad;
        Vector2 target = orbitCenter + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * currentRadius;
        transform.position = target;
        transform.rotation = Quaternion.Euler(0f, 0f, angleDeg + 90f);
    }
}