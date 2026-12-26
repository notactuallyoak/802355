using System;
using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform firePoint;
    private SpriteRenderer spriteRenderer;

    [Header("Rotation")]
    [SerializeField] private float turnSpeed = 720f;

    [Header("Hit Feedback")]
    [SerializeField] private float flickerInterval = 0.08f; // Lower = faster blink
    [SerializeField] private float hitShakeIntensity = 0.18f;
    [SerializeField] private float hitShakeDuration = 0.15f;
    [SerializeField] private float shieldBreakIFrames = 0.35f;
    [SerializeField] private float hitstopDuration = 0.08f; // 0.05 - 0.12 feels snappy
    [SerializeField] private float shieldBreakHitstopDuration = 0.06f;

    private Coroutine hitstopRoutine;
    private bool isHitstopping;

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

        PlayerBuffReceiver.OnDashResetRequested -= ResetDashCooldown;
        PlayerBuffReceiver.OnHealRequested -= Heal;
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

        if (defenseUpgrades != null)
            defenseUpgrades.TriggerAfterburner(transform.position, dashDir);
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

    private System.Collections.IEnumerator HitstopCoroutine(float duration)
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

        isBlinkHidden = false;
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;

        OnPlayerDied?.Invoke();
        gameObject.SetActive(false);
    }
}