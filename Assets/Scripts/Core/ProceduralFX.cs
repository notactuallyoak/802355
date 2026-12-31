using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ProceduralFX : MonoBehaviour
{
    private static ProceduralFX instance;
    private static Transform poolRoot;

    private static Sprite cachedDot;
    private static Sprite cachedRing;
    private static Sprite cachedStreak;
    private static Sprite cachedPixel;
    private static Material cachedTrailMaterial;

    private static readonly Queue<SpriteRenderer> pool = new Queue<SpriteRenderer>();

    public static Sprite DotSprite { get { EnsureAssets(); return cachedDot; } }
    public static Sprite RingSprite { get { EnsureAssets(); return cachedRing; } }
    public static Sprite StreakSprite { get { EnsureAssets(); return cachedStreak; } }
    public static Sprite PixelSprite { get { EnsureAssets(); return cachedPixel; } }
    public static Material TrailMaterial { get { EnsureAssets(); return cachedTrailMaterial; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        poolRoot = null;
        cachedDot = null;
        cachedRing = null;
        cachedStreak = null;
        cachedPixel = null;
        cachedTrailMaterial = null;
        pool.Clear();
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;

        GameObject go = new GameObject("ProceduralFX_Pool");
        poolRoot = go.transform;
        instance = go.AddComponent<ProceduralFX>();
    }

    private static void EnsureAssets()
    {
        EnsureInstance();

        if (cachedPixel == null)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedPixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        if (cachedDot == null)
        {
            const int size = 4;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedDot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 8f);
        }

        if (cachedRing == null)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    float a = (d >= c - 4.5f && d <= c - 1f) ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        if (cachedStreak == null)
        {
            const int w = 16;
            const int h = 8;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float normX = x / (float)(w - 1);
                    float distY = Mathf.Abs(y - (h - 1) * 0.5f) / ((h - 1) * 0.5f);
                    float a = distY <= (1f - normX * 0.8f) ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            cachedStreak = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.15f, 0.5f), 16f);
        }

        if (cachedTrailMaterial == null)
        {
            cachedTrailMaterial = new Material(Shader.Find("Sprites/Default"));
        }
    }

    private static SpriteRenderer GetSprite(Sprite sprite, int sortingOrder)
    {
        EnsureInstance();

        SpriteRenderer sr;
        if (pool.Count > 0)
        {
            sr = pool.Dequeue();
            if (sr == null) return GetSprite(sprite, sortingOrder);
        }
        else
        {
            GameObject go = new GameObject("FX");
            go.transform.SetParent(poolRoot, false);
            go.SetActive(false);
            sr = go.AddComponent<SpriteRenderer>();
        }

        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        sr.transform.rotation = Quaternion.identity;
        return sr;
    }

    public static void Prewarm(int count = 48)
    {
        EnsureAssets();
        for (int i = pool.Count; i < count; i++)
        {
            GameObject go = new GameObject("FX");
            go.transform.SetParent(poolRoot, false);
            go.SetActive(false);
            pool.Enqueue(go.AddComponent<SpriteRenderer>());
        }
    }

    /// <summary>Pixel dot / spark that moves, drags, scales, and fades out.</summary>
    public static void SpawnDot(
        Vector2 pos,
        Vector2 velocity,
        float startScale,
        float endScale,
        float duration,
        Color color,
        int sortingOrder = 15,
        float drag = 6f,
        bool unscaled = false)
    {
        EnsureAssets();
        SpriteRenderer sr = GetSprite(cachedDot, sortingOrder);
        sr.transform.position = pos;
        sr.transform.localScale = Vector3.one * startScale;
        sr.color = color;
        sr.gameObject.SetActive(true);

        instance.StartCoroutine(AnimateRoutine(
            sr, velocity, Vector3.one * startScale, Vector3.one * endScale,
            duration, color, drag, false, unscaled
        ));
    }

    /// <summary>Expanding pixel-crisp ring.</summary>
    public static void SpawnRing(
        Vector2 pos,
        float startScale,
        float endScale,
        float duration,
        Color color,
        int sortingOrder = 15,
        bool unscaled = false)
    {
        EnsureAssets();
        SpriteRenderer sr = GetSprite(cachedRing, sortingOrder);
        sr.transform.position = pos;
        sr.transform.localScale = Vector3.one * startScale;
        sr.color = color;
        sr.gameObject.SetActive(true);

        instance.StartCoroutine(AnimateRoutine(
            sr, Vector2.zero, Vector3.one * startScale, Vector3.one * endScale,
            duration, color, 0f, true, unscaled
        ));
    }

    /// <summary>Directional tapered flame streak (great for Afterburner / thruster jets).</summary>
    public static void SpawnStreak(
        Vector2 pos,
        float angleDeg,
        Vector2 velocity,
        Vector3 startScale,
        Vector3 endScale,
        float duration,
        Color color,
        int sortingOrder = 15,
        float drag = 6f,
        bool unscaled = false)
    {
        EnsureAssets();
        SpriteRenderer sr = GetSprite(cachedStreak, sortingOrder);
        sr.transform.position = pos;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
        sr.transform.localScale = startScale;
        sr.color = color;
        sr.gameObject.SetActive(true);

        instance.StartCoroutine(AnimateRoutine(
            sr, velocity, startScale, endScale,
            duration, color, drag, true, unscaled
        ));
    }

    /// <summary>Quick ring + radial pixel sparks burst.</summary>
    public static void SpawnBurst(
        Vector2 pos,
        Color primaryColor,
        Color secondaryColor,
        int sparkCount = 8,
        float ringEndScale = 1.8f,
        float sparkSpeedMin = 3f,
        float sparkSpeedMax = 6f,
        float duration = 0.24f,
        int sortingOrder = 18,
        bool unscaled = false)
    {
        SpawnRing(pos, ringEndScale * 0.15f, ringEndScale, duration, primaryColor, sortingOrder, unscaled);

        for (int i = 0; i < sparkCount; i++)
        {
            float angle = (i * (360f / Mathf.Max(1, sparkCount)) + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Color col = (i % 2 == 0) ? primaryColor : secondaryColor;
            SpawnDot(
                pos,
                dir * Random.Range(sparkSpeedMin, sparkSpeedMax),
                Random.Range(0.22f, 0.36f),
                0.04f,
                duration * Random.Range(0.8f, 1.15f),
                col,
                sortingOrder + 1,
                5f,
                unscaled
            );
        }
    }

    private static IEnumerator AnimateRoutine(
        SpriteRenderer sr,
        Vector2 velocity,
        Vector3 startScale,
        Vector3 endScale,
        float duration,
        Color startColor,
        float drag,
        bool easeOutCubic,
        bool unscaled)
    {
        float t = 0f;
        float safeDur = Mathf.Max(0.01f, duration);

        while (t < safeDur && sr != null && sr.gameObject.activeSelf)
        {
            float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            t += dt;
            float p = Mathf.Clamp01(t / safeDur);
            float scaleT = easeOutCubic ? (1f - Mathf.Pow(1f - p, 3f)) : p;

            if (velocity.sqrMagnitude > 0.0001f)
            {
                sr.transform.position += (Vector3)(velocity * dt);
                if (drag > 0f)
                    velocity *= Mathf.Clamp01(1f - drag * dt);
            }

            sr.transform.localScale = Vector3.Lerp(startScale, endScale, scaleT);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, p));
            yield return null;
        }

        if (sr != null)
        {
            sr.gameObject.SetActive(false);
            pool.Enqueue(sr);
        }
    }
}