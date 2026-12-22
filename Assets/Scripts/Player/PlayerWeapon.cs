using UnityEngine;

[RequireComponent(typeof(PlayerStats), typeof(PlayerController))]
public class PlayerWeapon : MonoBehaviour
{
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private float spreadAngle = 10f;

    [Header("Auto-Target")]
    [SerializeField] private float detectRange = 12f;
    [SerializeField] private bool requireTargetToFire = true;

    private PlayerStats stats;
    private PlayerController controller;
    private float fireTimer;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
        controller = GetComponent<PlayerController>();
    }

    private void Update()
    {
        fireTimer -= Time.deltaTime;
        if (fireTimer <= 0f)
        {
            EnemyBase target = EnemyManager.Instance != null
                ? EnemyManager.Instance.FindNearestEnemy(transform.position, detectRange)
                : null;

            if (target != null)
            {
                Vector2 dir = (target.transform.position - transform.position).normalized;
                controller.LookAtDirection(dir, 0.5f);
                Fire(dir);
                fireTimer = 1f / Mathf.Max(0.1f, stats.fireRate);
            }
            else if (!requireTargetToFire)
            {
                Fire(transform.right);
                fireTimer = 1f / Mathf.Max(0.1f, stats.fireRate);
            }
        }
    }

    private void Fire(Vector2 baseDir)
    {
        if (projectilePrefab == null || firePoint == null || ObjectPoolManager.Instance == null) return;

        float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
        int count = Mathf.Max(1, stats.projectileCount);
        float startAngle = -(spreadAngle * (count - 1)) * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float finalAngle = baseAngle + startAngle + (i * spreadAngle);
            Quaternion rot = Quaternion.Euler(0f, 0f, finalAngle);

            GameObject bulletObj = ObjectPoolManager.Instance.Spawn(projectilePrefab, firePoint.position, rot);
            if (bulletObj != null && bulletObj.TryGetComponent(out PlayerProjectile proj))
            {
                proj.Init(
                    stats.baseDamage,
                    stats.projectileSpeed,
                    stats.knockbackForce,
                    stats.pierceCount,
                    stats.bounceCount
                );
            }
        }
    }
}