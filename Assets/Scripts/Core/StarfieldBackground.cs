using UnityEngine;

public class StarfieldBackground : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform targetCamera; // Leave empty to auto-use Main Camera

    [Header("Field")]
    [SerializeField] private int starCount = 120;
    [SerializeField] private Vector2 fieldSize = new Vector2(30f, 18f); // Make slightly larger than camera view
    [SerializeField] private int sortingOrder = -100;

    [Header("Star Look")]
    [SerializeField] private float minSize = 0.06f; // ~1px at 16 PPU
    [SerializeField] private float maxSize = 0.14f; // ~2px at 16 PPU
    [SerializeField] private float minAlpha = 0.25f;
    [SerializeField] private float maxAlpha = 0.9f;
    [SerializeField] private bool enableTwinkle = true;
    [SerializeField] private float twinkleSpeed = 2.0f;

    [Header("Parallax (0 = stuck to screen, 1 = fixed in world)")]
    [SerializeField, Range(0f, 1f)] private float minParallax = 0.15f;
    [SerializeField, Range(0f, 1f)] private float maxParallax = 0.6f;

    private struct Star
    {
        public Transform tr;
        public SpriteRenderer sr;
        public Vector2 baseOffset;
        public float parallax;
        public float baseAlpha;
        public float twinklePhase;
    }

    private Star[] stars;
    private Sprite squareSprite;

    private void Awake()
    {
        if (targetCamera == null && Camera.main != null)
            targetCamera = Camera.main.transform;

        // Build a crisp 1x1 white square sprite in code (no texture asset required)
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();

        squareSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        stars = new Star[starCount];
        float halfW = fieldSize.x * 0.5f;
        float halfH = fieldSize.y * 0.5f;

        for (int i = 0; i < starCount; i++)
        {
            GameObject go = new GameObject($"Star_{i}");
            go.transform.SetParent(transform, false);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = squareSprite;
            sr.sortingOrder = sortingOrder;

            // Tie depth, size, and brightness together so far stars are smaller & dimmer
            float depth01 = Random.value;
            float size = Mathf.Lerp(minSize, maxSize, depth01);
            float alpha = Mathf.Lerp(minAlpha, maxAlpha, depth01);
            float parallax = Mathf.Lerp(minParallax, maxParallax, depth01);

            go.transform.localScale = new Vector3(size, size, 1f);
            sr.color = new Color(1f, 1f, 1f, alpha);

            stars[i] = new Star
            {
                tr = go.transform,
                sr = sr,
                baseOffset = new Vector2(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH)),
                parallax = parallax,
                baseAlpha = alpha,
                twinklePhase = Random.Range(0f, Mathf.PI * 2f)
            };
        }
    }

    private void LateUpdate()
    {
        if (targetCamera == null) return;

        Vector2 camPos = targetCamera.position;
        float w = fieldSize.x;
        float h = fieldSize.y;
        float halfW = w * 0.5f;
        float halfH = h * 0.5f;
        float time = Time.time;

        for (int i = 0; i < stars.Length; i++)
        {
            ref Star s = ref stars[i];

            // Wrap seamlessly around the camera view
            float offsetX = s.baseOffset.x - camPos.x * s.parallax;
            float offsetY = s.baseOffset.y - camPos.y * s.parallax;

            float wrappedX = Mathf.Repeat(offsetX + halfW, w) - halfW;
            float wrappedY = Mathf.Repeat(offsetY + halfH, h) - halfH;

            s.tr.position = new Vector3(camPos.x + wrappedX, camPos.y + wrappedY, 0f);

            if (enableTwinkle)
            {
                float wave = 0.75f + 0.25f * Mathf.Sin(time * twinkleSpeed + s.twinklePhase);
                s.sr.color = new Color(1f, 1f, 1f, s.baseAlpha * wave);
            }
        }
    }
}