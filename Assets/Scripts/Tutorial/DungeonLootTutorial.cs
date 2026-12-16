using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.Tilemaps;

// 던전 1층에 처음 들어왔을 때, 함정 안내(DungeonTrapTutorial) 다음에 나오는 박스·보물상자 안내 (DungeonFloor01_Goblins 씬에 하나).
//  1) 플레이어 가까이에 실제 1층 박스와 작은 보물상자를 하나씩 놓는다 (Props 타일맵에 기존 PropTile을 칠한다).
//  2) 박스 옆에서 우클릭해 부수게 한다. 연습용 박스는 꽝이 없도록 PlayerPropInteractor에 "반드시 보상"을 표시한다.
//  3) 보물상자 옆에서 좌클릭해 열게 하고, 상자 창을 닫으면 박스·통·상자에서 무엇이 나오는지 설명한다.
// 부수기·열기·보상은 모두 기존 PlayerController / PlayerPropInteractor가 처리한다. 이 컴포넌트는 놓고 안내만 한다.
// 한 번 본 안내는 TutorialJournal(PlayerPrefs, 새 게임이면 비워짐)에 마지막 제목이 남아 다시 나오지 않는다.
public sealed class DungeonLootTutorial : MonoBehaviour
{
    private const string GuideStep = "DUNGEON GUIDE";

    [Header("Scene references")]
    [SerializeField] private DungeonBuilder builder;
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private AbyssSpikeTrapGrid trapGrid;
    [Tooltip("이 안내는 함정 안내가 끝난 뒤에 시작한다 (비우면 바로 시작)")]
    [SerializeField] private DungeonTrapTutorial trapTutorial;
    [SerializeField] private TutorialHint hint;
    [Tooltip("박스와 상자 위 화살표 (비워도 된다)")]
    [SerializeField] private TutorialMarker marker;

    [Header("Props to place (existing PropTiles)")]
    [Tooltip("부술 수 있는 박스 (Data/PropTiles/Variants/Grass/Grass_Box_Medium_PropTile)")]
    [SerializeField] private PropTile boxTile;
    [Tooltip("보물상자 (Data/PropTiles/Variants/Grass/Grass_Chest_Small_PropTile)")]
    [SerializeField] private PropTile chestTile;

    [Header("Timing (seconds)")]
    [Tooltip("함정 안내가 끝난 뒤 박스·상자가 나타날 때까지")]
    [SerializeField, Min(0f)] private float startDelay = 1f;
    [Tooltip("박스 안내가 뜬 뒤 입력을 잠가 두는 시간. 함정 안내가 끝난 순간부터 이 시간이 지날 때까지 플레이어가 움직일 수 없다")]
    [SerializeField, Min(0f)] private float introLockSeconds = 2.5f;
    [Tooltip("상자 창을 닫은 뒤 마지막 설명을 보여 주는 시간. 글이 길어서 넉넉히 둔다 (X로 먼저 닫을 수 있다)")]
    [SerializeField, Min(1f)] private float summarySeconds = 60f;

    [Header("Hints")]
    [SerializeField] private string breakTitle = "Break boxes";
    [TextArea(2, 4)]
    [SerializeField] private string breakBody =
        "Boxes and barrels can be broken.\n" +
        "Walk next to the box and RIGHT-CLICK it to smash it.";
    [SerializeField] private string openTitle = "Open treasure chests";
    [TextArea(2, 4)]
    [SerializeField] private string openBody =
        "Stand next to the chest and LEFT-CLICK it to open it.\n" +
        "Chests cannot be opened during combat.";
    [SerializeField] private string summaryTitle = "Loot is everywhere";
    [TextArea(4, 8)]
    [SerializeField] private string summaryBody =
        "Chest items stay inside until you take them, so you can come back later.\n" +
        "Boxes, barrels and chests appear in random places on every floor.\n" +
        "Barrels can drop Gold or potions.\n" +
        "Boxes can drop potions, food or gear.\n" +
        "Chests hold food, potions and sometimes better gear.\n" +
        "Food and potions restore HP and MP, so check every room!";

    private PlayerController player;
    private bool lockedPlayer;

    private struct Spot
    {
        public Vector3Int Anchor;    // 타일을 칠하는 칸
        public Vector3Int Approach;  // 플레이어가 서서 부수거나 여는 칸
    }

