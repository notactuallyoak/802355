using System.Collections.Generic;
using UnityEngine;

public class PlayerOrdnanceUpgrades : MonoBehaviour
{
    [Header("Wingman (Side Drones)")]
    [SerializeField] private GameObject wingmanPrefab;
    [SerializeField] private GameObject wingmanBulletPrefab;
    [SerializeField] private float wingmanOrbitRadius = 1.25f;
    [SerializeField] private float wingmanFireInterval = 0.75f;
    [SerializeField] private float wingmanDamage = 4f;
    [SerializeField] private float wingmanBulletSpeed = 14f;
    [SerializeField] private float wingmanRange = 10f;
    [SerializeField] private float wingmanRecoilDistance = 0.24f;
    [SerializeField] private float wingmanRecoilRecoverSpeed = 14f;

    [Header("Orbitals (Rotating Energy Orbs)")]
    [SerializeField] private GameObject orbitalPrefab;
    [SerializeField] private float orbitalRadius = 1.8f;
    [SerializeField] private float orbitalRadiusPerLevel = 0.18f;
    [SerializeField] private float orbitalSpeedDeg = 180f;
    [SerializeField] private float orbitalSpeedPerLevel = 28f;
    [SerializeField] private float orbitalDamage = 6f;
    [SerializeField] private float orbitalHitRadius = 0.55f;
    [SerializeField] private float orbitalHitCooldown = 0.35f;
    [SerializeField] private float orbitalHitCooldownReductionPerLevel = 0.04f;
    [SerializeField] private float minOrbitalHitCooldown = 0.15f;

    [Header("Orbital Bullet-Clearing Shield")]
    [SerializeField] private bool orbitalsClearBullets = true;
    [SerializeField] private string enemyBulletTag = "EnemyBullet";
    [SerializeField] private float orbitalBulletClearRadius = 0.6f;
    [SerializeField] private float orbitalBulletRespawnTime = 2.5f;

    [Header("Homing Missiles")]
    [SerializeField] private GameObject missilePrefab;
    [SerializeField] private float missileInterval = 3.2f;
    [SerializeField] private float missileDamage = 12f;
    [SerializeField] private float missileSpeed = 9f;
    [SerializeField] private float missileTurnRate = 360f;
    [SerializeField] private float missileLifetime = 3.5f;

    [Header("Homing Missile FX (Jet Contrail + Blast)")]
    [SerializeField] private float missileTrailTime = 0.42f;
    [SerializeField] private float missileTrailStartWidth = 0.24f;
    [SerializeField] private float missileExhaustInterval = 0.025f;
    [SerializeField] private int missileImpactSparks = 10;
    [SerializeField] private float missileImpactRingSize = 2.4f;

    [Header("Shockwave Pulse")]
    [SerializeField] private float pulseInterval = 4f;
    [SerializeField] private float pulseBaseRadius = 3.2f;
    [SerializeField] private float pulseRadiusPerLevel = 1.1f;
    [SerializeField] private float pulseDamage = 10f;
    [SerializeField] private float pulseKnockback = 9f;

    [Header("Shockwave Visual")]
    [SerializeField] private Color pulseColor = new Color(0.25f, 0.9f, 1f, 1f);
    [SerializeField] private float pulseChargeDuration = 0.45f;
    [SerializeField] private float pulseChargeStartRadius = 2.0f;
    [SerializeField] private float pulseVisualDuration = 0.32f;
    [SerializeField] private float pulseVisualDurationPerLevel = 0.04f;
    [SerializeField] private float pulseLineWidth = 0.24f;
    [SerializeField] private int pulseSegments = 36;

    private LineRenderer pulseRing;
    private bool isPulseCharging;
    private float pulseChargeTimer;
    private float pulseChargeSparkTimer;
    private float pulseVisualTimer;
    private float pulseActiveVisualDuration;
    private float pulseVisualMaxRadius;
    private Vector2 pulseVisualOrigin;

    private readonly List<Transform> wingmen = new List<Transform>();
    private readonly List<Vector2> wingmanRecoilOffsets = new List<Vector2>();
    private readonly List<Transform> orbitals = new List<Transform>();
    private readonly List<float> orbitalRespawnTimers = new List<float>();
    private readonly Dictionary<int, float> orbitalHitTimers = new Dictionary<int, float>();
    private readonly List<ActiveMissile> missiles = new List<ActiveMissile>();

