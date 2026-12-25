using UnityEngine;

public class OrbiterEnemy : EnemyBase
{
    [Header("Orbiter")]
    [SerializeField] private float orbitSpeedDeg = 65f;
    [SerializeField] private float shrinkRate = 0.35f;
    [SerializeField] private float minRadius = 0.6f;

    private float angleDeg;
    private float currentRadius;
    private bool initialized;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 1f;
        initialized = false;
    }

    public void SetupOrbit(float startAngleDeg, float startRadius)
    {
        angleDeg = startAngleDeg;
        currentRadius = startRadius;
        initialized = true;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        if (!initialized)
        {
            Vector2 offset = (Vector2)transform.position - playerPos;
            currentRadius = Mathf.Max(offset.magnitude, minRadius);
            angleDeg = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            initialized = true;
        }

        angleDeg += orbitSpeedDeg * dt;
        currentRadius = Mathf.Max(minRadius, currentRadius - shrinkRate * dt);

        float rad = angleDeg * Mathf.Deg2Rad;
        Vector2 target = playerPos + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * currentRadius;
        transform.position = target;
        transform.rotation = Quaternion.Euler(0f, 0f, angleDeg + 90f);
    }
}