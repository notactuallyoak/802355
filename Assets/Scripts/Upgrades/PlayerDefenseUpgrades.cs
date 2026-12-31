using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
public class PlayerDefenseUpgrades : MonoBehaviour
{
    [Header("Auto-Repair (HP Regen)")]
    [SerializeField] private float baseRegenInterval = 6f;
    [SerializeField] private float regenIntervalReductionPerLevel = 0.8f;
    [SerializeField] private float minRegenInterval = 1.5f;

    [Header("Energy Shield (Block 1 Hit)")]
    private GameObject shieldVisual; // Optional custom sprite; leave empty for auto ring
    [SerializeField] private float baseShieldCooldown = 14f;
    [SerializeField] private float shieldCooldownReductionPerLevel = 2f;
    [SerializeField] private float minShieldCooldown = 4f;

    [Header("Auto Shield Ring Visual")]
    [SerializeField] private float shieldRingRadius = 0.85f;
    [SerializeField] private float shieldRingWidth = 0.08f;
    [SerializeField] private int shieldRingSegments = 24;
    [SerializeField] private Color shieldRingColor = new Color(0.25f, 0.9f, 1f, 0.9f);
    [SerializeField] private int shieldRingSortingOrder = 1500;

    [Header("Afterburner (Dash Fire Wave)")]
    [SerializeField] private float afterburnerBaseDamage = 8f;
    [SerializeField] private float afterburnerDamagePerLevel = 4f;
    [SerializeField] private float afterburnerRadius = 2.6f;
    [SerializeField] private float afterburnerKnockback = 6f;

    [Header("Afterburner Runtime FX")]
    [SerializeField] private int afterburnerStreakCount = 6;
    [SerializeField] private int afterburnerSparkCount = 14;
    [SerializeField] private int afterburnerSortingOrder = 25;

    private PlayerStats stats;
    private LineRenderer autoShieldRing;

    private int autoRepairLevel;
    private float regenTimer;

    private int shieldLevel;
    private bool shieldReady;
    private float shieldTimer;

    private int afterburnerLevel;

    public bool IsShieldReady => shieldLevel > 0 && shieldReady;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();

        if (shieldVisual == null)
            CreateAutoShieldRing();

