using UnityEngine;

// UnitDeathMotion이 만드는 시체 오브젝트. 프레임을 재생하며 밀려난 뒤, 마지막 프레임으로 바닥에 남는다.
//  - SpriteRenderer만 있다. Animator, 콜라이더, 체력, AI, 입력은 없다. Died 순간의 Material·정렬·좌우 반전을 복사하고 원본은 바꾸지 않는다.
//  - 유닛이 있던 씬에 만들어지므로 그 씬이 내려가거나 다시 불러와지면(재시도, 포털) 함께 사라진다. 현재 맵에서만 남는다.
//  - 살아 있는 유닛을 참조하지 않는다. 시체가 놓인 칸이 시야 밖이면 숨기고, 다시 보이면 나타난다.
public class UnitDeathGhost : MonoBehaviour
{
    private const float PixelsPerUnit = 32f;
    private const int KickSamples = 8; // 벽을 찾을 때 튕겨 나가는 길을 몇 번 나눠 볼지

    private SpriteRenderer body;
    private UnitDeathSequence sequence;  // 없으면 Died 순간의 그림을 그대로 둔다
    private UnitDeathMotion.Settings settings;
    private PlayerController map;        // 칸 크기와 벽·바닥 판정. 플레이어 이동과 같은 맵
    private FogOfWar fog;                // 적일 때만 있다
    private Vector3 startPosition;
    private Vector3 kick;                // 가장 멀리 튕겨 나갔을 때의 위치 차이. 0이면 제자리에서 쓰러진다
    private Vector3 groundPosition;      // 떠오른 높이를 뺀 바닥 위치. 안개 판정에 쓴다
    private float elapsed;
    private bool started;
    private bool finished;

    private float TravelTime => kick != Vector3.zero ? settings.travelTime : 0f;
    private float PlayTime => sequence != null ? sequence.Duration : 0f;

    // 연출이 끝나면 0. 시체는 그 뒤에도 남는다
    public float TimeLeft => finished ? 0f : Mathf.Max(0f, Mathf.Max(TravelTime, PlayTime) - elapsed);

    public static UnitDeathGhost Spawn(SpriteRenderer source, Transform unit, Color color, UnitDeathMotion.Settings settings, UnitDeathSequence sequence, PlayerController map, FogOfWar fog)
    {
        var ghostObject = new GameObject(unit.name + " (Corpse)");
        ghostObject.layer = source.gameObject.layer;

        // new GameObject는 활성 씬에 만들어지므로 유닛이 있던 씬으로 옮긴다
        var sourceScene = source.gameObject.scene;
        if (sourceScene.IsValid() && sourceScene.isLoaded && ghostObject.scene != sourceScene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ghostObject, sourceScene);

        bool hasFrames = sequence != null && sequence.FrameCount > 0;

        SpriteRenderer body = ghostObject.AddComponent<SpriteRenderer>();
        body.sprite = hasFrames ? sequence.FrameAt(0f) : source.sprite;
        body.flipX = source.flipX;
        body.flipY = source.flipY;
        body.sharedMaterial = source.sharedMaterial;
        body.color = color;
        body.sortingLayerID = source.sortingLayerID;
        body.sortingOrder = source.sortingOrder;
        body.spriteSortPoint = source.spriteSortPoint;
        body.maskInteraction = source.maskInteraction;

        var ghost = ghostObject.AddComponent<UnitDeathGhost>();
        ghost.body = body;
        ghost.sequence = hasFrames ? sequence : null;
        ghost.settings = settings;
        ghost.map = map;
        ghost.fog = fog;

        // 그림 쪽(Visual)은 반동·깡총·찌그러짐으로 잠깐 움직인 값일 수 있어 유닛 본체의 위치·회전·크기로 놓는다
        ghost.startPosition = unit.position;
        ghost.groundPosition = unit.position;
        ghostObject.transform.SetPositionAndRotation(unit.position, unit.rotation);
        // 그림(Visual)을 키운 유닛(슬라임 보스, 드래곤 보스 등)은 그 배율도 곱한다. 찌그러짐 중인 크기가 아니라 원래 크기를 쓴다
        Vector3 visualScale = Vector3.one;
        if (source.transform != unit)
            visualScale = unit.TryGetComponent(out UnitSquash squash) && squash.Visual == source.transform
                ? squash.VisualRestScale : source.transform.localScale;
        ghostObject.transform.localScale = Vector3.Scale(unit.lossyScale, visualScale);

        // 안개 속 적의 위치가 첫 프레임에 드러나지 않게 바로 정한다
        ghost.ApplyFog();
        return ghost;
    }