    private struct ActiveMissile
    {
        public Transform transform;
        public TrailRenderer trail;
        public Vector2 velocity;
        public float life;
        public float damage;
        public float exhaustTimer;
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
        pulseRing.sortingOrder = 1500;
        pulseRing.material = ProceduralFX.TrailMaterial;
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
                while (orbitalRespawnTimers.Count < orbitals.Count)
                    orbitalRespawnTimers.Add(0f);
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
        for (int i = wingmen.Count - 1; i >= 0; i--)
        {
            if (wingmen[i] == null)
            {
                wingmen.RemoveAt(i);
                if (i < wingmanRecoilOffsets.Count)
                    wingmanRecoilOffsets.RemoveAt(i);
            }
        }

        if (wingmanLevel <= 0 || wingmen.Count == 0) return;

        while (wingmanRecoilOffsets.Count < wingmen.Count)
            wingmanRecoilOffsets.Add(Vector2.zero);

        float recoilT = 1f - Mathf.Exp(-wingmanRecoilRecoverSpeed * dt);
        for (int i = 0; i < wingmen.Count; i++)
        {
            wingmanRecoilOffsets[i] = Vector2.Lerp(wingmanRecoilOffsets[i], Vector2.zero, recoilT);

            float angle = (i * (360f / wingmen.Count) + 90f) * Mathf.Deg2Rad;
            Vector2 orbitOffset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * wingmanOrbitRadius;
            wingmen[i].position = origin + orbitOffset + wingmanRecoilOffsets[i];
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
            wingmen[i].rotation = Quaternion.Euler(0f, 0f, rotZ);

            wingmanRecoilOffsets[i] -= dir * wingmanRecoilDistance;

            Vector2 muzzlePos = (Vector2)wingmen[i].position + dir * 0.30f;
            ProceduralFX.SpawnDot(muzzlePos, Vector2.zero, 0.56f, 0.06f, 0.11f, new Color(1f, 0.96f, 0.6f, 1f), 14);
            Vector2 perp = new Vector2(-dir.y, dir.x);
            ProceduralFX.SpawnDot(muzzlePos, (dir + perp * 0.75f) * 3.0f, 0.24f, 0.04f, 0.12f, new Color(1f, 0.75f, 0.2f, 0.95f), 13);
            ProceduralFX.SpawnDot(muzzlePos, (dir - perp * 0.75f) * 3.0f, 0.24f, 0.04f, 0.12f, new Color(1f, 0.75f, 0.2f, 0.95f), 13);

            GameObject bullet = ObjectPoolManager.Instance.Spawn(wingmanBulletPrefab, wingmen[i].position, Quaternion.Euler(0f, 0f, rotZ));
            if (bullet != null && bullet.TryGetComponent(out PlayerProjectile proj))
            {
                proj.Init(dmg, wingmanBulletSpeed, 1f, 0, 0);
            }
        }
    }

