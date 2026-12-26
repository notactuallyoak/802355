using UnityEngine;
using UnityEngine.EventSystems;

public class UIHoverScale : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [Header("Scale Settings")]
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float pressScale = 0.95f;
    [SerializeField] private float speed = 16f;

    [Header("Optional Juice")]
    [SerializeField] private float hoverRotationZ = 0f; // e.g., 1.5 for a slight tilt

    private Vector3 baseScale;
    private Quaternion baseRotation;
    private float targetScale = 1f;
    private float targetRotationZ = 0f;
    private bool isHovered;

    private void Awake()
    {
        baseScale = transform.localScale;
        baseRotation = transform.localRotation;
    }

    private void OnEnable()
    {
        // Reset cleanly every time the Level-Up menu opens
        isHovered = false;
        targetScale = 1f;
        targetRotationZ = 0f;
        transform.localScale = baseScale;
        transform.localRotation = baseRotation;
    }

    private void Update()
    {
        // MUST use unscaledDeltaTime because Time.timeScale is 0 during Level-Up
        float t = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);

        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * targetScale, t);

        if (Mathf.Abs(hoverRotationZ) > 0.01f)
        {
            Quaternion desiredRot = baseRotation * Quaternion.Euler(0f, 0f, targetRotationZ);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, desiredRot, t);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        targetScale = hoverScale;
        targetRotationZ = hoverRotationZ;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        targetScale = 1f;
        targetRotationZ = 0f;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        targetScale = pressScale;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        targetScale = isHovered ? hoverScale : 1f;
    }
}