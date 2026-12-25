using System.Collections.Generic;
using UnityEngine;

public class EnemyProjectile : MonoBehaviour
{
    public static readonly List<EnemyProjectile> Active = new();

    private Vector2 dir;
    private float speed;
    private float damage;
    private float life;
    private float hitRadius;
    private PlayerController player;

    public void Init(
        Vector2 origin,
        Vector2 direction,
        float speed,
        float damage,
        float lifetime,
        float hitRadius,
        PlayerController player)
    {
        transform.position = origin;
        dir = direction.normalized;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        this.speed = speed;
        this.damage = damage;
        life = lifetime;
        this.hitRadius = hitRadius;
        this.player = player;
    }

    private void OnEnable() => Active.Add(this);
    private void OnDisable() => Active.Remove(this);

    private void Update()
    {
        float dt = Time.deltaTime;
        transform.position += (Vector3)(dir * (speed * dt));

        life -= dt;
        if (life <= 0f)
        {
            Despawn();
            return;
        }

        if (player != null && player.gameObject.activeInHierarchy)
        {
            Vector2 diff = (Vector2)transform.position - (Vector2)player.transform.position;
            float r = hitRadius + 0.2f; // 0.2f is player hitbox size
            if (diff.sqrMagnitude <= r * r)
            {
                player.TakeDamage(damage);
                Despawn();
            }
        }
    }

    public void Despawn()
    {
        if (ObjectPoolManager.Instance != null)
            ObjectPoolManager.Instance.Despawn(gameObject);
        else
            gameObject.SetActive(false);
    }

    public static void ClearAll()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Active[i].Despawn();
        }
    }
}