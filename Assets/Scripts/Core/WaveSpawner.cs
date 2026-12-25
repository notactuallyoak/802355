using System;
using System.Collections.Generic;
using UnityEngine;

public class WaveSpawner : MonoBehaviour
{
    public enum SpawnPattern
    {
        RandomCircle,   // Classic survivors trickle
        Ring,           // Full circle surrounding the player
        Cluster,        // Tight squad spawning together on one side
        Line,           // Wall / firing squad marching in a row
        Corners         // Pincer attack from 4 diagonal corners
    }

    [Serializable]
    public class WaveEntry
    {
        public string label;
        public string bannerText;          // Optional arcade pop-up (e.g. "SWARM RUSH!")
        public GameObject prefab;
        public float startTime;
        public float endTime;
        public float spawnInterval = 2f;
        public int countPerSpawn = 1;
        public SpawnPattern pattern = SpawnPattern.RandomCircle;
        public float patternSpacing = 1.1f; // Spacing for Line / Cluster
        public bool spawnOnce;
        public bool pauseOthersWhileActive; // Great for Bosses or Rush events

        [HideInInspector] public float timer;
        [HideInInspector] public bool spawnedOnce;
        [HideInInspector] public bool bannerShown;
    }

    [Header("References")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private float spawnRadius = 12f;
    [SerializeField] private float spawnPadding = 1.0f; // Keeps spawns safely inside ArenaBounds

    [Header("Run Timer (20:00 = 1200s)")]
    [SerializeField] private float maxRunTime = 1200f;
    [SerializeField] private float startOffsetSeconds = 0f;

    [Header("Auto Difficulty Scaling")]
    [SerializeField] private float hpScalePerMinute = 0.05f;    // +5% HP per minute
    [SerializeField] private float speedScalePerMinute = 0.02f; // +2% speed per minute

    public float DifficultyHpMultiplier => 1f + (ElapsedTime / 60f) * hpScalePerMinute;
    public float DifficultySpeedMultiplier => 1f + (ElapsedTime / 60f) * speedScalePerMinute;

    [Header("Waves")]
    [SerializeField] private List<WaveEntry> waves = new();

    public float ElapsedTime { get; private set; }
    public bool VictoryReached { get; private set; }

    private string activeBanner = "";
    private float bannerTimer = 0f;

    private void Start()
    {
        ElapsedTime = startOffsetSeconds;
        foreach (var w in waves)
        {
            w.timer = 0.2f;
            w.spawnedOnce = false;
            w.bannerShown = false;
        }
    }

    private void Update()
    {
        if (VictoryReached || playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
            return;

        float dt = Time.deltaTime;
        ElapsedTime += dt;

        if (bannerTimer > 0f) bannerTimer -= dt;

        if (ElapsedTime >= maxRunTime)
        {
            ElapsedTime = maxRunTime;
            VictoryReached = true;
            ShowBanner("STAGE CLEAR!", 5f);
            return;
        }

        // Check if any active wave wants to pause background spawns
        bool pausedByEvent = false;
        for (int i = 0; i < waves.Count; i++)
        {
            var w = waves[i];
            if (w.pauseOthersWhileActive && ElapsedTime >= w.startTime && ElapsedTime <= w.endTime)
            {
                pausedByEvent = true;
                break;
            }
        }

        Vector2 playerPos = playerTransform.position;

        for (int i = 0; i < waves.Count; i++)
        {
            WaveEntry w = waves[i];
            if (w.prefab == null) continue;
            if (ElapsedTime < w.startTime || ElapsedTime > w.endTime) continue;
            if (pausedByEvent && !w.pauseOthersWhileActive) continue;

            if (!w.bannerShown && !string.IsNullOrEmpty(w.bannerText))
            {
                ShowBanner(w.bannerText, 2.5f);
                w.bannerShown = true;
            }

            if (w.spawnOnce)
            {
                if (!w.spawnedOnce)
                {
                    SpawnBatch(w, playerPos);
                    w.spawnedOnce = true;
                }
                continue;
            }

            w.timer -= dt;
            if (w.timer <= 0f)
            {
                SpawnBatch(w, playerPos);
                w.timer = Mathf.Max(0.05f, w.spawnInterval);
            }
        }
    }

    private void ShowBanner(string text, float duration)
    {
        activeBanner = text;
        bannerTimer = duration;
    }

    private void SpawnBatch(WaveEntry w, Vector2 playerPos)
    {
        int count = Mathf.Max(1, w.countPerSpawn);

        switch (w.pattern)
        {
            case SpawnPattern.Ring:
            {
                float step = 360f / count;
                float baseAngle = UnityEngine.Random.Range(0f, 360f);
                for (int i = 0; i < count; i++)
                {
                    float angle = baseAngle + i * step;
                    float rad = angle * Mathf.Deg2Rad;
                    Vector2 pos = playerPos + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * spawnRadius;
                    GameObject go = SpawnPrefab(w.prefab, pos);
                    if (go != null && go.TryGetComponent(out OrbiterEnemy orbiter))
                    {
                        Vector2 actualOffset = (Vector2)go.transform.position - playerPos;
                        float actualRadius = actualOffset.magnitude;
                        float actualAngle = Mathf.Atan2(actualOffset.y, actualOffset.x) * Mathf.Rad2Deg;
                        orbiter.SetupOrbit(actualAngle, actualRadius);
                    }
                }
                break;
            }

            case SpawnPattern.Cluster:
            {
                Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
                if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
                Vector2 center = ClampToArena(playerPos + dir * spawnRadius);
                for (int i = 0; i < count; i++)
                {
                    Vector2 offset = UnityEngine.Random.insideUnitCircle * w.patternSpacing;
                    SpawnPrefab(w.prefab, center + offset);
                }
                break;
            }

            case SpawnPattern.Line:
            {
                Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
                if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                Vector2 center = ClampToArena(playerPos + dir * spawnRadius);
                float half = (count - 1) * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    Vector2 pos = center + perp * ((i - half) * w.patternSpacing);
                    SpawnPrefab(w.prefab, pos);
                }
                break;
            }

            case SpawnPattern.Corners:
            {
                Vector2[] dirs =
                {
                    new Vector2( 1,  1).normalized,
                    new Vector2(-1,  1).normalized,
                    new Vector2(-1, -1).normalized,
                    new Vector2( 1, -1).normalized
                };
                for (int i = 0; i < count; i++)
                {
                    Vector2 d = dirs[i % 4];
                    Vector2 jitter = UnityEngine.Random.insideUnitCircle * 0.8f;
                    SpawnPrefab(w.prefab, playerPos + d * spawnRadius + jitter);
                }
                break;
            }

            default: // RandomCircle
            {
                for (int i = 0; i < count; i++)
                {
                    Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
                    SpawnPrefab(w.prefab, playerPos + dir * spawnRadius);
                }
                break;
            }
        }
    }

    private Vector2 ClampToArena(Vector2 pos)
    {
        if (ArenaBounds.Instance != null)
            return ArenaBounds.Instance.ClampPosition(pos, spawnPadding);
        return pos;
    }

    private GameObject SpawnPrefab(GameObject prefab, Vector2 pos)
    {
        pos = ClampToArena(pos);
        GameObject go = ObjectPoolManager.Instance != null
            ? ObjectPoolManager.Instance.Spawn(prefab, pos, Quaternion.identity)
            : Instantiate(prefab, pos, Quaternion.identity);

        if (go != null && go.TryGetComponent(out EnemyBase enemy))
        {
            enemy.ApplyDifficultyScaling(DifficultyHpMultiplier, DifficultySpeedMultiplier);
        }

        return go;
    }
}