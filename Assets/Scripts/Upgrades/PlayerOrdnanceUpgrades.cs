using System.Collections.Generic;
using UnityEngine;

public class PlayerOrdnanceUpgrades : MonoBehaviour
{
    [Header("Wingman (Side Drones)")]
    [SerializeField] private GameObject wingmanPrefab;      // Simple sprite prefab (optional)
    [SerializeField] private GameObject wingmanBulletPrefab; // Can reuse your player bullet prefab
    [SerializeField] private float wingmanOrbitRadius = 1.25f;
    [SerializeField] private float wingmanFireInterval = 0.75f;
    [SerializeField] private float wingmanDamage = 4f;
    [SerializeField] private float wingmanBulletSpeed = 14f;
    [SerializeField] private float wingmanRange = 10f;

    [Header("Orbitals (Rotating Energy Orbs)")]
    [SerializeField] private GameObject orbitalPrefab;       // Small glowing circle sprite
    [SerializeField] private float orbitalRadius = 1.8f;
    [SerializeField] private float orbitalSpeedDeg = 180f;
    [SerializeField] private float orbitalDamage = 6f;
    [SerializeField] private float orbitalHitRadius = 0.55f;
    [SerializeField] private float orbitalHitCooldown = 0.35f;

    [Header("Homing Missiles")]
    [SerializeField] private GameObject missilePrefab;       // Small missile/rocket sprite
    [SerializeField] private float missileInterval = 3.2f;
    [SerializeField] private float missileDamage = 12f;
    [SerializeField] private float missileSpeed = 9f;
    [SerializeField] private float missileTurnRate = 360f;
    [SerializeField] private float missileLifetime = 3.5f;

    [Header("Shockwave Pulse")]
    [SerializeField] private float pulseInterval = 4f;
    [SerializeField] private float pulseBaseRadius = 3.2f;
    [SerializeField] private float pulseDamage = 10f;
    [SerializeField] private float pulseKnockback = 9f;

    [Header("Shockwave Visual")]
    [SerializeField] private Color pulseColor = new Color(0.25f, 0.9f, 1f, 1f);
    [SerializeField] private float pulseVisualDuration = 0.28f;
    [SerializeField] private float pulseLineWidth = 0.14f;
    [SerializeField] private int pulseSegments = 32;

    private LineRenderer pulseRing;
    private float pulseVisualTimer;
    private float pulseVisualMaxRadius;
    private Vector2 pulseVisualOrigin;

    private readonly List<Transform> wingmen = new List<Transform>();
    private readonly List<Transform> orbitals = new List<Transform>();
    private readonly Dictionary<int, float> orbitalHitTimers = new Dictionary<int, float>();
    private readonly List<ActiveMissile> missiles = new List<ActiveMissile>();

    private struct ActiveMissile
    {
        public Transform transform;
        public Vector2 velocity;
        public float life;
        public float damage;
    }

    private int wingmanLevel;
    private float wingmanTimer;

    private int orbitalLevel;
    private float orbitalAngle;

    private int missileLevel;
    private float missileTimer;

    private int pulseLevel;
    private float pulseTimer;

    private void Awake()
    {
        GameObject ringObj = new GameObject("ShockwaveRingFX");
        ringObj.transform.SetParent(transform, false);

        pulseRing = ringObj.AddComponent<LineRenderer>();
        pulseRing.useWorldSpace = true;
        pulseRing.loop = true;
        pulseRing.positionCount = pulseSegments;
        pulseRing.sortingOrder = 1500; // Draw above enemies/background
        pulseRing.material = new Material(Shader.Find("Sprites/Default"));
        pulseRing.enabled = false;
    }

    private void OnEnable()
    {
        UpgradeManager.OnUpgradeApplied += HandleUpgradeApplied;
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradeApplied -= HandleUpgradeApplied;
    }

    private void HandleUpgradeApplied(UpgradeId id, int newLevel)
    {
        switch (id)
        {
            case UpgradeId.Wingman:
                wingmanLevel = newLevel;
                SyncVisualCount(wingmen, wingmanPrefab, newLevel);
                break;

            case UpgradeId.Orbitals:
                orbitalLevel = newLevel;
                SyncVisualCount(orbitals, orbitalPrefab, newLevel);
                break;

            case UpgradeId.HomingMissiles:
                missileLevel = newLevel;
                break;

            case UpgradeId.ShockwavePulse:
                pulseLevel = newLevel;
                break;
        }
    }

