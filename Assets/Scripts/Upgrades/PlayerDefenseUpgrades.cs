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

    [SerializeField] private GameObject afterburnerFirePrefab;
    [SerializeField] private float afterburnerFxLifetime = 1.2f;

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
        autoShieldRing.material = new Material(Shader.Find("Sprites/Default"));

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

        float damage = afterburnerBaseDamage + (afterburnerLevel - 1) * afterburnerDamagePerLevel;
        float radius = afterburnerRadius + (afterburnerLevel - 1) * 0.3f;
        float sqrRadius = radius * radius;
        Vector2 blastCenter = dashOrigin - dashDir.normalized * 0.8f;

        var enemies = EnemyManager.Instance.ActiveEnemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyBase e = enemies[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;

            Vector2 offset = (Vector2)e.transform.position - blastCenter;
            if (offset.sqrMagnitude <= sqrRadius)
            {
                Vector2 dir = offset.sqrMagnitude > 0.001f ? offset.normalized : -dashDir.normalized;
                e.TakeDamage(damage, dir * afterburnerKnockback);
            }
        }

        if (afterburnerFirePrefab != null)
        {
            Vector2 backDir = dashDir.sqrMagnitude > 0.001f ? -dashDir.normalized : Vector2.left;
            float rotZ = Mathf.Atan2(backDir.y, backDir.x) * Mathf.Rad2Deg;
            GameObject fx = Instantiate(afterburnerFirePrefab, blastCenter, Quaternion.Euler(0f, 0f, rotZ));

            // Optional: scale slightly with upgraded radius
            float scaleFactor = radius / Mathf.Max(0.1f, afterburnerRadius);
            fx.transform.localScale *= scaleFactor;

            Destroy(fx, afterburnerFxLifetime);
        }
    }
}