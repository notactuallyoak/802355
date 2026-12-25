using UnityEngine;

public class SwarmerEnemy : EnemyBase
{
    private Vector2 cachedDir = Vector2.right;

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        if (updateAI)
        {
            Vector2 toPlayer = playerPos - (Vector2)transform.position;
            if (toPlayer.sqrMagnitude > 0.0001f)
            {
                cachedDir = toPlayer.normalized;
                float angle = Mathf.Atan2(cachedDir.y, cachedDir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        transform.position += (Vector3)(cachedDir * (moveSpeed * dt));
    }
}