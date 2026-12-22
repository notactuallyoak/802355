using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private GameObject swarmerPrefab;
    [SerializeField] private float spawnInterval = 0.8f;
    [SerializeField] private float spawnRadius = 11f;

    private float timer;

    private void Start()
    {
        if (ObjectPoolManager.Instance != null && swarmerPrefab != null)
        {
            ObjectPoolManager.Instance.Prewarm(swarmerPrefab, 30);
        }
    }

    private void Update()
    {
        if (playerTransform == null || swarmerPrefab == null) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnAroundPlayer();
            timer = spawnInterval;
        }
    }

    private void SpawnAroundPlayer()
    {
        Vector2 dir = Random.insideUnitCircle.normalized;
        Vector3 spawnPos = playerTransform.position + (Vector3)(dir * spawnRadius);
        ObjectPoolManager.Instance.Spawn(swarmerPrefab, spawnPos, Quaternion.identity);
    }
}