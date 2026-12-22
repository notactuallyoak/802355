using UnityEngine;

public class EnemyProjectile : ProjectileBase
{
    protected override void OnHit(Collider2D other)
    {
        if (other.TryGetComponent(out PlayerController player))
        {
            player.TakeDamage(damage);
            Despawn();
        }
    }
}