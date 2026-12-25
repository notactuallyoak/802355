using System.Collections.Generic;
using UnityEngine;

public class PlayerProjectile : ProjectileBase
{
    [Header("Player Projectile")]
    [SerializeField] private float hitRadius = 0.2f;
    [SerializeField] private float ricochetRange = 8f;

    private float knockback;
    private int pierceLeft;
    private int bounceLeft;

    private readonly HashSet<int> hitIds = new();

    public void Init(float damage, float speed, float knockback, int pierce, int bounce)
    {
        base.Init(damage, speed);
        this.knockback = knockback;
        this.pierceLeft = pierce;
        this.bounceLeft = bounce;
        hitIds.Clear();
    }

    protected override void Update()
    {
        base.Update();
        if (!gameObject.activeSelf || EnemyManager.Instance == null) return;

        CheckEnemyHits();
    }

    private void CheckEnemyHits()
    {
        var enemies = EnemyManager.Instance.ActiveEnemies;
        Vector2 myPos = transform.position;

        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyBase enemy = enemies[i];
            if (!enemy.gameObject.activeSelf) continue;

            int id = enemy.GetInstanceID();
            if (hitIds.Contains(id)) continue;

            float combinedRadius = hitRadius + enemy.HitRadius;
            float sqrDist = ((Vector2)enemy.transform.position - myPos).sqrMagnitude;

            if (sqrDist <= combinedRadius * combinedRadius)
            {
                if (HandleHit(enemy, id))
                    return; // Bullet despawned
            }
        }
    }

    private bool HandleHit(EnemyBase enemy, int id)
    {
        hitIds.Add(id);
        enemy.TakeDamage(damage, transform.right * knockback);

        if (bounceLeft > 0 && EnemyManager.Instance != null)
        {
            EnemyBase next = EnemyManager.Instance.FindNearestEnemy(transform.position, ricochetRange, hitIds);
            if (next != null)
            {
                Vector2 dir = (next.transform.position - transform.position).normalized;
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
                bounceLeft--;
                return false;
            }
        }

        if (pierceLeft > 0)
        {
            pierceLeft--;
            return false;
        }

        Despawn();
        return true;
    }

    // Unused for player bullets now since collision is handled in CheckEnemyHits()
    protected override void OnHit(Collider2D other) { }
}