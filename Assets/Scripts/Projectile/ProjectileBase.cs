using UnityEngine;

public abstract class ProjectileBase : MonoBehaviour
{
    [Header("Base Projectile")]
    [SerializeField] protected float lifetime = 3f;
    [SerializeField] protected LayerMask targetLayer;

    protected float damage;
    protected float speed;
    protected float lifeTimer;

    public virtual void Init(float damage, float speed, float customLifetime = -1f)
    {
        this.damage = damage;
        this.speed = speed;
        this.lifeTimer = customLifetime > 0f ? customLifetime : lifetime;
    }

    protected virtual void Update()
    {
        float dt = Time.deltaTime;
        Move(dt);

        lifeTimer -= dt;
        if (lifeTimer <= 0f)
        {
            Despawn();
        }
    }

    // Override this for curved, spiral, or homing projectiles
    protected virtual void Move(float dt)
    {
        transform.position += transform.right * (speed * dt);
    }

    protected virtual void OnTriggerEnter2D(Collider2D other)
    {
        if (((1 << other.gameObject.layer) & targetLayer.value) == 0) return;
        OnHit(other);
    }

    protected abstract void OnHit(Collider2D other);

    protected virtual void Despawn()
    {
        if (ObjectPoolManager.Instance != null)
            ObjectPoolManager.Instance.Despawn(gameObject);
        else
            Destroy(gameObject);
    }
}