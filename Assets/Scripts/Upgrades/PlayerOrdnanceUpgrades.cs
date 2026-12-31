using System.Collections;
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

    private readonly List<Vector2> wingmanRecoilOffsets = new List<Vector2>();

    [Header("Orbitals (Rotating Energy Orbs)")]
    [SerializeField] private GameObject orbitalPrefab;
    [SerializeField] private float orbitalRadius = 1.8f;
    [SerializeField] private float orbitalSpeedDeg = 180f;
    [SerializeField] private float orbitalDamage = 6f;
    [SerializeField] private float orbitalHitRadius = 0.55f;
    [SerializeField] private float orbitalHitCooldown = 0.35f;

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
    [SerializeField] private float pulseDamage = 10f;
    [SerializeField] private float pulseKnockback = 9f;

    [Header("Shockwave Visual")]
    [SerializeField] private Color pulseColor = new Color(0.25f, 0.9f, 1f, 1f);
    [SerializeField] private float pulseChargeDuration = 0.45f;
    [SerializeField] private float pulseChargeStartRadius = 2.0f;
    [SerializeField] private float pulseVisualDuration = 0.32f;
    [SerializeField] private float pulseLineWidth = 0.24f;
    [SerializeField] private int pulseSegments = 36;

    private LineRenderer pulseRing;
    private bool isPulseCharging;
    private float pulseChargeTimer;
    private float pulseChargeSparkTimer;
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

    // Runtime pooled pixel-crisp FX
    private static Sprite cachedDotSprite;
    private static Sprite cachedRingSprite;
    private static Material cachedTrailMaterial;
    private static readonly Queue<SpriteRenderer> dotPool = new Queue<SpriteRenderer>();
    private static readonly Queue<SpriteRenderer> ringPool = new Queue<SpriteRenderer>();
    private static Transform fxContainer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetFxPool()
    {
        cachedDotSprite = null;
        cachedRingSprite = null;
        cachedTrailMaterial = null;
        dotPool.Clear();
        ringPool.Clear();
        fxContainer = null;
    }

    private void Awake()
    {
        GameObject ringObj = new GameObject("ShockwaveRingFX");
        ringObj.transform.SetParent(transform, false);

        pulseRing = ringObj.AddComponent<LineRenderer>();
        pulseRing.useWorldSpace = true;
        pulseRing.loop = true;
        pulseRing.positionCount = pulseSegments;
        pulseRing.sortingOrder = 1500;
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

            // Kick the drone backward slightly on fire
            wingmanRecoilOffsets[i] -= dir * wingmanRecoilDistance;

            // Slightly bigger muzzle flash + side sparks
            Vector2 muzzlePos = (Vector2)wingmen[i].position + dir * 0.30f;
            SpawnFxDot(muzzlePos, Vector2.zero, 0.56f, 0.06f, 0.11f, new Color(1f, 0.96f, 0.6f, 1f), 14);
            Vector2 perp = new Vector2(-dir.y, dir.x);
            SpawnFxDot(muzzlePos, (dir + perp * 0.75f) * 3.0f, 0.4f, 0.04f, 0.12f, new Color(1f, 0.75f, 0.2f, 0.95f), 13);
            SpawnFxDot(muzzlePos, (dir - perp * 0.75f) * 3.0f, 0.4f, 0.04f, 0.12f, new Color(1f, 0.75f, 0.2f, 0.95f), 13);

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

                        // Crisp energy hit burst on contact
                        Vector2 hitPos = Vector2.Lerp(orbPos, enemy.transform.position, 0.5f);
                        SpawnFxRing(hitPos, 0.18f, 0.72f, 0.14f, new Color(0.35f, 0.95f, 1f, 0.9f), 16);
                        SpawnFxDot(hitPos, pushDir * 3.8f, 0.30f, 0.04f, 0.15f, new Color(0.45f, 0.95f, 1f, 0.95f), 17);
                        SpawnFxDot(hitPos, -pushDir * 2.6f, 0.24f, 0.04f, 0.13f, Color.white, 18);
                        SpawnFxDot(hitPos, new Vector2(-pushDir.y, pushDir.x) * 3.0f, 0.20f, 0.04f, 0.12f, Color.white, 18);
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

                        // Quick launch puff
                        SpawnFxDot(origin + dir * 0.2f, -dir * 2.5f, 0.36f, 0.06f, 0.16f, new Color(1f, 0.85f, 0.45f, 0.9f), 14);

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

        // Move active missiles & check hits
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

            // Extra ember sparks crackling behind the continuous contrail line
            m.exhaustTimer -= dt;
            if (m.exhaustTimer <= 0f)
            {
                m.exhaustTimer = missileExhaustInterval;
                Vector2 backDir = m.velocity.sqrMagnitude > 0.001f ? -m.velocity.normalized : Vector2.left;
                Vector2 tailPos = pos + backDir * 0.22f + Random.insideUnitCircle * 0.06f;
                Color tailCol = Random.value > 0.4f
                    ? new Color(1f, 0.55f, 0.12f, 0.95f)
                    : new Color(1f, 0.94f, 0.6f, 0.9f);

                SpawnFxDot(tailPos, backDir * Random.Range(0.8f, 2.0f) + Random.insideUnitCircle * 0.5f, 0.24f, 0.04f, 0.18f, tailCol, 11);
            }

            missiles[i] = m;
        }
    }

    private TrailRenderer EnsureMissileTrail(GameObject missileObj)
    {
        EnsureFxAssets();

        TrailRenderer tr = missileObj.GetComponent<TrailRenderer>();
        if (tr == null)
            tr = missileObj.AddComponent<TrailRenderer>();

        tr.material = cachedTrailMaterial;
        tr.time = missileTrailTime;
        tr.minVertexDistance = 0.08f;
        tr.startWidth = missileTrailStartWidth;
        tr.endWidth = 0.02f;
        tr.numCornerVertices = 2;
        tr.numCapVertices = 2;
        tr.sortingOrder = 10;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;

        // Hot white-orange nozzle fading into a crisp plane-like smoke ribbon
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
        Color outerRingCol = hitEnemy
            ? new Color(1f, 0.48f, 0.08f, 0.95f)
            : new Color(0.9f, 0.85f, 0.75f, 0.5f);

        float ringEnd = hitEnemy ? missileImpactRingSize : missileImpactRingSize * 0.65f;
        SpawnFxRing(pos, 0.3f, ringEnd, hitEnemy ? 0.24f : 0.16f, outerRingCol, 19);

        if (!hitEnemy) return;

        // Second inner white-hot shockwave ring
        SpawnFxRing(pos, 0.2f, ringEnd * 0.65f, 0.16f, new Color(1f, 0.98f, 0.78f, 1f), 21);

        // Big flash core
        SpawnFxDot(pos, Vector2.zero, 0.85f, 0.08f, 0.12f, new Color(1f, 0.98f, 0.82f, 1f), 22);

        // Punchy directional blast sparks
        for (int i = 0; i < missileImpactSparks; i++)
        {
            float angle = (i * (360f / missileImpactSparks) + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Color col = (i % 3 == 0)
                ? Color.white
                : (i % 2 == 0)
                    ? new Color(1f, 0.85f, 0.22f, 1f)
                    : new Color(1f, 0.32f, 0.06f, 0.95f);

            SpawnFxDot(pos, dir * Random.Range(3.8f, 7.2f), Random.Range(0.28f, 0.42f), 0.04f, Random.Range(0.20f, 0.32f), col, 20);
        }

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
                    SpawnFxDot(spawnPos, -dir * Random.Range(4.8f, 6.8f), 0.22f, 0.04f, 0.20f, sparkCol, 15);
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
        float radius = pulseBaseRadius + (pulseLevel - 1) * 0.5f;
        float sqrRadius = radius * radius;
        float dmg = pulseDamage + (pulseLevel - 1) * 4f;

        pulseVisualOrigin = origin;
        pulseVisualMaxRadius = radius;
        pulseVisualTimer = pulseVisualDuration;
        if (pulseRing != null) pulseRing.enabled = true;

        // Extra punchy secondary white flash ring + core pop
        SpawnFxRing(origin, 0.3f, radius * 1.6f, 0.22f, new Color(1f, 1f, 1f, 0.85f), 20);
        SpawnFxDot(origin, Vector2.zero, 1.1f, 0.1f, 0.12f, new Color(0.7f, 0.98f, 1f, 0.95f), 21);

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

        // Phase 1: Contracting charge ring following the player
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

        // Phase 2: Expanding blast ring
        pulseVisualTimer -= dt;
        if (pulseVisualTimer <= 0f)
        {
            pulseRing.enabled = false;
            return;
        }

        float t = 1f - Mathf.Clamp01(pulseVisualTimer / Mathf.Max(0.01f, pulseVisualDuration));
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

    private void SpawnFxDot(Vector2 pos, Vector2 velocity, float startScale, float endScale, float duration, Color color, int sortingOrder)
    {
        EnsureFxAssets();
        SpriteRenderer sr = dotPool.Count > 0 ? dotPool.Dequeue() : CreateFxSprite("OrdnanceDot", cachedDotSprite);
        sr.transform.position = pos;
        sr.transform.localScale = Vector3.one * startScale;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        sr.gameObject.SetActive(true);
        StartCoroutine(AnimateDot(sr, velocity, startScale, endScale, duration, color));
    }

    private void SpawnFxRing(Vector2 pos, float startScale, float endScale, float duration, Color color, int sortingOrder)
    {
        EnsureFxAssets();
        SpriteRenderer sr = ringPool.Count > 0 ? ringPool.Dequeue() : CreateFxSprite("OrdnanceRing", cachedRingSprite);
        sr.transform.position = pos;
        sr.transform.localScale = Vector3.one * startScale;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        sr.gameObject.SetActive(true);
        StartCoroutine(AnimateRing(sr, startScale, endScale, duration, color));
    }

    private static SpriteRenderer CreateFxSprite(string name, Sprite sprite)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(fxContainer, false);
        go.SetActive(false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        return sr;
    }

    private static IEnumerator AnimateDot(SpriteRenderer sr, Vector2 velocity, float startScale, float endScale, float duration, Color startColor)
    {
        float t = 0f;
        while (t < duration && sr != null && sr.gameObject.activeSelf)
        {
            float dt = Time.deltaTime;
            t += dt;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            sr.transform.position += (Vector3)(velocity * dt);
            velocity *= Mathf.Clamp01(1f - 6f * dt);
            float s = Mathf.Lerp(startScale, endScale, p);
            sr.transform.localScale = new Vector3(s, s, 1f);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, p));
            yield return null;
        }
        if (sr != null)
        {
            sr.gameObject.SetActive(false);
            dotPool.Enqueue(sr);
        }
    }

    private static IEnumerator AnimateRing(SpriteRenderer sr, float startScale, float endScale, float duration, Color startColor)
    {
        float t = 0f;
        while (t < duration && sr != null && sr.gameObject.activeSelf)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            float s = Mathf.Lerp(startScale, endScale, ease);
            sr.transform.localScale = new Vector3(s, s, 1f);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, p));
            yield return null;
        }
        if (sr != null)
        {
            sr.gameObject.SetActive(false);
            ringPool.Enqueue(sr);
        }
    }

    private static void EnsureFxAssets()
    {
        if (fxContainer == null)
        {
            GameObject container = new GameObject("OrdnanceFxPool");
            fxContainer = container.transform;
        }

        if (cachedTrailMaterial == null)
        {
            Shader s = Shader.Find("Sprites/Default");
            cachedTrailMaterial = new Material(s);
        }

        if (cachedDotSprite == null)
        {
            const int size = 4;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedDotSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 8f);
        }

        if (cachedRingSprite == null)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, (d >= c - 5f && d <= c - 1f) ? 1f : 0f));
                }
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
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