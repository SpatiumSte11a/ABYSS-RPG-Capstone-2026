using Abyss.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

// 마을 NPC 공통 기능: NPC 칸을 막고, 플레이어가 옆 칸에서 E 키를 누르거나 NPC를 클릭하면 Talk()를 부른다.
// 대화 내용은 QuestGiverNpc, ShopkeeperNpc 같은 자식 클래스가 정한다.
public abstract class NpcBase : MonoBehaviour
{
    [SerializeField] protected EntitySpawner entitySpawner;
    [SerializeField] protected DialogueBox dialogueBox;
    [Tooltip("NPC가 서 있는 칸을 막는 데 사용 (실행 중에만 보이지 않는 벽 타일을 둔다)")]
    [SerializeField] private Tilemap walls;

    [Header("Look")]
    [SerializeField] protected string npcName = "Villager";
    [SerializeField] protected Sprite portrait;

    private Vector3Int cell;
    private Tile blockerTile;

    // 지금 씬의 NPC들 (플레이어가 NPC를 클릭했을 때 옆 칸까지 걸어가게 찾는다)
    private static readonly System.Collections.Generic.List<NpcBase> active = new();
    private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
    private void OnDisable() => active.Remove(this);

    // 클릭한 곳(월드 위치, 칸)에 있는 NPC. NPC 칸이거나 NPC 그림 위면 그 NPC
    public static bool TryFindAt(Vector3 world, Vector3Int clickedCell, out NpcBase npc)
    {
        foreach (NpcBase candidate in active)
        {
            if (candidate != null && candidate.isActiveAndEnabled && candidate.IsUnder(world, clickedCell))
            {
                npc = candidate;
                return true;
            }
        }
        npc = null;
        return false;
    }

    private bool IsUnder(Vector3 world, Vector3Int clickedCell)
    {
        if (clickedCell == cell) return true;
        foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sprite.enabled || sprite.sprite == null) continue;
            Bounds bounds = sprite.bounds;
            if (world.x >= bounds.min.x && world.x <= bounds.max.x && world.y >= bounds.min.y && world.y <= bounds.max.y)
                return true;
        }
        return false;
    }

    public string NpcName => npcName;
    public Sprite Portrait => portrait;
    // NPC가 원래 서 있는 칸 (튜토리얼에서 잠시 걸어 나가도 이 칸은 막아 둔다)
    public Vector3Int HomeCell => cell;

    protected abstract void Talk(PlayerController player);

    // 플레이어가 어떤 NPC와 대화를 시작했을 때 (마을 튜토리얼이 "대장장이에게 말 걸기"를 확인한다)
    public static event System.Action<NpcBase> Talked;

    // 비어 있지 않으면 평소 대화 대신 이 한 줄만 말한다 (튜토리얼이 "다른 NPC에게 먼저 가 보라"고 잠시 막을 때)
    private string redirectLine;

    public void SetRedirectLine(string line) => redirectLine = line;

    // 튜토리얼처럼 E 키 없이 대화를 시작할 때 부른다 (평소 대화와 같은 내용)
    public void TalkTo(PlayerController player)
    {
        if (player == null)
            return;
        StartTalk(player);
    }

    private void StartTalk(PlayerController player)
    {
        if (string.IsNullOrEmpty(redirectLine))
            Talk(player);
        else
            dialogueBox.Show(npcName, portrait, redirectLine, player, new DialogueBox.Option("Okay", dialogueBox.Close));
        Talked?.Invoke(this);
    }

    private void Start()
    {
        if (walls == null || dialogueBox == null || entitySpawner == null)
        {
            Debug.LogError($"{name}: Entity Spawner, Dialogue Box and Walls must be assigned.", this);
            enabled = false;
            return;
        }

        cell = walls.layoutGrid.WorldToCell(transform.position);
        transform.position = walls.layoutGrid.GetCellCenterWorld(cell);

        if (!walls.HasTile(cell))
        {
            blockerTile = ScriptableObject.CreateInstance<Tile>();
            walls.SetTile(cell, blockerTile);
        }
    }

    private void OnDestroy()
    {
        if (blockerTile == null)
            return;

        if (walls != null && walls.GetTile(cell) == blockerTile)
            walls.SetTile(cell, null);
        Destroy(blockerTile);
    }

    private bool CanTalkTo(PlayerController player)
    {
        return player != null &&
               player.isActiveAndEnabled &&
               isActiveAndEnabled &&
               entitySpawner != null &&
               entitySpawner.CurrentPlayer == player &&
               !player.IsActing &&
               !PlayerInputLock.IsLocked &&
               !AbyssHUD.BlocksTalking &&
               Time.frameCount != DialogueBox.LastClosedFrame &&
               TurnManager.Instance != null &&
               TurnManager.Instance.CanPlayerAct &&
               !TurnManager.Instance.IsInCombat &&
               IsNextTo(player.CurrentCell);
    }

    public bool TryTalk(PlayerController player)
    {
        if (!CanTalkTo(player))
            return false;

        player.CancelAutoMovement();
        StartTalk(player);
        return true;
    }

    public static bool TryTalkNearby(PlayerController player)
    {
        if (player == null)
            return false;

        NpcBase nearest = null;
        float bestDistance = float.PositiveInfinity;

        foreach (NpcBase candidate in active)
        {
            if (candidate == null ||
                !candidate.CanTalkTo(player))
                continue;

            float distance =
                (candidate.HomeCell -
                 player.CurrentCell).sqrMagnitude;

            if (distance < bestDistance)
            {
                bestDistance = distance;
                nearest = candidate;
            }
        }

        return nearest != null &&
               nearest.TryTalk(player);
    }

    public bool IsNextTo(Vector3Int playerCell)
    {
        Vector3Int offset = playerCell - cell;
        return Mathf.Abs(offset.x) <= 1 && Mathf.Abs(offset.y) <= 1 && offset != Vector3Int.zero;
    }

    private bool IsPointerOnMe(PlayerController player)
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return false;

        Camera camera = player.MovementCamera;
        if (camera == null)
            return false;

        Vector3 world = camera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        return IsUnder(world, walls.layoutGrid.WorldToCell(world));
    }
}
