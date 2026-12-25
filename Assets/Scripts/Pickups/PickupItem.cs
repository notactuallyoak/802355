using System;
using UnityEngine;

public class PickupItem : PickupBase
{
    public enum PickupType
    {
        Heal,           // +5 HP immediately
        Invincible,     // 100% invulnerable for 5s
        Overdrive,      // 2x fire rate + instant dash cooldown reset for 8s
        EMP,            // Clear all enemy bullets + deal 10 damage to all enemies
        Magnet,         // Pull all EXP gems and credits immediately
        Chest           // Trigger free upgrade / chest roll
    }

    public static event Action<float> OnHealCollected;
    public static event Action<float> OnInvincibleCollected;
    public static event Action<float, float> OnOverdriveCollected;
    public static event Action OnEmpClearBullets;
    public static event Action OnMagnetCollected;
    public static event Action OnChestCollected;

    [Header("Pickup Effect")]
    [SerializeField] private PickupType pickupType = PickupType.Heal;

    [Header("Values")]
    [SerializeField] private float healAmount = 5f;
    [SerializeField] private float invincibleDuration = 5f;
    [SerializeField] private float overdriveFireRateMultiplier = 2f;
    [SerializeField] private float overdriveDuration = 8f;
    [SerializeField] private float empDamage = 10f;

    [Header("EMP Juice")]
    [SerializeField] private float empShakeIntensity = 0.22f;
    [SerializeField] private float empShakeDuration = 0.22f;
    [SerializeField] private string enemyBulletTag = "EnemyBullet";

    [Header("Pulse Visual")]
    [SerializeField] private float pulseSpeed = 5f;
    [SerializeField] private float pulseAmount = 0.1f;

    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        transform.localScale = baseScale;
    }

    protected override void Update()
    {
        base.Update();

        float s = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        transform.localScale = baseScale * s;
    }

    protected override void OnCollected(PlayerController player)
    {
        switch (pickupType)
        {
            case PickupType.Heal:
                OnHealCollected?.Invoke(healAmount);
                break;

            case PickupType.Invincible:
                OnInvincibleCollected?.Invoke(invincibleDuration);
                break;

            case PickupType.Overdrive:
                OnOverdriveCollected?.Invoke(overdriveFireRateMultiplier, overdriveDuration);
                break;

            case PickupType.EMP:
                TriggerEMP(player != null ? (Vector2)player.transform.position : Vector2.zero);
                break;

            case PickupType.Magnet:
                ExpGem.MagnetAll();
                CreditPickup.MagnetAll();
                OnMagnetCollected?.Invoke();
                break;

            case PickupType.Chest:
                OnChestCollected?.Invoke();
                break;
        }
    }

    private void TriggerEMP(Vector2 center)
    {
        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(empShakeIntensity, empShakeDuration);

        OnEmpClearBullets?.Invoke();

        if (!string.IsNullOrEmpty(enemyBulletTag))
        {
            try
            {
                GameObject[] bullets = GameObject.FindGameObjectsWithTag(enemyBulletTag);
                for (int i = 0; i < bullets.Length; i++)
                {
                    if (bullets[i] == null || !bullets[i].activeInHierarchy) continue;

                    if (ObjectPoolManager.Instance != null)
                        ObjectPoolManager.Instance.Despawn(bullets[i]);
                    else
                        Destroy(bullets[i]);
                }
            }
            catch (UnityException)
            {
                // Tag not defined yet; skip tag lookup so enemies still take EMP damage
            }
        }

        EnemyBase[] enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyBase e = enemies[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;

            Vector2 offset = (Vector2)e.transform.position - center;
            Vector2 knockDir = offset.sqrMagnitude > 0.001f ? offset.normalized : Vector2.up;
            e.TakeDamage(empDamage, knockDir * 6f);
        }
    }
}