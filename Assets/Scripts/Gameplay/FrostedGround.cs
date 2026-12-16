using System.Collections.Generic;
using UnityEngine;

// Frost Storm이 남기는 얼어붙은 바닥. 지금 맵(HUD)에만 있고 씬이 바뀌면 같이 사라진다.
// 유닛(플레이어·보이는 적·안 보이는 적, 시전자 포함)이 얼음 위에서 자기 턴을 시작할 때, 새로 들어선 경우에만
// Frost Storm과 같은 동결(고정 확률, 같은 턴 수, FrozenStatus)을 한 번 굴린다. 계속 서 있으면 다시 굴리지 않으므로
// 동결이 풀린 뒤 얼음을 벗어날 기회가 있다. 직격으로 이미 판정한 유닛은 MarkExposed로 같은 노출에서 다시 굴리지 않는다.
// 남은 라운드는 적 턴이 모두 끝날 때(RoundCompleted) 1씩 준다.
public sealed class FrostedGround : MonoBehaviour
{
    private sealed class Tile
    {
        public int remaining;
        public GroundFireView view;
        public FrostSettings settings;
    }

    public static FrostedGround Active { get; private set; }

    [Tooltip("바닥 때문에 얼었을 때 유닛 위치에서 한 번 재생 (Effects/Debuffs/Spd_DownEffect)")]
    [SerializeField] private GameObject holdEffect;

    private readonly Dictionary<Vector3Int, Tile> tiles = new();
    // 지금 얼음 위에 머무는 중이라 다시 굴리지 않는 유닛과, 마지막으로 확인한 칸
    private readonly Dictionary<UnitStats, Vector3Int> exposure = new();
    private TurnManager turns;

    public int Count => tiles.Count;
    public int Rounds(Vector3Int cell) => tiles.TryGetValue(cell, out Tile tile) ? tile.remaining : 0;
    public bool IsExposed(UnitStats unit) => unit != null && exposure.ContainsKey(unit);

    private void OnEnable() => Active = this;

    private void OnDisable()
    {
        if (Active == this) Active = null;
    }

    private void Start()
    {
        turns = TurnManager.Instance;
        if (turns == null) return;
        turns.UnitTurnStarted += BeginUnitTurn;
        turns.RoundCompleted += EndRound;
    }

    private void OnDestroy()
    {
        if (turns != null)
        {
            turns.UnitTurnStarted -= BeginUnitTurn;
            turns.RoundCompleted -= EndRound;
        }
        foreach (Tile tile in tiles.Values) RemoveView(tile);
    }

    // 칸을 얼린다. 이미 얼어 있으면 남은 라운드만 큰 값으로 맞춘다(겹치지 않는다). 동결 확률·턴은 settings를 쓴다
    public void Add(Vector3Int cell, FrostSettings settings, Vector3 position)
    {
        if (settings == null || settings.groundRounds <= 0) return;
        if (!tiles.TryGetValue(cell, out Tile tile))
        {
            tile = new Tile();
            tiles.Add(cell, tile);
        }
        tile.remaining = Mathf.Max(tile.remaining, settings.groundRounds);
        tile.settings = settings;
        if (tile.view == null && settings.groundPrefab != null && Application.isPlaying)
            tile.view = Instantiate(settings.groundPrefab, position, Quaternion.identity);
    }

    // 직격 동결을 굴린 유닛(성공·실패 모두). 같은 얼음 위에 머무는 동안 바닥이 다시 굴리지 않는다
    public void MarkExposed(UnitStats unit, Vector3Int cell)
    {
        if (unit != null && tiles.ContainsKey(cell)) exposure[unit] = cell;
    }

    // 예전 호출과 호환용. 지금 동결 상태인지만 알려준다(확률·연출 없음). 얼어 있으면 그 턴은 TurnManager가 통째로 넘긴다
    public static bool HoldsInPlace(Component unit, Vector3Int cell) => FrozenStatus.IsFrozenUnit(unit);

    // TurnManager.UnitTurnStarted: 얼음 위에서 턴을 시작했고 새로 들어선 경우에만 한 번 굴린다
    public void BeginUnitTurn(UnitStats unit, Vector3Int cell)
    {
        if (unit == null || unit.IsDead) return;
        if (!tiles.TryGetValue(cell, out Tile tile))
        {
            exposure.Remove(unit); // 얼음을 벗어났다. 다시 들어서면 새 노출이다
            return;
        }
        bool staying = exposure.ContainsKey(unit);
        exposure[unit] = cell;
        if (staying) return;
        if (FrozenStatus.TryFreeze(unit, tile.settings) && unit.GetComponent<EnemyController>() == null &&
            holdEffect != null && Application.isPlaying)
            Instantiate(holdEffect, unit.transform.position, Quaternion.identity);
    }

    public void EndRound()
    {
        foreach (Vector3Int cell in new List<Vector3Int>(tiles.Keys))
        {
            Tile tile = tiles[cell];
            if (--tile.remaining > 0) continue;
            RemoveView(tile);
            tiles.Remove(cell);
        }
        // 죽거나 사라진 유닛, 녹아 없어진 칸의 기록은 지운다
        foreach (UnitStats unit in new List<UnitStats>(exposure.Keys))
            if (unit == null || unit.IsDead || !tiles.ContainsKey(exposure[unit])) exposure.Remove(unit);
    }

    private static void RemoveView(Tile tile)
    {
        if (tile.view == null) return;
        if (Application.isPlaying) Destroy(tile.view.gameObject);
        else DestroyImmediate(tile.view.gameObject);
        tile.view = null;
    }
}