    private IEnumerator Start()
    {
        if (TutorialJournal.Contains(summaryTitle))
        {
            enabled = false;
            yield break;
        }

        if (builder == null || entitySpawner == null || hint == null || boxTile == null || chestTile == null)
        {
            Debug.LogError($"{name}: scene references are missing.", this);
            yield break;
        }

        PlayerPersistence persistence = null;
        while (player == null || persistence == null || !persistence.IsRestored || builder.CurrentMap == null)
        {
            player = entitySpawner.CurrentPlayer;
            if (player != null) player.TryGetComponent(out persistence);
            yield return null;
        }

        while (trapTutorial != null && !trapTutorial.IsFinished) yield return null;

        // 함정 안내가 끝나자마자 입력을 잠가서, 박스·상자가 놓이고 안내가 뜰 때까지 다른 곳(적)으로 가지 못하게 한다.
        // 함정 안내 중 전투가 시작됐으면 전투가 끝난 뒤에 잠근다 (전투 중에 잠그면 턴이 멈춘다)
        yield return WaitUntilOutOfCombat();
        LockPlayer();
        yield return new WaitForSeconds(startDelay);
        // 잠그기 직전에 적이 먼저 다가와 전투가 시작됐을 수도 있다
        if (IsInCombat())
        {
            UnlockPlayer();
            yield return WaitUntilOutOfCombat();
            LockPlayer();
        }

        if (!TryPlaceProps(out Spot box, out Spot chest))
        {
            UnlockPlayer();
            Debug.LogWarning($"{name}: no room for the box and chest near the player, skipping the loot tutorial.", this);
            yield break;
        }

        Tilemap props = builder.Props;
        if (player.TryGetComponent(out PlayerPropInteractor interactor))
            interactor.GuaranteeLootAt(props, box.Anchor);
        Debug.Log("LOOT_TUTORIAL: box at " + box.Anchor + ", chest at " + chest.Anchor, this);

        // 1) 박스 부수기
        hint.Show(GuideStep, breakTitle, breakBody);
        PointAt(box.Anchor);
        // 박스와 안내를 볼 시간 동안 입력을 잠가 둔다 (그 사이 전투가 시작되면 바로 푼다)
        float unlockAt = Time.time + introLockSeconds;
        while (Time.time < unlockAt && !IsInCombat()) yield return null;
        UnlockPlayer();
        while (props.GetTile(box.Anchor) != null) yield return null;
        hint.MarkDone();

        // 2) 보물상자 열기
        yield return new WaitForSeconds(hint.TimeUntilReplaceable);
        hint.Show(GuideStep, openTitle, openBody);
        PointAt(chest.Anchor);
        while (!ChestInventoryWindow.IsOpen) yield return null;
        if (marker != null) marker.Hide();

        // 3) 상자 창이 화면 대부분을 가리므로, 창을 닫은 뒤에 정리 설명을 보여 준다
        hint.MarkDone();
        hint.Hide();
        while (ChestInventoryWindow.IsOpen) yield return null;
        hint.Show(GuideStep, summaryTitle, summaryBody);
        float hideAt = Time.time + summarySeconds;
        while (hint.IsShown && Time.time < hideAt) yield return null;
        hint.Hide();
    }

    private static bool IsInCombat()
    {
        return TurnManager.Instance != null && TurnManager.Instance.IsInCombat;
    }

    private static IEnumerator WaitUntilOutOfCombat()
    {
        while (IsInCombat()) yield return null;
    }

    // 이 튜토리얼이 건 잠금만 푼다 (대화창 등 다른 곳이 건 잠금은 건드리지 않는다)
    private void LockPlayer()
    {
        PlayerInputLock.Lock(player);
        lockedPlayer = true;
    }

    private void UnlockPlayer()
    {
        if (!lockedPlayer) return;
        lockedPlayer = false;
        PlayerInputLock.Unlock();
    }

    // 잠가 둔 채로 이 오브젝트가 꺼지거나 씬을 떠나도 플레이어가 묶이지 않게 한다
    private void OnDisable() => UnlockPlayer();

    private void PointAt(Vector3Int cell)
    {
        if (marker != null) marker.Point(builder.Floor.GetCellCenterWorld(cell));
    }

    // 플레이어 상하좌우 두 칸 앞(옆으로 한 칸 비킨 자리 포함)에 박스와 상자를 놓아 본다.
    // 놓은 뒤에도 플레이어가 둘 다의 옆 칸까지 걸어갈 수 있는 첫 조합을 쓴다. 안 되면 지우고 다음 조합을 본다.
    private bool TryPlaceProps(out Spot box, out Spot chest)
    {
        List<Spot> spots = CandidateSpots(player.CurrentCell);
        HashSet<Vector3Int> reachableBefore = FloodReachable(player.CurrentCell);
        foreach (Spot boxSpot in spots)
        {
            if (!CanPlace(boxTile, boxSpot)) continue;
            foreach (Spot chestSpot in spots)
            {
                if (chestSpot.Anchor == boxSpot.Anchor || !CanPlace(chestTile, chestSpot)) continue;
                if (Overlaps(boxTile, boxSpot, chestTile, chestSpot)) continue;

                Paint(boxSpot.Anchor, boxTile);
                Paint(chestSpot.Anchor, chestTile);
                if (CanReach(boxSpot.Approach) && CanReach(chestSpot.Approach) && KeepsMapConnected(reachableBefore))
                {
                    box = boxSpot;
                    chest = chestSpot;
                    return true;
                }
                Paint(boxSpot.Anchor, null);
                Paint(chestSpot.Anchor, null);
            }
        }
        box = default;
        chest = default;
        return false;
    }

