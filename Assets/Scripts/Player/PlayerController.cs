using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform firePoint;
    private SpriteRenderer spriteRenderer;

    [Header("Rotation")]
    [SerializeField] private float turnSpeed = 720f;

    [Header("Dash Afterimage")]
    [SerializeField] private int ghostCount = 5;
    [SerializeField] private float ghostLifetime = 0.2f;
    [SerializeField] private Color ghostColor = new Color(0.4f, 0.85f, 1f, 0.65f);

    [Header("Hit Feedback")]
    [SerializeField] private float flickerInterval = 0.08f; // Lower = faster blink
    [SerializeField] private float hitShakeIntensity = 0.18f;
    [SerializeField] private float hitShakeDuration = 0.15f;
    [SerializeField] private float shieldBreakIFrames = 0.35f;
    [SerializeField] private float hitstopDuration = 0.08f; // 0.05 - 0.12 feels snappy
    [SerializeField] private float shieldBreakHitstopDuration = 0.06f;

    private Coroutine hitstopRoutine;
    private Coroutine dashGhostRoutine;
    private bool isHitstopping;

    private readonly Queue<SpriteRenderer> ghostPool = new Queue<SpriteRenderer>();
    private readonly List<SpriteRenderer> activeGhosts = new List<SpriteRenderer>();
    private Transform ghostContainer;

    public PlayerStats Stats { get; private set; }
    public bool IsInvulnerable =>
        isDashingIFrame ||
        onHitIFrameTimer > 0f ||
        (buffReceiver != null && buffReceiver.IsInvincible);

    public event Action<float, float> OnHpChanged;
    public event Action OnPlayerDied;

    private Vector2 moveInput;
    private Vector2 dashDir;

    private bool isDashing;
    private bool isDashingIFrame;
    private float dashTimer;
    private float dashIFrameTimer;
    private float dashCooldownTimer;
    private float onHitIFrameTimer;

    private float flickerTimer;
    private bool isBlinkHidden;

    private float targetLookTimer;
    private Vector2 targetLookDir;

    private PlayerDefenseUpgrades defenseUpgrades;
    private PlayerBuffReceiver buffReceiver;

    private void Awake()
    {
        Stats = GetComponent<PlayerStats>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        defenseUpgrades = GetComponent<PlayerDefenseUpgrades>();
        buffReceiver = GetComponent<PlayerBuffReceiver>();

        InitGhostPool();
    }

    private void InitGhostPool()
    {
        GameObject container = new GameObject("DashGhostPool");
        ghostContainer = container.transform;

        int prewarm = Mathf.Max(1, ghostCount);
        for (int i = 0; i < prewarm; i++)
        {
            ghostPool.Enqueue(CreateGhost());
        }
    }

    private SpriteRenderer CreateGhost()
    {
        GameObject ghost = new GameObject("DashGhost");
        ghost.transform.SetParent(ghostContainer, false);
        ghost.SetActive(false);
        return ghost.AddComponent<SpriteRenderer>();
    }

    private void ReturnAllGhosts()
    {
        for (int i = activeGhosts.Count - 1; i >= 0; i--)
        {
            SpriteRenderer sr = activeGhosts[i];
            if (sr != null)
            {
                sr.gameObject.SetActive(false);
                ghostPool.Enqueue(sr);
            }
        }
        activeGhosts.Clear();
    }

    private void OnEnable()
    {
        onHitIFrameTimer = 0f;
        flickerTimer = 0f;
        isBlinkHidden = false;

        if (spriteRenderer != null)
            spriteRenderer.enabled = true;

        PlayerBuffReceiver.OnDashResetRequested += ResetDashCooldown;
        PlayerBuffReceiver.OnHealRequested += Heal;
    }

    private void OnDisable()
    {
        CancelHitstop();

        if (dashGhostRoutine != null)
        {
            StopCoroutine(dashGhostRoutine);
            dashGhostRoutine = null;
        }

        ReturnAllGhosts();

        PlayerBuffReceiver.OnDashResetRequested -= ResetDashCooldown;
        PlayerBuffReceiver.OnHealRequested -= Heal;
    }

    private void OnDestroy()
    {
        if (ghostContainer != null)
            Destroy(ghostContainer.gameObject);
    }

    private void Start()
    {
        OnHpChanged?.Invoke(Stats.currentHp, Stats.maxHp);
    }

    private void Update()
    {
        UpdateTimers();
        UpdateFlicker();
        HandleInput();
        HandleRotation();
        HandleMovement();
    }

    private void UpdateTimers()
    {
        float dt = Time.deltaTime;

        if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;
        if (onHitIFrameTimer > 0f) onHitIFrameTimer -= dt;
        if (targetLookTimer > 0f) targetLookTimer -= dt;

        if (dashIFrameTimer > 0f)
        {
            dashIFrameTimer -= dt;
            if (dashIFrameTimer <= 0f) isDashingIFrame = false;
        }

        if (isDashing)
        {
            dashTimer -= dt;
            if (dashTimer <= 0f) isDashing = false;
        }
    }

    private void UpdateFlicker()
    {
        if (spriteRenderer == null) return;

        if (onHitIFrameTimer > 0f)
        {
            flickerTimer -= Time.deltaTime;
            if (flickerTimer <= 0f)
            {
                isBlinkHidden = !isBlinkHidden;
                spriteRenderer.enabled = !isBlinkHidden;
                flickerTimer = Mathf.Max(0.01f, flickerInterval);
            }
        }
        else if (isBlinkHidden || !spriteRenderer.enabled)
        {
            isBlinkHidden = false;
            spriteRenderer.enabled = true;
        }
    }

    private void HandleInput()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float y = Input.GetAxisRaw("Vertical");
        moveInput = new Vector2(x, y).normalized;

        if (Input.GetKeyDown(KeyCode.Space) && !isDashing && dashCooldownTimer <= 0f)
        {
            StartDash();
        }
    }

    private void HandleRotation()
    {
        Vector2 desiredDir;

        if (isDashing)
        {
            desiredDir = dashDir;
        }
        else if (targetLookTimer > 0f)
        {
            desiredDir = targetLookDir;
        }
        else if (moveInput.sqrMagnitude > 0.01f)
        {
            desiredDir = moveInput;
        }
        else
        {
            return; // not moving or not shooting
        }

        float targetAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg;
        Quaternion targetRot = Quaternion.Euler(0f, 0f, targetAngle);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
    }

    private void HandleMovement()
    {
        if (isDashing)
        {
            transform.position += (Vector3)(dashDir * Stats.dashSpeed * Time.deltaTime);
        }
        else
        {
            transform.position += (Vector3)(moveInput * Stats.moveSpeed * Time.deltaTime);
        }

        if (ArenaBounds.Instance != null)
            transform.position = ArenaBounds.Instance.ClampPosition(transform.position, 0.5f);
    }

    // called from PlayerWeapon when shoot
    public void LookAtDirection(Vector2 dir, float duration = 0.25f)
    {
        if (dir.sqrMagnitude < 0.001f) return;
        targetLookDir = dir.normalized;
        targetLookTimer = duration;
    }

    private void StartDash()
    {
        isDashing = true;
        isDashingIFrame = true;
        dashTimer = Stats.dashDuration;
        dashIFrameTimer = Stats.dashIFrames;
        dashCooldownTimer = Stats.dashCooldown;

        dashDir = moveInput.sqrMagnitude > 0.01f ? moveInput : (Vector2)transform.right;

        TriggerDashTrail(Stats.dashDuration);

        if (defenseUpgrades != null)
            defenseUpgrades.TriggerAfterburner(transform.position, dashDir);
    }

    private void TriggerDashTrail(float duration)
    {
        if (spriteRenderer == null) return;

        if (dashGhostRoutine != null)
            StopCoroutine(dashGhostRoutine);

        dashGhostRoutine = StartCoroutine(SpawnDashGhostsRoutine(duration));
    }

    private IEnumerator SpawnDashGhostsRoutine(float duration)
    {
        float interval = ghostCount > 1 ? duration / ghostCount : 0.04f;
        for (int i = 0; i < ghostCount; i++)
        {
            SpawnGhost();
            yield return new WaitForSeconds(interval);
        }
        dashGhostRoutine = null;
    }

    private void SpawnGhost()
    {
        if (spriteRenderer == null) return;

        SpriteRenderer sr = ghostPool.Count > 0 ? ghostPool.Dequeue() : CreateGhost();
        Transform t = sr.transform;
        t.SetPositionAndRotation(spriteRenderer.transform.position, spriteRenderer.transform.rotation);
        t.localScale = spriteRenderer.transform.lossyScale;

        sr.sprite = spriteRenderer.sprite;
        sr.flipX = spriteRenderer.flipX;
        sr.flipY = spriteRenderer.flipY;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder - 1;
        sr.color = ghostColor;
        sr.gameObject.SetActive(true);

        activeGhosts.Add(sr);
        StartCoroutine(FadeGhostRoutine(sr));
    }

    private IEnumerator FadeGhostRoutine(SpriteRenderer sr)
    {
        float t = 0f;
        Color startColor = sr.color;
        Vector3 startScale = sr.transform.localScale;

        while (t < ghostLifetime && sr != null && sr.gameObject.activeSelf)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / ghostLifetime);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, p));
            sr.transform.localScale = Vector3.Lerp(startScale, startScale * 0.85f, p);
            yield return null;
        }

        if (sr != null && activeGhosts.Remove(sr))
        {
            sr.gameObject.SetActive(false);
            ghostPool.Enqueue(sr);
        }
    }

    public float DashCooldownProgress
    {
        get
        {
            if (Stats == null || Stats.dashCooldown <= 0f) return 1f;
            // 1f = ready to dash, 0f = just dashed
            return 1f - Mathf.Clamp01(dashCooldownTimer / Stats.dashCooldown);
        }
    }

    public void TakeDamage(float amount)
    {
        if (defenseUpgrades != null && defenseUpgrades.TryAbsorbHit())
        {
            onHitIFrameTimer = shieldBreakIFrames;
            return;
        }

        if (IsInvulnerable || Stats.currentHp <= 0f) return;

        Stats.currentHp = Mathf.Max(0f, Stats.currentHp - amount);
        onHitIFrameTimer = Stats.onHitIFrames;

        TriggerHitstop(hitstopDuration);

        // Instant first blink frame on hit
        flickerTimer = flickerInterval;
        isBlinkHidden = true;
        if (spriteRenderer != null)
            spriteRenderer.enabled = false;

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(hitShakeIntensity, hitShakeDuration);

        OnHpChanged?.Invoke(Stats.currentHp, Stats.maxHp);

        if (Stats.currentHp <= 0f)
        {
            Die();
        }
    }

    public void Heal(float amount)
    {
        Stats.currentHp = Mathf.Min(Stats.maxHp, Stats.currentHp + amount);
        OnHpChanged?.Invoke(Stats.currentHp, Stats.maxHp);
    }

    public void ResetDashCooldown()
    {
        dashCooldownTimer = 0f;
    }

    private void TriggerHitstop(float duration)
    {
        if (duration <= 0f) return;

        // Don't interfere if a menu (level-up / chest) already paused the game
        if (!isHitstopping && Time.timeScale <= 0f) return;

        if (hitstopRoutine != null)
            StopCoroutine(hitstopRoutine);

        hitstopRoutine = StartCoroutine(HitstopCoroutine(duration));
    }

    private IEnumerator HitstopCoroutine(float duration)
    {
        isHitstopping = true;
        Time.timeScale = 0f;

        yield return new WaitForSecondsRealtime(duration);

        isHitstopping = false;
        hitstopRoutine = null;
        Time.timeScale = 1f;
    }

    private void CancelHitstop()
    {
        if (hitstopRoutine != null)
        {
            StopCoroutine(hitstopRoutine);
            hitstopRoutine = null;
        }

        if (isHitstopping)
        {
            isHitstopping = false;
            Time.timeScale = 1f;
        }
    }

    private void Die()
    {
        CancelHitstop();

        if (dashGhostRoutine != null)
        {
            StopCoroutine(dashGhostRoutine);
            dashGhostRoutine = null;
        }

        ReturnAllGhosts();

        isBlinkHidden = false;
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;

        OnPlayerDied?.Invoke();
        gameObject.SetActive(false);
    }
}