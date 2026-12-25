using UnityEngine;

public class SplitterEnemy : EnemyShooterBase
{
    [Header("Splitter")]
    [SerializeField] private GameObject miniSplitterPrefab;
    [SerializeField] private float splitOffset = 0.45f;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactDamage = 2f;
        projectileDamage = 1f;
    }

    protected override void OnTick(Vector2 playerPos, float dt, bool updateAI)
    {
        Vector2 toPlayer = playerPos - (Vector2)transform.position;
        Vector2 dir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.right;
        FaceDirection(dir);
        transform.position += (Vector3)(dir * (moveSpeed * dt));
    }

    protected override void Die()
    {
        Vector2 pos = transform.position;

        FireBullet(Vector2.up);
        FireBullet(Vector2.down);
        FireBullet(Vector2.left);
        FireBullet(Vector2.right);

        if (miniSplitterPrefab != null)
        {
            SpawnMini(pos + Vector2.left * splitOffset);
            SpawnMini(pos + Vector2.right * splitOffset);
        }

        base.Die();
    }

    private void SpawnMini(Vector2 pos)
    {
        if (ObjectPoolManager.Instance != null)
            ObjectPoolManager.Instance.Spawn(miniSplitterPrefab, pos, Quaternion.identity);
        else
            Instantiate(miniSplitterPrefab, pos, Quaternion.identity);
    }
}