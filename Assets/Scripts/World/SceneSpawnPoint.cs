using System.Collections;
using UnityEngine;

// 씬이 시작될 때 플레이어가 나타나는 위치.
// 포탈로 들어왔으면 Spawn Id가 같은 지점에, 처음 실행했으면 Is Default가 켜진 지점에 생성한다.
public class SceneSpawnPoint : MonoBehaviour
{
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private Grid grid;

    [SerializeField] private string spawnId = "Start";
    [SerializeField] private bool isDefault;

    private void Start()
    {
        if (entitySpawner == null || grid == null)
        {
            Debug.LogError($"SceneSpawnPoint '{spawnId}' needs Entity Spawner and Grid references.");
            return;
        }

        string pendingId = ScenePortal.PendingSpawnId;
        if (!string.IsNullOrEmpty(pendingId) && pendingId == spawnId)
        {
            Spawn();
            return;
        }

        // 맞는 지점이 없을 때(씬을 직접 실행한 경우 등)는 한 프레임 뒤 기본 지점에 생성한다.
        if (isDefault)
            StartCoroutine(SpawnIfNobodyElseDid());
    }

    private IEnumerator SpawnIfNobodyElseDid()
    {
        yield return null;

        if (entitySpawner.CurrentPlayer == null)
            Spawn();
    }

    private void Spawn()
    {
        if (entitySpawner.CurrentPlayer != null)
            return;

        Vector3Int cell = grid.WorldToCell(transform.position);
        if (entitySpawner.SpawnPlayer(cell) != null)
            ScenePortal.MarkArrived(spawnId, gameObject.scene.name);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = isDefault ? Color.green : Color.cyan;
        Gizmos.DrawWireCube(transform.position, new Vector3(0.9f, 0.9f, 0f));
    }
}
