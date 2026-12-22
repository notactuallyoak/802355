using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyManager : MonoBehaviour
{
    public static EnemyManager Instance { get; private set; }

    [SerializeField] private Transform playerTransform;
    [SerializeField] private float playerHitRadius = 0.4f;

    [Header("Spatial Grid (Separation)")]
    [SerializeField] private float cellSize = 1.0f;
    [SerializeField] private int tableSize = 4096; // Keep power of 2
    [SerializeField] private int maxNeighborChecks = 8;

    private readonly List<EnemyBase> activeEnemies = new();
    private PlayerController playerController;

    // Flat linked-list spatial grid
    private int[] cellHeads;
    private int[] nextInCell = new int[512];
    private int tableMask;

    [Header("Debug Visuals")]
    [SerializeField] private bool showGridGizmos = true;
    [SerializeField, Min(1)] private int debugGridRadius = 10; // Cells around player to draw
    [SerializeField] private bool showCellCounts = false;     // Toggle off at 5k+ if Editor slows down

    public IReadOnlyList<EnemyBase> ActiveEnemies => activeEnemies;
    public int ActiveEnemyCount => activeEnemies.Count;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        tableSize = Mathf.NextPowerOfTwo(Mathf.Max(256, tableSize));
        tableMask = tableSize - 1;
        cellHeads = new int[tableSize];

        if (playerTransform != null)
            playerController = playerTransform.GetComponent<PlayerController>();
    }

    private void Update()
    {
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy) return;

        RebuildGrid();

        float dt = Time.deltaTime;
        Vector2 playerPos = playerTransform.position;

        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            activeEnemies[i].Tick(i, playerPos, playerController, playerHitRadius, dt);
        }
    }

    private void RebuildGrid()
    {
        int count = activeEnemies.Count;
        if (nextInCell.Length < count)
        {
            nextInCell = new int[Mathf.NextPowerOfTwo(count)];
        }

        Array.Fill(cellHeads, -1);
        float invCell = 1f / Mathf.Max(0.1f, cellSize);

        for (int i = 0; i < count; i++)
        {
            Vector3 pos = activeEnemies[i].transform.position;
            int cx = Mathf.FloorToInt(pos.x * invCell);
            int cy = Mathf.FloorToInt(pos.y * invCell);
            int hash = ((cx * 73856093) ^ (cy * 19349663)) & tableMask;

            nextInCell[i] = cellHeads[hash];
            cellHeads[hash] = i;
        }
    }

    public Vector2 ComputeSeparation(int selfIndex, Vector2 pos, float radius)
    {
        Vector2 push = Vector2.zero;
        float sqrRadius = radius * radius;
        float invCell = 1f / Mathf.Max(0.1f, cellSize);
        int baseX = Mathf.FloorToInt(pos.x * invCell);
        int baseY = Mathf.FloorToInt(pos.y * invCell);
        int checkedCount = 0;

        for (int ox = -1; ox <= 1; ox++)
        {
            for (int oy = -1; oy <= 1; oy++)
            {
                int hash = (((baseX + ox) * 73856093) ^ ((baseY + oy) * 19349663)) & tableMask;
                int otherIdx = cellHeads[hash];

                while (otherIdx != -1)
                {
                    if (otherIdx != selfIndex)
                    {
                        Vector2 diff = pos - (Vector2)activeEnemies[otherIdx].transform.position;
                        float sqrDist = diff.sqrMagnitude;

                        if (sqrDist < sqrRadius)
                        {
                            if (sqrDist > 0.0001f)
                            {
                                float dist = Mathf.Sqrt(sqrDist);
                                push += (diff / dist) * (1f - dist / radius);
                            }
                            else
                            {
                                // Exact same position fallback so they split cleanly
                                push += new Vector2((selfIndex & 1) == 0 ? 1f : -1f, ((selfIndex >> 1) & 1) == 0 ? 1f : -1f);
                            }

                            checkedCount++;
                            if (checkedCount >= maxNeighborChecks) return push;
                        }
                    }

                    otherIdx = nextInCell[otherIdx];
                }
            }
        }

        return push;
    }

    public void Register(EnemyBase enemy)
    {
        if (!activeEnemies.Contains(enemy)) activeEnemies.Add(enemy);
    }

    public void Unregister(EnemyBase enemy)
    {
        activeEnemies.Remove(enemy);
    }

    public EnemyBase FindNearestEnemy(Vector2 origin, float maxRange, HashSet<int> excludeIds = null)
    {
        EnemyBase nearest = null;
        float minSqrDist = maxRange * maxRange;

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EnemyBase enemy = activeEnemies[i];
            if (!enemy.gameObject.activeSelf) continue;
            if (excludeIds != null && excludeIds.Contains(enemy.GetInstanceID())) continue;

            float sqrDist = ((Vector2)enemy.transform.position - origin).sqrMagnitude;
            if (sqrDist < minSqrDist)
            {
                minSqrDist = sqrDist;
                nearest = enemy;
            }
        }

        return nearest;
    }

    private GUIStyle debugStyle;

    private void OnGUI()
    {
        if (debugStyle == null)
        {
            debugStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 32,
                normal = { textColor = Color.white }
            };
        }

        GUI.Label(new Rect(15, 15, 400, 60), $"Enemies: {activeEnemies.Count}", debugStyle);
    }

    private void OnDrawGizmos()
    {
        if (!showGridGizmos) return;

        float size = Mathf.Max(0.1f, cellSize);
        float invCell = 1f / size;

        Vector2 centerPos = playerTransform != null ? (Vector2)playerTransform.position : Vector2.zero;
        int centerX = Mathf.FloorToInt(centerPos.x * invCell);
        int centerY = Mathf.FloorToInt(centerPos.y * invCell);

        // Draw grid lines
        Gizmos.color = new Color(1f, 1f, 1f, 0.15f);
        for (int ox = -debugGridRadius; ox <= debugGridRadius; ox++)
        {
            for (int oy = -debugGridRadius; oy <= debugGridRadius; oy++)
            {
                int cx = centerX + ox;
                int cy = centerY + oy;
                Vector3 cellCenter = new Vector3((cx + 0.5f) * size, (cy + 0.5f) * size, 0f);
                Gizmos.DrawWireCube(cellCenter, new Vector3(size, size, 0f));
            }
        }

        // Highlight occupied cells while playing
        if (!Application.isPlaying || cellHeads == null) return;

        for (int ox = -debugGridRadius; ox <= debugGridRadius; ox++)
        {
            for (int oy = -debugGridRadius; oy <= debugGridRadius; oy++)
            {
                int cx = centerX + ox;
                int cy = centerY + oy;
                int hash = ((cx * 73856093) ^ (cy * 19349663)) & tableMask;

                int idx = cellHeads[hash];
                int countInCell = 0;

                while (idx != -1 && idx < activeEnemies.Count)
                {
                    Vector3 pos = activeEnemies[idx].transform.position;
                    if (Mathf.FloorToInt(pos.x * invCell) == cx && Mathf.FloorToInt(pos.y * invCell) == cy)
                    {
                        countInCell++;
                    }
                    idx = nextInCell[idx];
                }

                if (countInCell > 0)
                {
                    Vector3 cellCenter = new Vector3((cx + 0.5f) * size, (cy + 0.5f) * size, 0f);
                    // Green = 1 enemy, shifts toward red at 8+ enemies in one cell
                    float t = Mathf.Clamp01((countInCell - 1) / 7f);
                    Color c = Color.Lerp(Color.green, Color.red, t);
                    c.a = 0.25f;
                    Gizmos.color = c;
                    Gizmos.DrawCube(cellCenter, new Vector3(size * 0.96f, size * 0.96f, 0f));

    #if UNITY_EDITOR
                    if (showCellCounts)
                    {
                        UnityEditor.Handles.Label(cellCenter, countInCell.ToString());
                    }
    #endif
                }
            }
        }

        // Highlight the player's current 3x3 neighbor check area
        Gizmos.color = Color.yellow;
        Vector3 checkCenter = new Vector3((centerX + 0.5f) * size, (centerY + 0.5f) * size, 0f);
        Gizmos.DrawWireCube(checkCenter, new Vector3(size * 3f, size * 3f, 0f));
    }
}