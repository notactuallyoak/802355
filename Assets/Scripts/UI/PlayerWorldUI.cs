using UnityEngine;
using UnityEngine.UI;

public class PlayerWorldUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private PlayerController playerController;

    [Header("Bars")]
    [SerializeField] private Image healthFill;      // Red or Green
    [SerializeField] private Image dashFill;        // Yellow

    [Header("Positioning")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, -0.75f, 0f);

    private void Awake()
    {
        if (playerTransform == null && transform.parent != null)
            playerTransform = transform.parent;

        if (playerTransform != null)
        {
            if (playerStats == null)
                playerStats = playerTransform.GetComponent<PlayerStats>();
            if (playerController == null)
                playerController = playerTransform.GetComponent<PlayerController>();
        }
    }

    private void LateUpdate()
    {
        if (playerTransform == null) return;

        // Stay directly below the ship and never spin with it
        transform.position = playerTransform.position + worldOffset;
        transform.rotation = Quaternion.identity;

       // Health bar
        if (healthFill != null && playerStats != null)
        {
            float hpRatio = playerStats.maxHp > 0f
                ? Mathf.Clamp01(playerStats.currentHp / playerStats.maxHp)
                : 0f;
            healthFill.rectTransform.localScale = new Vector3(hpRatio, 1f, 1f);
        }

        // Dash cooldown bar
        if (dashFill != null && playerController != null)
        {
            float dashRatio = Mathf.Clamp01(playerController.DashCooldownProgress);
            dashFill.rectTransform.localScale = new Vector3(dashRatio, 1f, 1f);
        }
    }
}