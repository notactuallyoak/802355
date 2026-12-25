using UnityEngine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    private float shakeTimer;
    private float shakeDuration;
    private float shakeMagnitude;
    private Vector3 lastOffset;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    public void Shake(float intensity = 0.08f, float duration = 0.08f)
    {
        if (Time.timeScale <= 0f) return;

        // Keep the stronger shake if one is already playing
        if (intensity > shakeMagnitude || shakeTimer <= 0f)
        {
            shakeMagnitude = intensity;
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeTimer = shakeDuration;
        }
    }

    private void LateUpdate()
    {
        // Remove previous frame's offset so we don't drift or fight your follow script
        transform.localPosition -= lastOffset;
        lastOffset = Vector3.zero;

        if (Time.timeScale <= 0f)
        {
            shakeTimer = 0f;
            shakeMagnitude = 0f;
            return;
        }

        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.deltaTime;
            float fade = Mathf.Clamp01(shakeTimer / shakeDuration);
            Vector2 rnd = Random.insideUnitCircle * (shakeMagnitude * fade);
            lastOffset = new Vector3(rnd.x, rnd.y, 0f);
            transform.localPosition += lastOffset;
        }
    }

    private void OnDisable()
    {
        transform.localPosition -= lastOffset;
        lastOffset = Vector3.zero;
    }
}