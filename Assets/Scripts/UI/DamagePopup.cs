using UnityEngine;
using TMPro;

public class DamagePopup : MonoBehaviour
{
    [Header("Motion")]
    [SerializeField] private float lifetime = 0.45f;
    [SerializeField] private float popSpeedY = 2.6f;
    [SerializeField] private float randomSpreadX = 1.1f;
    [SerializeField] private float gravity = 7f;

    [Header("Scale Punch")]
    [SerializeField] private float startScale = 1.35f;
    [SerializeField] private float endScale = 0.85f;

    private TextMeshPro textMesh;
    private Color baseColor;
    private Vector3 velocity;
    private float timer;

    private void Awake()
    {
        textMesh = GetComponent<TextMeshPro>();
        if (textMesh != null)
            baseColor = textMesh.color;
    }

    public void Setup(float damage, Color? color = null)
    {
        if (textMesh == null) return;

        timer = 0f;
        textMesh.text = Mathf.RoundToInt(damage).ToString();

        Color c = color ?? baseColor;
        c.a = 1f;
        textMesh.color = c;
        baseColor = c;

        velocity = new Vector3(
            Random.Range(-randomSpreadX, randomSpreadX),
            popSpeedY + Random.Range(0f, 0.6f),
            0f
        );

        transform.localScale = Vector3.one * startScale;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        timer += dt;
        float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, lifetime));

        // Arc motion
        velocity.y -= gravity * dt;
        transform.position += velocity * dt;

        // Quick settle from punch scale
        float scale = Mathf.Lerp(startScale, endScale, t);
        transform.localScale = Vector3.one * scale;

        // Fade out during the second half
        if (textMesh != null && t > 0.45f)
        {
            float fade = 1f - Mathf.InverseLerp(0.45f, 1f, t);
            Color c = baseColor;
            c.a = fade;
            textMesh.color = c;
        }

        if (t >= 1f)
        {
            if (ObjectPoolManager.Instance != null)
                ObjectPoolManager.Instance.Despawn(gameObject);
            else
                Destroy(gameObject);
        }
    }
}