    private void SyncVisualCount(List<Transform> list, GameObject prefab, int targetCount)
    {
        if (prefab == null) return;
        while (list.Count < targetCount)
        {
            GameObject obj = Instantiate(prefab, transform.position, Quaternion.identity);
            list.Add(obj.transform);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        Vector2 origin = transform.position;

        UpdateWingmen(origin, dt);
        UpdateOrbitals(origin, dt);
        UpdateHomingMissiles(origin, dt);
        UpdateShockwavePulse(origin, dt);
        UpdateShockwaveVisual(dt);
    }

    private void UpdateWingmen(Vector2 origin, float dt)
    {
        wingmen.RemoveAll(t => t == null);
        if (wingmanLevel <= 0 || wingmen.Count == 0) return;

        // Position wingmen neatly in a fan around the player
        for (int i = 0; i < wingmen.Count; i++)
        {
            float angle = (i * (360f / wingmen.Count) + 90f) * Mathf.Deg2Rad;
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * wingmanOrbitRadius;
            wingmen[i].position = origin + offset;
        }

        wingmanTimer -= dt;
        if (wingmanTimer > 0f || wingmanBulletPrefab == null || ObjectPoolManager.Instance == null || EnemyManager.Instance == null)
            return;

        wingmanTimer = Mathf.Max(0.25f, wingmanFireInterval - (wingmanLevel - 1) * 0.06f);
        float dmg = wingmanDamage + (wingmanLevel - 1) * 1.5f;

        for (int i = 0; i < wingmen.Count; i++)
        {
            EnemyBase target = EnemyManager.Instance.FindNearestEnemy(wingmen[i].position, wingmanRange);
            if (target == null) continue;

            Vector2 dir = ((Vector2)target.transform.position - (Vector2)wingmen[i].position).normalized;
            float rotZ = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            wingmen[i].rotation = Quaternion.Euler(0f, 0f, rotZ); // aims the drone sprite toward enemy
            GameObject bullet = ObjectPoolManager.Instance.Spawn(wingmanBulletPrefab, wingmen[i].position, Quaternion.Euler(0f, 0f, rotZ));
            if (bullet != null && bullet.TryGetComponent(out PlayerProjectile proj))
            {
                proj.Init(dmg, wingmanBulletSpeed, 1f, 0, 0);
            }
        }
    }

    private void UpdateOrbitals(Vector2 origin, float dt)
    {
        orbitals.RemoveAll(t => t == null);
        if (orbitalLevel <= 0 || orbitals.Count == 0) return;

        orbitalAngle += orbitalSpeedDeg * dt;
        float dmg = orbitalDamage + (orbitalLevel - 1) * 2f;
        float sqrHit = orbitalHitRadius * orbitalHitRadius;

        var enemies = EnemyManager.Instance != null ? EnemyManager.Instance.ActiveEnemies : null;
        float now = Time.time;

        for (int i = 0; i < orbitals.Count; i++)
        {
            float rad = (orbitalAngle + i * (360f / orbitals.Count)) * Mathf.Deg2Rad;
            Vector2 orbPos = origin + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * orbitalRadius;
            orbitals[i].position = orbPos;

            if (enemies == null) continue;

            for (int e = enemies.Count - 1; e >= 0; e--)
            {
                EnemyBase enemy = enemies[e];
                if (enemy == null || !enemy.gameObject.activeInHierarchy) continue;

                Vector2 diff = (Vector2)enemy.transform.position - orbPos;
                if (diff.sqrMagnitude <= sqrHit)
                {
                    int id = enemy.GetInstanceID();
                    if (!orbitalHitTimers.TryGetValue(id, out float nextHit) || now >= nextHit)
                    {
                        orbitalHitTimers[id] = now + orbitalHitCooldown;
                        Vector2 pushDir = diff.sqrMagnitude > 0.001f ? diff.normalized : (orbPos - origin).normalized;
                        enemy.TakeDamage(dmg, pushDir * 4f);
                    }
                }
            }
        }
    }

    private void UpdateHomingMissiles(Vector2 origin, float dt)
    {
        if (missileLevel > 0 && missilePrefab != null && ObjectPoolManager.Instance != null && EnemyManager.Instance != null)
        {
            missileTimer -= dt;
            if (missileTimer <= 0f)
            {
                missileTimer = Mathf.Max(1.2f, missileInterval - (missileLevel - 1) * 0.25f);
                int count = 1 + (missileLevel - 1) / 2; // +1 extra missile every 2 levels
                float dmg = missileDamage + (missileLevel - 1) * 3f;

                for (int i = 0; i < count; i++)
                {
                    float ang = (Random.value * 360f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    GameObject mObj = ObjectPoolManager.Instance.Spawn(missilePrefab, origin, Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg));
                    if (mObj != null)
                    {
                        missiles.Add(new ActiveMissile
                        {
                            transform = mObj.transform,
                            velocity = dir * missileSpeed,
                            life = missileLifetime,
                            damage = dmg
                        });
                    }
                }
            }
        }

        // Move active missiles & check hits
        for (int i = missiles.Count - 1; i >= 0; i--)
        {
            var m = missiles[i];
            m.life -= dt;
            if (m.transform == null || !m.transform.gameObject.activeInHierarchy || m.life <= 0f)
            {
                if (m.transform != null && m.transform.gameObject.activeInHierarchy && ObjectPoolManager.Instance != null)
                    ObjectPoolManager.Instance.Despawn(m.transform.gameObject);
                missiles.RemoveAt(i);
                continue;
            }

            Vector2 pos = m.transform.position;
            EnemyBase target = EnemyManager.Instance != null ? EnemyManager.Instance.FindNearestEnemy(pos, 14f) : null;
            if (target != null && target.gameObject.activeInHierarchy)
            {
                Vector2 desiredDir = ((Vector2)target.transform.position - pos).normalized;
                float currentAngle = Mathf.Atan2(m.velocity.y, m.velocity.x) * Mathf.Rad2Deg;
                float targetAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg;
                float newAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, missileTurnRate * dt) * Mathf.Deg2Rad;
                m.velocity = new Vector2(Mathf.Cos(newAngle), Mathf.Sin(newAngle)) * missileSpeed;

                if (((Vector2)target.transform.position - pos).sqrMagnitude <= 0.45f * 0.45f)
                {
                    target.TakeDamage(m.damage, desiredDir * 4f);
                    if (ObjectPoolManager.Instance != null)
                        ObjectPoolManager.Instance.Despawn(m.transform.gameObject);
                    missiles.RemoveAt(i);
                    continue;
                }
            }

            pos += m.velocity * dt;
            m.transform.position = pos;
            m.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(m.velocity.y, m.velocity.x) * Mathf.Rad2Deg);
            missiles[i] = m;
        }
    }

    private void UpdateShockwavePulse(Vector2 origin, float dt)
    {
        if (pulseLevel <= 0 || EnemyManager.Instance == null) return;

        pulseTimer -= dt;
        if (pulseTimer > 0f) return;

        pulseTimer = Mathf.Max(1.6f, pulseInterval - (pulseLevel - 1) * 0.35f);
        float radius = pulseBaseRadius + (pulseLevel - 1) * 0.5f;
        float sqrRadius = radius * radius;
        float dmg = pulseDamage + (pulseLevel - 1) * 4f;

        // Trigger visual ring
        pulseVisualOrigin = origin;
        pulseVisualMaxRadius = radius;
        pulseVisualTimer = pulseVisualDuration;
        if (pulseRing != null) pulseRing.enabled = true;

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(0.12f, 0.12f);

        var enemies = EnemyManager.Instance.ActiveEnemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyBase e = enemies[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;

            Vector2 offset = (Vector2)e.transform.position - origin;
            if (offset.sqrMagnitude <= sqrRadius)
            {
                Vector2 dir = offset.sqrMagnitude > 0.001f ? offset.normalized : Vector2.up;
                e.TakeDamage(dmg, dir * pulseKnockback);
            }
        }
    }

    private void UpdateShockwaveVisual(float dt)
    {
        if (pulseRing == null || !pulseRing.enabled) return;

        pulseVisualTimer -= dt;
        if (pulseVisualTimer <= 0f)
        {
            pulseRing.enabled = false;
            return;
        }

        float t = 1f - Mathf.Clamp01(pulseVisualTimer / Mathf.Max(0.01f, pulseVisualDuration));
        // Ease-out expansion so the blast feels snappy
        float easeOut = 1f - (1f - t) * (1f - t);
        float currentRadius = Mathf.Lerp(0.25f, pulseVisualMaxRadius, easeOut);
        float alpha = 1f - t;

        Color c = pulseColor;
        c.a = alpha;
        pulseRing.startColor = c;
        pulseRing.endColor = c;
        pulseRing.startWidth = pulseLineWidth * alpha;
        pulseRing.endWidth = pulseLineWidth * alpha;

        for (int i = 0; i < pulseSegments; i++)
        {
            float rad = (i * (360f / pulseSegments)) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(
                pulseVisualOrigin.x + Mathf.Cos(rad) * currentRadius,
                pulseVisualOrigin.y + Mathf.Sin(rad) * currentRadius,
                0f
            );
            pulseRing.SetPosition(i, p);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < wingmen.Count; i++)
            if (wingmen[i] != null) Destroy(wingmen[i].gameObject);
        for (int i = 0; i < orbitals.Count; i++)
            if (orbitals[i] != null) Destroy(orbitals[i].gameObject);
    }
}