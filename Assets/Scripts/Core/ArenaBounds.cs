using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class ArenaBounds : MonoBehaviour
{
    public static ArenaBounds Instance { get; private set; }

    [Header("Arena Size (Half-Extents from Center)")]
    [SerializeField] private Vector2 halfSize = new Vector2(22f, 13f);
    [SerializeField] private float defaultPadding = 0.5f;

    [Header("Border Visual")]
    [SerializeField] private bool drawBorder = true;
    [SerializeField] private Color borderColor = new Color(0.2f, 0.9f, 1f, 0.85f);
    [SerializeField] private float borderWidth = 0.15f;

    public Vector2 Center => transform.position;
    public Vector2 HalfSize => halfSize;
    public float MinX => transform.position.x - halfSize.x;
    public float MaxX => transform.position.x + halfSize.x;
    public float MinY => transform.position.y - halfSize.y;
    public float MaxY => transform.position.y + halfSize.y;

    private LineRenderer line;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (drawBorder)
            SetupBorder();
    }

    private void SetupBorder()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = 4;
        line.startWidth = borderWidth;
        line.endWidth = borderWidth;
        line.startColor = borderColor;
        line.endColor = borderColor;
        line.sortingOrder = 100;

        // Default unlit material so color shows cleanly without scene lighting
        if (line.sharedMaterial == null)
            line.material = new Material(Shader.Find("Sprites/Default"));

        Vector3 c = transform.position;
        line.SetPosition(0, new Vector3(c.x - halfSize.x, c.y - halfSize.y, 0f));
        line.SetPosition(1, new Vector3(c.x - halfSize.x, c.y + halfSize.y, 0f));
        line.SetPosition(2, new Vector3(c.x + halfSize.x, c.y + halfSize.y, 0f));
        line.SetPosition(3, new Vector3(c.x + halfSize.x, c.y - halfSize.y, 0f));
    }

    /// <summary>Clamps any world position inside the arena walls.</summary>
    public Vector2 ClampPosition(Vector2 pos, float padding = -1f)
    {
        float p = padding >= 0f ? padding : defaultPadding;
        float minX = MinX + p;
        float maxX = MaxX - p;
        float minY = MinY + p;
        float maxY = MaxY - p;

        return new Vector2(
            Mathf.Clamp(pos.x, minX, maxX),
            Mathf.Clamp(pos.y, minY, maxY)
        );
    }

    /// <summary>Returns a random safe point inside the arena.</summary>
    public Vector2 GetRandomPointInside(float padding = -1f)
    {
        float p = padding >= 0f ? padding : defaultPadding;
        return new Vector2(
            Random.Range(MinX + p, MaxX - p),
            Random.Range(MinY + p, MaxY - p)
        );
    }

    public bool IsInside(Vector2 pos, float padding = 0f)
    {
        return pos.x >= MinX + padding && pos.x <= MaxX - padding &&
               pos.y >= MinY + padding && pos.y <= MaxY - padding;
    }

    // Scene view preview before pressing Play
    private void OnDrawGizmos()
    {
        Gizmos.color = borderColor;
        Gizmos.DrawWireCube(transform.position, new Vector3(halfSize.x * 2f, halfSize.y * 2f, 0f));
    }
}