using UnityEngine;

public class SwarmerEnemy : EnemyBase
{
    private Vector2 moveDir;

    protected override void OnEnable()
    {
        base.OnEnable();
        moveDir = Vector2.zero;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        if (updateAI || moveDir == Vector2.zero)
        {
            moveDir = (playerPos - (Vector2)transform.position).normalized;
            float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        transform.position += (Vector3)(moveDir * (moveSpeed * dt));
    }
}