        SetShieldVisualActive(false);
    }

    private void OnEnable()
    {
        UpgradeManager.OnUpgradeApplied += HandleUpgradeApplied;
        SetShieldVisualActive(IsShieldReady);
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradeApplied -= HandleUpgradeApplied;
    }

    private void CreateAutoShieldRing()
    {
        GameObject ringObj = new GameObject("AutoShieldRingFX");
        ringObj.transform.SetParent(transform, false);

        autoShieldRing = ringObj.AddComponent<LineRenderer>();
        autoShieldRing.useWorldSpace = false; // Follows the player automatically
        autoShieldRing.loop = true;
        autoShieldRing.positionCount = shieldRingSegments;
        autoShieldRing.startWidth = shieldRingWidth;
        autoShieldRing.endWidth = shieldRingWidth;
        autoShieldRing.startColor = shieldRingColor;
        autoShieldRing.endColor = shieldRingColor;
        autoShieldRing.sortingOrder = shieldRingSortingOrder;
        autoShieldRing.material = ProceduralFX.TrailMaterial;

        for (int i = 0; i < shieldRingSegments; i++)
        {
            float rad = (i * (360f / shieldRingSegments)) * Mathf.Deg2Rad;
            autoShieldRing.SetPosition(i, new Vector3(
                Mathf.Cos(rad) * shieldRingRadius,
                Mathf.Sin(rad) * shieldRingRadius,
                0f
            ));
        }

        autoShieldRing.enabled = false;
    }

    private void SetShieldVisualActive(bool active)
    {
        if (shieldVisual != null)
            shieldVisual.SetActive(active);
        if (autoShieldRing != null)
            autoShieldRing.enabled = active;
    }

    private void HandleUpgradeApplied(UpgradeId id, int newLevel)
    {
        switch (id)
        {
            case UpgradeId.AutoRepair:
                autoRepairLevel = newLevel;
                break;

            case UpgradeId.EnergyShield:
                shieldLevel = newLevel;
                if (!shieldReady)
                {
                    shieldReady = true;
                    shieldTimer = 0f;
                    SetShieldVisualActive(true);
                }
                break;

            case UpgradeId.Afterburner:
                afterburnerLevel = newLevel;
                break;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // Auto-Repair: +1 HP periodically
        if (autoRepairLevel > 0 && stats.currentHp < stats.maxHp)
        {
            float interval = Mathf.Max(minRegenInterval, baseRegenInterval - (autoRepairLevel - 1) * regenIntervalReductionPerLevel);
            regenTimer += dt;
            if (regenTimer >= interval)
            {
                regenTimer = 0f;
                stats.Heal(1f);
            }
        }

        // Energy Shield recharge
        if (shieldLevel > 0 && !shieldReady)
        {
            shieldTimer -= dt;
            if (shieldTimer <= 0f)
            {
                shieldReady = true;
                SetShieldVisualActive(true);
            }
        }
    }

    /// Call this at the top of PlayerController.TakeDamage(). Returns true if the hit was blocked.
    public bool TryAbsorbHit()
    {
        if (!IsShieldReady) return false;

        shieldReady = false;
        shieldTimer = Mathf.Max(minShieldCooldown, baseShieldCooldown - (shieldLevel - 1) * shieldCooldownReductionPerLevel);
        SetShieldVisualActive(false);
        return true;
    }

    /// Call this in PlayerController when Dash starts.
    public void TriggerAfterburner(Vector2 dashOrigin, Vector2 dashDir)
    {
        if (afterburnerLevel <= 0 || EnemyManager.Instance == null) return;

        Vector2 safeDir = dashDir.sqrMagnitude > 0.001f ? dashDir.normalized : Vector2.right;
        float damage = afterburnerBaseDamage + (afterburnerLevel - 1) * afterburnerDamagePerLevel;
        float radius = afterburnerRadius + (afterburnerLevel - 1) * 0.3f;
        float sqrRadius = radius * radius;
        Vector2 blastCenter = dashOrigin - safeDir * 0.8f;

        var enemies = EnemyManager.Instance.ActiveEnemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyBase e = enemies[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;

            Vector2 offset = (Vector2)e.transform.position - blastCenter;
            if (offset.sqrMagnitude <= sqrRadius)
            {
                Vector2 dir = offset.sqrMagnitude > 0.001f ? offset.normalized : -safeDir;
                e.TakeDamage(damage, dir * afterburnerKnockback);
            }
        }

        float scaleFactor = radius / Mathf.Max(0.1f, afterburnerRadius);
        SpawnAfterburnerBurst(blastCenter, safeDir, radius, scaleFactor);
    }

    private void SpawnAfterburnerBurst(Vector2 pos, Vector2 dashDir, float worldRadius, float scaleFactor)
    {
        Vector2 backDir = -dashDir;
        float baseAngle = Mathf.Atan2(backDir.y, backDir.x) * Mathf.Rad2Deg;

        // 1. Expanding AoE blast ring matching actual damage radius
        ProceduralFX.SpawnRing(
            pos,
            worldRadius * 0.35f,
            worldRadius * 2.0f,
            0.28f,
            new Color(1f, 0.52f, 0.12f, 0.95f),
            afterburnerSortingOrder - 1
        );

        // 2. White-hot inner flash core
        ProceduralFX.SpawnStreak(
            pos,
            baseAngle,
            backDir * (2f * scaleFactor),
            new Vector3(1.8f, 1.3f, 1f) * scaleFactor,
            new Vector3(0.4f, 0.2f, 1f) * scaleFactor,
            0.14f,
            new Color(1f, 0.98f, 0.8f, 1f),
            afterburnerSortingOrder + 2
        );

        // 3. Big thruster flame streaks blasting behind the ship
        for (int i = 0; i < afterburnerStreakCount; i++)
        {
            float spread = (afterburnerStreakCount > 1)
                ? Mathf.Lerp(-32f, 32f, i / (float)(afterburnerStreakCount - 1)) + Random.Range(-8f, 8f)
                : Random.Range(-8f, 8f);

            float rad = (baseAngle + spread) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            bool isCenter = Mathf.Abs(spread) < 12f;
            Color col = isCenter
                ? new Color(1f, 0.95f, 0.45f, 1f)
                : new Color(1f, 0.38f, 0.08f, 0.95f);

            ProceduralFX.SpawnStreak(
                pos + backDir * (0.05f * scaleFactor),
                baseAngle + spread,
                dir * (Random.Range(6.5f, 11.5f) * scaleFactor),
                new Vector3(2.1f, 1.25f, 1f) * scaleFactor,
                new Vector3(3.0f, 0.25f, 1f) * scaleFactor,
                Random.Range(0.22f, 0.32f),
                col,
                afterburnerSortingOrder + 1
            );
        }

        // 4. Chunky retro pixel sparks fanning out
        for (int i = 0; i < afterburnerSparkCount; i++)
        {
            float spread = Random.Range(-65f, 65f);
            float rad = (baseAngle + spread) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            Color col = (i % 3 == 0)
                ? new Color(1f, 0.98f, 0.72f, 1f)
                : (i % 2 == 0)
                    ? new Color(1f, 0.75f, 0.18f, 0.95f)
                    : new Color(1f, 0.28f, 0.06f, 0.95f);

            ProceduralFX.SpawnDot(
                pos + Random.insideUnitCircle * (0.2f * scaleFactor),
                dir * (Random.Range(4.5f, 10.5f) * scaleFactor),
                Random.Range(0.45f, 0.85f) * scaleFactor,
                0.08f * scaleFactor,
                Random.Range(0.24f, 0.38f),
                col,
                afterburnerSortingOrder
            );
        }
    }
}