    private void UpdateOrbitals(Vector2 origin, float dt)
    {
        for (int i = orbitals.Count - 1; i >= 0; i--)
        {
            if (orbitals[i] == null)
            {
                orbitals.RemoveAt(i);
                if (i < orbitalRespawnTimers.Count)
                    orbitalRespawnTimers.RemoveAt(i);
            }
        }

        if (orbitalLevel <= 0 || orbitals.Count == 0) return;

        while (orbitalRespawnTimers.Count < orbitals.Count)
            orbitalRespawnTimers.Add(0f);

        // Faster spin & wider orbit per level
        float currentSpeed = orbitalSpeedDeg + (orbitalLevel - 1) * orbitalSpeedPerLevel;
        float currentRadius = orbitalRadius + (orbitalLevel - 1) * orbitalRadiusPerLevel;
        float currentHitCooldown = Mathf.Max(
            minOrbitalHitCooldown,
            orbitalHitCooldown - (orbitalLevel - 1) * orbitalHitCooldownReductionPerLevel
        );

        orbitalAngle += currentSpeed * dt;
        float dmg = orbitalDamage + (orbitalLevel - 1) * 2f;
        float sqrHit = orbitalHitRadius * orbitalHitRadius;
        float sqrBulletHit = orbitalBulletClearRadius * orbitalBulletClearRadius;

        var enemies = EnemyManager.Instance != null ? EnemyManager.Instance.ActiveEnemies : null;
        float now = Time.time;

        // Grab enemy bullets once per frame if bullet-clearing is enabled
        GameObject[] enemyBullets = null;
        if (orbitalsClearBullets && !string.IsNullOrEmpty(enemyBulletTag))
        {
            try
            {
                enemyBullets = GameObject.FindGameObjectsWithTag(enemyBulletTag);
            }
            catch (UnityException)
            {
                enemyBullets = null;
            }
        }

        for (int i = 0; i < orbitals.Count; i++)
        {
            float rad = (orbitalAngle + i * (360f / orbitals.Count)) * Mathf.Deg2Rad;
            Vector2 orbPos = origin + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * currentRadius;
            orbitals[i].position = orbPos;

            // Handle respawn cooldown after clearing a bullet
            if (orbitalRespawnTimers[i] > 0f)
            {
                orbitalRespawnTimers[i] -= dt;
                if (orbitalRespawnTimers[i] <= 0f)
                {
                    orbitalRespawnTimers[i] = 0f;
                    orbitals[i].gameObject.SetActive(true);
                    ProceduralFX.SpawnRing(orbPos, 0.15f, 0.85f, 0.16f, new Color(0.35f, 0.95f, 1f, 0.85f), 16);
                }
                continue;
            }

            // Bullet-clearing shield check (consumes this orbital temporarily)
            if (enemyBullets != null)
            {
                bool clearedBullet = false;
                for (int b = 0; b < enemyBullets.Length; b++)
                {
                    GameObject bullet = enemyBullets[b];
                    if (bullet == null || !bullet.activeInHierarchy) continue;

                    if (((Vector2)bullet.transform.position - orbPos).sqrMagnitude <= sqrBulletHit)
                    {
                        if (ObjectPoolManager.Instance != null)
                            ObjectPoolManager.Instance.Despawn(bullet);
                        else
                            Destroy(bullet);

                        ProceduralFX.SpawnBurst(
                            orbPos,
                            new Color(0.35f, 0.95f, 1f, 0.95f),
                            Color.white,
                            5,
                            1.1f,
                            2.2f,
                            4.2f,
                            0.18f,
                            18
                        );

                        orbitals[i].gameObject.SetActive(false);
                        orbitalRespawnTimers[i] = orbitalBulletRespawnTime;
                        clearedBullet = true;
                        break;
                    }
                }

                if (clearedBullet) continue;
            }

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
                        orbitalHitTimers[id] = now + currentHitCooldown;
                        Vector2 pushDir = diff.sqrMagnitude > 0.001f ? diff.normalized : (orbPos - origin).normalized;
                        enemy.TakeDamage(dmg, pushDir * 4f);

                        Vector2 hitPos = Vector2.Lerp(orbPos, enemy.transform.position, 0.5f);
                        ProceduralFX.SpawnRing(hitPos, 0.18f, 0.72f, 0.14f, new Color(0.35f, 0.95f, 1f, 0.9f), 16);
                        ProceduralFX.SpawnDot(hitPos, pushDir * 3.8f, 0.30f, 0.04f, 0.15f, new Color(0.45f, 0.95f, 1f, 0.95f), 17);
                        ProceduralFX.SpawnDot(hitPos, -pushDir * 2.6f, 0.24f, 0.04f, 0.13f, Color.white, 18);
                        ProceduralFX.SpawnDot(hitPos, new Vector2(-pushDir.y, pushDir.x) * 3.0f, 0.20f, 0.04f, 0.12f, Color.white, 18);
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
                int count = 1 + (missileLevel - 1) / 2;
                float dmg = missileDamage + (missileLevel - 1) * 3f;

                for (int i = 0; i < count; i++)
                {
                    float ang = (Random.value * 360f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    GameObject mObj = ObjectPoolManager.Instance.Spawn(missilePrefab, origin, Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg));
                    if (mObj != null)
                    {
                        TrailRenderer tr = EnsureMissileTrail(mObj);
                        tr.Clear();
                        tr.emitting = true;

                        ProceduralFX.SpawnDot(origin + dir * 0.2f, -dir * 2.5f, 0.36f, 0.06f, 0.16f, new Color(1f, 0.85f, 0.45f, 0.9f), 14);

                        missiles.Add(new ActiveMissile
                        {
                            transform = mObj.transform,
                            trail = tr,
                            velocity = dir * missileSpeed,
                            life = missileLifetime,
                            damage = dmg,
                            exhaustTimer = 0f
                        });
                    }
                }
            }
        }