    private static List<Spot> CandidateSpots(Vector3Int center)
    {
        // 위쪽은 화면 위 안내창에 화살표가 가려지기 쉬워서 마지막에 본다
        Vector3Int[] directions = { Vector3Int.left, Vector3Int.right, Vector3Int.down, Vector3Int.up };
        List<Spot> spots = new List<Spot>();
        foreach (Vector3Int forward in directions)
        {
            Vector3Int side = new Vector3Int(forward.y, forward.x, 0);
            foreach (Vector3Int offset in new[] { Vector3Int.zero, side, -side })
                spots.Add(new Spot { Anchor = center + forward * 2 + offset, Approach = center + forward + offset });
        }
        return spots;
    }

    // 그림이 덮는 칸 (키 큰 박스는 위 칸까지 그려진다). 이동을 막는 칸은 PropRules가 따로 정한다
    private static List<Vector3Int> CoveredCells(PropTile tile, Vector3Int anchor)
    {
        List<Vector3Int> cells = new List<Vector3Int> { anchor };
        if (tile.additionalFootprintCells != null)
            foreach (Vector2Int offset in tile.additionalFootprintCells)
                cells.Add(anchor + new Vector3Int(offset.x, offset.y, 0));
        return cells;
    }

    // 그림이 덮을 칸과 서 있을 칸이 모두 빈 바닥이어야 한다 (함정·적·다른 소품이 없는 곳)
    private bool CanPlace(PropTile tile, Spot spot)
    {
        if (!IsFreeFloor(spot.Approach)) return false;
        foreach (Vector3Int cell in CoveredCells(tile, spot.Anchor))
            if (cell == spot.Approach || !IsFreeFloor(cell)) return false;
        return true;
    }

    private bool IsFreeFloor(Vector3Int cell)
    {
        return cell != player.CurrentCell &&
               DungeonCellRules.IsWalkable(cell, builder.Floor, builder.Walls) &&
               builder.Props.GetTile(cell) == null &&
               (builder.OpaqueProps == null || builder.OpaqueProps.GetTile(cell) == null) &&
               (trapGrid == null || !trapGrid.HasTrapAt(cell)) &&
               EnemyController.GetEnemyAtCell(cell) == null;
    }

    private static bool Overlaps(PropTile a, Spot spotA, PropTile b, Spot spotB)
    {
        List<Vector3Int> cellsA = CoveredCells(a, spotA.Anchor);
        cellsA.Add(spotA.Approach);
        foreach (Vector3Int cell in CoveredCells(b, spotB.Anchor))
            if (cellsA.Contains(cell)) return true;
        return cellsA.Contains(spotB.Approach) && spotB.Approach != spotA.Approach;
    }

    private void Paint(Vector3Int cell, PropTile tile)
    {
        builder.Props.SetTile(cell, tile);
        DungeonCellRules.Rebuild(builder.Props, builder.OpaqueProps);
    }

    // 플레이어가 갈 수 있는 모든 칸을 구한다 (적은 움직이므로 무시한다)
    private HashSet<Vector3Int> FloodReachable(Vector3Int start)
    {
        Vector3Int[] directions = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };
        HashSet<Vector3Int> visited = new HashSet<Vector3Int> { start };
        Queue<Vector3Int> queue = new Queue<Vector3Int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            Vector3Int current = queue.Dequeue();
            foreach (Vector3Int direction in directions)
            {
                Vector3Int next = current + direction;
                if (visited.Contains(next) || !DungeonCellRules.IsWalkable(next, builder.Floor, builder.Walls)) continue;
                visited.Add(next);
                queue.Enqueue(next);
            }
        }
        return visited;
    }

    // 박스·상자를 놓은 뒤에도, 원래 갈 수 있던 칸(소품이 올라간 칸 제외)에 모두 갈 수 있어야 한다.
    // 좁은 통로를 막아 길이 끊기는 자리를 걸러 낸다
    private bool KeepsMapConnected(HashSet<Vector3Int> reachableBefore)
    {
        HashSet<Vector3Int> reachableAfter = FloodReachable(player.CurrentCell);
        foreach (Vector3Int cell in reachableBefore)
            if (DungeonCellRules.IsWalkable(cell, builder.Floor, builder.Walls) && !reachableAfter.Contains(cell))
                return false;
        return true;
    }

    private bool CanReach(Vector3Int cell)
    {
        return GridPathfinder.FindPath(player.CurrentCell, cell, builder.Floor, builder.Walls).Count > 0;
    }
}
