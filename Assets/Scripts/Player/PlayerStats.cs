using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    [Header("Health")]
    public float maxHp = 20f;
    public float currentHp;
    public float onHitIFrames = 0.6f;

    [Header("Dash")]
    public float moveSpeed = 6f;
    public float dashSpeed = 18f;
    public float dashDuration = 0.18f;
    public float dashIFrames = 0.25f;
    public float dashCooldown = 2.5f;

    [Header("Weapon")]
    public float baseDamage = 5f;
    public float fireRate = 4f; // bullet per second (4 = fire every 0.25s)
    public float projectileSpeed = 16f;
    public int projectileCount = 1;
    public int pierceCount = 0;
    public int bounceCount = 0;
    public float knockbackForce = 2f;

    [Header("Other")]
    public float pickupRadius = 2f;

    private void Awake()
    {
        currentHp = maxHp;
    }
}