        for (int i = missiles.Count - 1; i >= 0; i--)
        {
            var m = missiles[i];
            m.life -= dt;
            if (m.transform == null || !m.transform.gameObject.activeInHierarchy || m.life <= 0f)
            {
                if (m.trail != null)
                {
                    m.trail.emitting = false;
                    m.trail.Clear();
                }

                if (m.transform != null && m.transform.gameObject.activeInHierarchy)
                {
                    SpawnMissileExplosion(m.transform.position, false);
                    if (ObjectPoolManager.Instance != null)
                        ObjectPoolManager.Instance.Despawn(m.transform.gameObject);
                }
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
                    if (m.trail != null)
                    {
                        m.trail.emitting = false;
                        m.trail.Clear();
                    }
                    SpawnMissileExplosion(pos, true);
                    if (ObjectPoolManager.Instance != null)
                        ObjectPoolManager.Instance.Despawn(m.transform.gameObject);
                    missiles.RemoveAt(i);
                    continue;
                }
            }

            pos += m.velocity * dt;
            m.transform.position = pos;
            m.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(m.velocity.y, m.velocity.x) * Mathf.Rad2Deg);

            m.exhaustTimer -= dt;
            if (m.exhaustTimer <= 0f)
            {
                m.exhaustTimer = missileExhaustInterval;
                Vector2 backDir = m.velocity.sqrMagnitude > 0.001f ? -m.velocity.normalized : Vector2.left;
                Vector2 tailPos = pos + backDir * 0.22f + Random.insideUnitCircle * 0.06f;
                Color tailCol = Random.value > 0.4f
                    ? new Color(1f, 0.55f, 0.12f, 0.95f)
                    : new Color(1f, 0.94f, 0.6f, 0.9f);

                ProceduralFX.SpawnDot(tailPos, backDir * Random.Range(0.8f, 2.0f) + Random.insideUnitCircle * 0.5f, 0.24f, 0.04f, 0.18f, tailCol, 11);
            }

            missiles[i] = m;
        }
    }

    private TrailRenderer EnsureMissileTrail(GameObject missileObj)
    {
        TrailRenderer tr = missileObj.GetComponent<TrailRenderer>();
        if (tr == null)
            tr = missileObj.AddComponent<TrailRenderer>();

        tr.material = ProceduralFX.TrailMaterial;
        tr.time = missileTrailTime;
        tr.minVertexDistance = 0.08f;
        tr.startWidth = missileTrailStartWidth;
        tr.endWidth = 0.02f;
        tr.numCornerVertices = 2;
        tr.numCapVertices = 2;
        tr.sortingOrder = 10;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;

        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.98f, 0.8f), 0f),
                new GradientColorKey(new Color(1f, 0.52f, 0.10f), 0.22f),
                new GradientColorKey(new Color(0.92f, 0.92f, 0.95f), 0.65f),
                new GradientColorKey(new Color(0.80f, 0.80f, 0.85f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.25f),
                new GradientAlphaKey(0.45f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        tr.colorGradient = grad;
        return tr;
    }

    private void SpawnMissileExplosion(Vector2 pos, bool hitEnemy)
    {
        if (!hitEnemy)
        {
            ProceduralFX.SpawnRing(pos, 0.3f, missileImpactRingSize * 0.65f, 0.16f, new Color(0.9f, 0.85f, 0.75f, 0.5f), 19);
            return;
        }

        ProceduralFX.SpawnBurst(
            pos,
            new Color(1f, 0.48f, 0.08f, 0.95f),
            new Color(1f, 0.85f, 0.22f, 1f),
            missileImpactSparks,
            missileImpactRingSize,
            3.8f,
            7.2f,
            0.24f,
            19
        );
        ProceduralFX.SpawnRing(pos, 0.2f, missileImpactRingSize * 0.65f, 0.16f, new Color(1f, 0.98f, 0.78f, 1f), 21);
        ProceduralFX.SpawnDot(pos, Vector2.zero, 0.85f, 0.08f, 0.12f, new Color(1f, 0.98f, 0.82f, 1f), 22);

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(0.14f, 0.11f);
    }

    private void UpdateShockwavePulse(Vector2 origin, float dt)
    {
        if (pulseLevel <= 0 || EnemyManager.Instance == null) return;

        if (isPulseCharging)
        {
            pulseChargeTimer -= dt;
            pulseChargeSparkTimer -= dt;

            if (pulseChargeSparkTimer <= 0f)
            {
                pulseChargeSparkTimer = 0.04f;
                for (int i = 0; i < 2; i++)
                {
                    float ang = Random.value * Mathf.PI * 2f;
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    Vector2 spawnPos = origin + dir * (pulseChargeStartRadius * Random.Range(0.85f, 1.1f));
                    Color sparkCol = Random.value > 0.35f
                        ? new Color(pulseColor.r, pulseColor.g, pulseColor.b, 0.95f)
                        : Color.white;
                    ProceduralFX.SpawnDot(spawnPos, -dir * Random.Range(4.8f, 6.8f), 0.22f, 0.04f, 0.20f, sparkCol, 15);
                }
            }

            if (pulseChargeTimer <= 0f)
            {
                isPulseCharging = false;
                FireShockwave(origin);
            }
            return;
        }

        pulseTimer -= dt;
        if (pulseTimer > 0f) return;

        isPulseCharging = true;
        pulseChargeTimer = Mathf.Max(0.1f, pulseChargeDuration);
        pulseChargeSparkTimer = 0f;
        if (pulseRing != null) pulseRing.enabled = true;
    }

    private void FireShockwave(Vector2 origin)
    {
        pulseTimer = Mathf.Max(1.6f, pulseInterval - (pulseLevel - 1) * 0.35f);
        float radius = pulseBaseRadius + (pulseLevel - 1) * pulseRadiusPerLevel;
        float sqrRadius = radius * radius;
        float dmg = pulseDamage + (pulseLevel - 1) * 4f;

        pulseVisualOrigin = origin;
        pulseVisualMaxRadius = radius;
        pulseActiveVisualDuration = pulseVisualDuration + (pulseLevel - 1) * pulseVisualDurationPerLevel;
        pulseVisualTimer = pulseActiveVisualDuration;
        if (pulseRing != null) pulseRing.enabled = true;

        ProceduralFX.SpawnRing(origin, 0.3f, radius * 1.6f, 0.22f, new Color(1f, 1f, 1f, 0.85f), 20);
        ProceduralFX.SpawnDot(origin, Vector2.zero, 1.1f, 0.1f, 0.12f, new Color(0.7f, 0.98f, 1f, 0.95f), 21);

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(0.20f, 0.16f);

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

        if (isPulseCharging)
        {
            float p = 1f - Mathf.Clamp01(pulseChargeTimer / Mathf.Max(0.01f, pulseChargeDuration));
            float easeIn = p * p;
            float currentRadius = Mathf.Lerp(pulseChargeStartRadius, 0.22f, easeIn);
            float alpha = Mathf.Lerp(0.35f, 1f, p);
            float width = Mathf.Lerp(pulseLineWidth * 0.45f, pulseLineWidth * 1.15f, p);

            Color c = Color.Lerp(pulseColor, Color.white, p * 0.65f);
            c.a = alpha;
            pulseRing.startColor = c;
            pulseRing.endColor = c;
            pulseRing.startWidth = width;
            pulseRing.endWidth = width;

            Vector2 center = transform.position;
            for (int i = 0; i < pulseSegments; i++)
            {
                float rad = (i * (360f / pulseSegments)) * Mathf.Deg2Rad;
                pulseRing.SetPosition(i, new Vector3(
                    center.x + Mathf.Cos(rad) * currentRadius,
                    center.y + Mathf.Sin(rad) * currentRadius,
                    0f
                ));
            }
            return;
        }

        pulseVisualTimer -= dt;
        if (pulseVisualTimer <= 0f)
        {
            pulseRing.enabled = false;
            return;
        }

        float t = 1f - Mathf.Clamp01(pulseVisualTimer / Mathf.Max(0.01f, pulseActiveVisualDuration));
        float easeOut = 1f - Mathf.Pow(1f - t, 3f);
        float expandRadius = Mathf.Lerp(0.25f, pulseVisualMaxRadius, easeOut);
        float expandAlpha = 1f - t;

        Color blastColor = Color.Lerp(Color.white, pulseColor, Mathf.Clamp01(t * 2.5f));
        blastColor.a = expandAlpha;
        pulseRing.startColor = blastColor;
        pulseRing.endColor = blastColor;
        pulseRing.startWidth = pulseLineWidth * (1.25f - t * 0.9f);
        pulseRing.endWidth = pulseLineWidth * (1.25f - t * 0.9f);

        for (int i = 0; i < pulseSegments; i++)
        {
            float rad = (i * (360f / pulseSegments)) * Mathf.Deg2Rad;
            pulseRing.SetPosition(i, new Vector3(
                pulseVisualOrigin.x + Mathf.Cos(rad) * expandRadius,
                pulseVisualOrigin.y + Mathf.Sin(rad) * expandRadius,
                0f
            ));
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