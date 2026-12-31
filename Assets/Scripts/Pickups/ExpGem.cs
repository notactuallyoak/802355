using System;
using System.Collections.Generic;
using UnityEngine;

public class ExpGem : MonoBehaviour
{
    public static event Action<int> OnExpCollected;

    private static readonly List<ExpGem> activeGems = new List<ExpGem>(512);
    private static Transform playerTransform;

    [Header("Gem Settings")]
    [SerializeField] private int expValue = 1;
    [SerializeField] private float magnetRadius = 2.8f;
    [SerializeField] private float collectRadius = 0.5f;
    [SerializeField] private float pullAcceleration = 42f;
    [SerializeField] private float maxPullSpeed = 22f;
    [SerializeField] private float magnetStretch = 1.45f;
    [SerializeField] private float popDrag = 6f;

    [Header("Merging")]
    [SerializeField] private int mergeStartCount = 80;
    [SerializeField] private float mergeRadius = 1.6f;
    [SerializeField] private float mergeCheckInterval = 0.25f;

    [Header("Tier Visuals (Vampire Survivors Style)")]
    [SerializeField] private Color tier1Color = new Color(0.18f, 0.55f, 1.00f); // 1–4 EXP (Blue)
    [SerializeField] private Color tier2Color = new Color(0.20f, 0.90f, 0.35f); // 5–19 EXP (Green)
    [SerializeField] private Color tier3Color = new Color(1.00f, 0.22f, 0.22f); // 20+ EXP (Red)

    private SpriteRenderer spriteRenderer;
    private Vector3 baseScale;
    private Vector3 tierScale;
    private Vector2 velocity;
    private float currentPullSpeed;
    private bool magnetized;
    private float mergeTimer;

    public int ExpValue => expValue;

    private static PlayerStats playerStats;

    public static void MagnetAll()
    {
        for (int i = 0; i < activeGems.Count; i++)
        {
            if (activeGems[i] != null && activeGems[i].gameObject.activeSelf)
                activeGems[i].magnetized = true;
        }
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        baseScale = transform.localScale;
        tierScale = baseScale;
    }

    public void Setup(int value, Vector2 popVelocity)
    {
        expValue = value;
        velocity = popVelocity;
        currentPullSpeed = 0f;
        magnetized = false;
        transform.rotation = Quaternion.identity;
        mergeTimer = UnityEngine.Random.Range(0f, mergeCheckInterval);
        UpdateVisuals();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeGems.Clear();
        playerTransform = null;
        playerStats = null;
    }

    private void OnEnable()
    {
        magnetized = false;
        velocity = Vector2.zero;
        currentPullSpeed = 0f;
        transform.rotation = Quaternion.identity;
        activeGems.Add(this);

        if (playerTransform == null || playerStats == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                playerTransform = player.transform;
                playerStats = player.GetComponent<PlayerStats>();
            }
        }
    }

    private void OnDisable()
    {
        activeGems.Remove(this);
        transform.localScale = baseScale;
        transform.rotation = Quaternion.identity;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
            return;

        Vector2 pos = transform.position;
        Vector2 toPlayer = (Vector2)playerTransform.position - pos;
        float sqrDist = toPlayer.sqrMagnitude;

        if (sqrDist <= collectRadius * collectRadius)
        {
            OnExpCollected?.Invoke(expValue);
            ObjectPoolManager.Instance.Despawn(gameObject);
            return;
        }

        float effectiveMagnetRadius = playerStats != null ? playerStats.pickupRadius : magnetRadius;
        if (!magnetized && sqrDist <= effectiveMagnetRadius * effectiveMagnetRadius)
            magnetized = true;

        if (magnetized)
        {
            float dist = Mathf.Sqrt(sqrDist);
            Vector2 dir = dist > 0.001f ? toPlayer / dist : Vector2.zero;

            currentPullSpeed = Mathf.Min(currentPullSpeed + pullAcceleration * dt, maxPullSpeed);
            pos += dir * (currentPullSpeed * dt);

            if (dir.sqrMagnitude > 0.001f)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);

                float stretch = Mathf.Lerp(1f, magnetStretch, currentPullSpeed / Mathf.Max(0.01f, maxPullSpeed));
                transform.localScale = new Vector3(
                    tierScale.x * stretch,
                    tierScale.y / stretch,
                    tierScale.z
                );
            }
        }
        else
        {
            if (velocity.sqrMagnitude > 0.01f)
            {
                pos += velocity * dt;
                velocity = Vector2.Lerp(velocity, Vector2.zero, popDrag * dt);
            }

            if (activeGems.Count >= mergeStartCount)
            {
                mergeTimer -= dt;
                if (mergeTimer <= 0f)
                {
                    mergeTimer = mergeCheckInterval;
                    if (TryMergeIntoNearby(pos))
                        return;
                }
            }
        }

        if (ArenaBounds.Instance != null)
            pos = ArenaBounds.Instance.ClampPosition(pos, 0.35f);

        transform.position = pos;
    }

    private bool TryMergeIntoNearby(Vector2 myPos)
    {
        float sqrMergeRadius = mergeRadius * mergeRadius;
        for (int i = 0; i < activeGems.Count; i++)
        {
            ExpGem other = activeGems[i];
            if (other == this || other.magnetized || !other.gameObject.activeSelf)
                continue;

            if (((Vector2)other.transform.position - myPos).sqrMagnitude <= sqrMergeRadius)
            {
                other.AddExp(expValue);
                ObjectPoolManager.Instance.Despawn(gameObject);
                return true;
            }
        }
        return false;
    }

    public void AddExp(int amount)
    {
        expValue += amount;
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        if (spriteRenderer == null) return;

        if (expValue >= 20)
        {
            spriteRenderer.color = tier3Color;
            tierScale = baseScale * 1.35f;
        }
        else if (expValue >= 5)
        {
            spriteRenderer.color = tier2Color;
            tierScale = baseScale * 1.15f;
        }
        else
        {
            spriteRenderer.color = tier1Color;
            tierScale = baseScale;
        }

        if (!magnetized)
            transform.localScale = tierScale;
    }
}