    // 쓰러뜨린 공격의 방향을 받는다. 움직이기 시작한 뒤에 온 값은 쓰지 않는다
    public void SetKick(Vector3 away)
    {
        away.z = 0f;
        if (started || away == Vector3.zero)
            return;

        // 프레임은 왼쪽으로 쓰러지게 그려 두었으므로, 오른쪽으로 밀리면 뒤집는다. 위아래로만 밀리면 그대로 등 뒤로 쓰러진다
        if (away.x != 0f && sequence != null)
            body.flipX = away.x > 0f;

        kick = StopAtWall(TileKick(away));
    }

    private Vector3 TileKick(Vector3 away)
    {
        if (map == null || map.MovementGrid == null)
            return Vector3.zero;

        // 칸의 가로·세로 크기를 Grid에서 읽어서 "칸 단위 방향 × 거리"를 월드 단위로 바꾼다. 칸이 정사각형이 아니어도 맞다
        Grid grid = map.MovementGrid;
        Vector3 tile = grid.CellToWorld(new Vector3Int(1, 1, 0)) - grid.CellToWorld(Vector3Int.zero);
        Vector2 inTiles = new Vector2(away.x / tile.x, away.y / tile.y).normalized * settings.distanceTiles;
        return new Vector3(inTiles.x * tile.x, inTiles.y * tile.y, 0f);
    }

    // 벽 속이나 바닥이 없는 칸으로 날아가지 않도록 그 앞에서 멈춘다
    private Vector3 StopAtWall(Vector3 offset)
    {
        if (offset == Vector3.zero)
            return offset;

        Grid grid = map.MovementGrid;
        for (int i = 1; i <= KickSamples; i++)
        {
            Vector3Int cell = grid.WorldToCell(startPosition + offset * i / KickSamples);
            if (!map.IsFloorTile(cell) || map.IsWallTile(cell))
                return offset * (i - 1) / KickSamples;
        }

        return offset;
    }

    private void Update()
    {
        // GameOverScreen의 대기와 같은 시간 기준. timeScale이 0이어도 연출이 끝난다
        Step(Time.unscaledDeltaTime);
    }

    private void Step(float deltaTime)
    {
        // 다 쓰러진 시체는 안개만 확인한다. 프레임과 위치는 다시 쓰지 않는다
        if (finished)
        {
            ApplyFog();
            return;
        }

        started = true;
        elapsed += deltaTime;

        float travel = TravelTime;
        float t = travel > 0f ? Mathf.Clamp01(elapsed / travel) : 1f;

        // 처음엔 빠르게 튕겨 나가다 느려지고, 그동안 낮은 포물선을 그린다
        Vector3 ground = kick * (1f - (1f - t) * (1f - t));
        float height = travel > 0f ? settings.hopHeight * 4f * t * (1f - t) : 0f;
        transform.position = startPosition + Snap(ground + Vector3.up * height);
        groundPosition = startPosition + ground;

        if (sequence != null)
            body.sprite = sequence.FrameAt(elapsed);

        ApplyFog();

        if (elapsed >= Mathf.Max(travel, PlayTime))
            Finish();
    }

    // 바닥에 눕는다: 살아 있는 유닛과 벽 아래로 내려간다. 움직일 일이 없으므로 안개를 볼 필요가 없으면 갱신도 끈다
    private void Finish()
    {
        finished = true;
        body.sortingLayerName = settings.corpseSortingLayer;
        body.sortingOrder = settings.corpseSortingOrder;

        if (fog == null)
            enabled = false;
    }

    private void ApplyFog()
    {
        bool visible = true;

        if (fog != null && fog.isActiveAndEnabled && !fog.DebugRevealAll && map != null && map.MovementGrid != null)
            visible = fog.IsCellVisible(map.MovementGrid.WorldToCell(groundPosition));

        if (body.enabled != visible)
            body.enabled = visible;
    }

    // 픽셀 단위로 맞춰서 흐릿하게 보이지 않게 한다
    private static Vector3 Snap(Vector3 offset)
    {
        return new Vector3(
            Mathf.Round(offset.x * PixelsPerUnit) / PixelsPerUnit,
            Mathf.Round(offset.y * PixelsPerUnit) / PixelsPerUnit,
            0f
        );
    }
}
