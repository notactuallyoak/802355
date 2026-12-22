using System;
using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform firePoint;

    [Header("Rotation")]
    [SerializeField] private float turnSpeed = 720f;

    public PlayerStats Stats { get; private set; }
    public bool IsInvulnerable => isDashingIFrame || onHitIFrameTimer > 0f;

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

    // สำหรับล็อกหน้าหันไปทางเป้าหมายตอนยิง
    private float targetLookTimer;
    private Vector2 targetLookDir;

    private void Awake()
    {
        Stats = GetComponent<PlayerStats>();
    }

    private void Start()
    {
        OnHpChanged?.Invoke(Stats.currentHp, Stats.maxHp);
    }

    private void Update()
    {
        UpdateTimers();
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
    }

    public void TakeDamage(float amount)
    {
        if (IsInvulnerable || Stats.currentHp <= 0f) return;

        Stats.currentHp = Mathf.Max(0f, Stats.currentHp - amount);
        onHitIFrameTimer = Stats.onHitIFrames;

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

    private void Die()
    {
        OnPlayerDied?.Invoke();
        gameObject.SetActive(false);
    }
}