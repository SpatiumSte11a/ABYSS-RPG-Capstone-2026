using System.Collections;
using UnityEngine;

// Fixed-map encounter for the extracted Showcase Slime Forest. Uses the real
// enemy prefabs, spawner, AI and rewards. Cells remain editable in the Inspector.
[DisallowMultipleComponent]
public sealed class ShowcaseSlimeArena : MonoBehaviour
{
    public ShowcaseDungeonArrival arrival;
    public EnemyController[] ordinaryPrefabs;
    public Vector3Int[] ordinaryCells;
    public EnemyController bossPrefab;
    public Vector3Int bossCell;
    private EnemyController boss;
    private UnitStats bossStats;
    private bool opened;

    private IEnumerator Start()
    {
        if (gameObject.scene.name != "Showcase_SlimeForest") yield break;
        if (arrival == null || ordinaryPrefabs == null || ordinaryCells == null ||
            ordinaryPrefabs.Length != ordinaryCells.Length || bossPrefab == null)
        { Debug.LogError("[Showcase slime] Missing encounter references.", this); yield break; }
        while (!arrival.Ready) yield return null;
        var used = new System.Collections.Generic.HashSet<Vector3Int> { arrival.ArrivalCell };
        foreach (var cell in ordinaryCells)
            if (!used.Add(cell) || !DungeonCellRules.IsWalkable(cell, arrival.floor, arrival.walls))
            { Debug.LogError("[Showcase slime] Invalid ordinary spawn cell " + cell, this); yield break; }
        if (!used.Add(bossCell) || !DungeonCellRules.IsWalkable(bossCell, arrival.floor, arrival.walls))
        { Debug.LogError("[Showcase slime] Invalid boss cell " + bossCell, this); yield break; }
        if (System.Array.Exists(ordinaryPrefabs, p => p == null))
        { Debug.LogError("[Showcase slime] Missing ordinary enemy prefab.", this); yield break; }
        int count = 0;
        for (int i = 0; i < ordinaryCells.Length; i++)
            if (arrival.spawner.SpawnEnemy(ordinaryPrefabs[i], ordinaryCells[i]) != null) count++;
        boss = arrival.spawner.SpawnEnemy(bossPrefab, bossCell);
        if (boss == null) { Debug.LogError("[Showcase slime] Boss spawn failed.", this); yield break; }
        boss.ConfigureAsBoss();
        bossStats = boss.GetComponent<UnitStats>();
        if (bossStats == null) { Debug.LogError("[Showcase slime] Boss stats missing.", this); yield break; }
        bossStats.Died += OnBossDied;
        Debug.Log("[Showcase slime] Spawned " + count + "/" + ordinaryCells.Length + " ordinary enemies and Slime Lord.", this);
    }
    private void OnDestroy() { if (bossStats != null) bossStats.Died -= OnBossDied; }
    private void OnBossDied()
    {
        if (opened) return;
        opened = true;
        Vector3Int deathCell = boss != null ? boss.CurrentCell : bossCell;
        StartCoroutine(OpenExit(deathCell));
    }
    private IEnumerator OpenExit(Vector3Int deathCell)
    {
        yield return null; // allow loot and death listeners to finish
        var player = arrival.spawner.CurrentPlayer;
        // Prefer a reachable free cell two or three steps away, so the portal
        // does not overlap the corpse. Never place it on the death cell.
        var dirs = new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
        var visited = new System.Collections.Generic.HashSet<Vector3Int> { deathCell };
        var queue = new System.Collections.Generic.Queue<(Vector3Int cell, int distance)>();
        queue.Enqueue((deathCell, 0));
        var nearby = new System.Collections.Generic.List<Vector3Int>();
        var adjacent = new System.Collections.Generic.List<Vector3Int>();
        while (queue.Count > 0)
        {
            var (cell, distance) = queue.Dequeue();
            if (distance > 0 && cell != arrival.ArrivalCell && !ScenePortal.IsPlayerOnCell(player, cell) &&
                EnemyController.GetEnemyAtCell(cell) == null)
            {
                if (distance == 1) adjacent.Add(cell);
                else nearby.Add(cell);
            }
            if (distance >= 3) continue;
            foreach (var dir in dirs)
            {
                var next = cell + dir;
                if (visited.Contains(next) || !DungeonCellRules.IsWalkable(next, arrival.floor, arrival.walls)) continue;
                visited.Add(next); queue.Enqueue((next, distance + 1));
            }
        }
        nearby.AddRange(adjacent);
        foreach (var cell in nearby)
            if (arrival.CreateReturn(cell, "Showcase Return Portal (Slime Lord)") != null)
            {
                Abyss.UI.AbyssHUD.Notify(ShowcasePortalLabels.Localized("The return portal is open.", "귀환 포탈이 열렸습니다.", "Портал возвращения открыт."));
                yield break;
            }
        Abyss.UI.AbyssHUD.Notify(ShowcasePortalLabels.Localized("Return to the entrance portal to leave.", "입구 포탈로 돌아가세요.", "Вернитесь к порталу у входа."));
    }

    private void OnDrawGizmosSelected()
    {
        if (arrival == null || arrival.grid == null) return;
        Gizmos.color = Color.yellow;
        if (ordinaryCells != null) foreach (var c in ordinaryCells) Gizmos.DrawWireSphere(arrival.grid.GetCellCenterWorld(c), .35f);
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(arrival.grid.GetCellCenterWorld(bossCell), .45f);
    }
}
