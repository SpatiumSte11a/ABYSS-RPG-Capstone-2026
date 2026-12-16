using System.Collections.Generic;
using UnityEngine;

// 슬라임 군주가 지나간 자리에 남는 점액. 맵마다 하나 (처음 점액을 남길 때 만든다), 씬이 바뀌면 같이 사라진다.
//  - 남은 라운드는 적 턴이 모두 끝날 때(RoundCompleted) 1씩 준다. 같은 칸에 다시 남기면 라운드만 새로 채운다
//  - 플레이어만 영향을 받는다 (슬라임은 면역. 적에게는 회피율이 없고 이동도 느려지지 않는다)
//    · 점액 위에 서 있는 동안 회피율이 줄어든다 (턴 제한 없음, 벗어나면 바로 돌아온다) → SkillCombatEffects.RollDirectHitDodge
//    · 전투 중 점액 칸에서 걸어 나가려면 한 턴 더 걸린다 (처음 시도는 발이 붙어 턴만 쓴다) → PlayerController
//    · 점액 칸을 드나드는 걸음은 그림이 느리게 움직인다
// 그림: 칸마다 32x32 도트를 코드로 그린다. 칸을 거의 채우고, 옆(8방향) 칸에도 점액이 있으면 그쪽 가장자리를 끊김 없이 잇는다.
// 가장자리의 울퉁불퉁함은 월드 좌표로 정해서 이웃 칸과 테두리가 맞물린다.
public sealed class SlimePuddles : MonoBehaviour
{
    private sealed class Tile
    {
        public int remaining;
        public SpriteRenderer view;
    }

    public static SlimePuddles Active { get; private set; }

    private readonly Dictionary<Vector3Int, Tile> tiles = new();
    private const int Pixels = 32;
    // 두께감: 테두리 > 윗가장자리 밝은 띠 > 몸통 > 아랫가장자리 어두운 띠, 아래로 그림자
    private static readonly Color32 Rim = new Color32(74, 76, 113, 252);
    private static readonly Color32 Gloss = new Color32(110, 112, 162, 250);
    private static readonly Color32 Body = new Color32(26, 23, 52, 248);
    private static readonly Color32 Deep = new Color32(12, 10, 28, 250);
    private static readonly Color32 Murk = new Color32(40, 34, 72, 248);
    private static readonly Color32 Drop = new Color32(8, 6, 18, 110);
    private static readonly Color32 Shine = new Color32(235, 206, 179, 225);
    private int rounds = 5;
    private float dodgePenalty = 20f;
    private Grid grid;
    private TurnManager turns;

    // 발이 붙은 칸 / 이미 한 턴을 써서 빠져나갈 수 있는 칸
    private Vector3Int? heldCell;
    private Vector3Int? releasedCell;

    public int Count => tiles.Count;
    public float DodgePenaltyPercent => dodgePenalty;

    public static SlimePuddles Ensure(Grid grid)
    {
        if (Active == null)
        {
            var go = new GameObject("Slime Puddles");
            Active = go.AddComponent<SlimePuddles>();
        }
        if (grid != null) Active.grid = grid;
        return Active;
    }

    public void Configure(int puddleRounds, float penaltyPercent)
    {
        rounds = Mathf.Max(1, puddleRounds);
        dodgePenalty = Mathf.Clamp(penaltyPercent, 0f, 100f);
    }

    private void OnEnable()
    {
        if (Active == null) Active = this;
    }

    private void OnDisable()
    {
        if (Active == this) Active = null;
    }

    private void Start()
    {
        turns = TurnManager.Instance;
        if (turns != null) turns.RoundCompleted += EndRound;
    }

    private void OnDestroy()
    {
        if (turns != null) turns.RoundCompleted -= EndRound;
        foreach (Tile tile in tiles.Values) DestroyView(tile);
        tiles.Clear();
    }

    public static bool Has(Vector3Int cell) => Active != null && Active.tiles.ContainsKey(cell);

    // 칸에 점액을 남긴다 (이미 있으면 남은 라운드만 다시 채운다)
    public void Add(Vector3Int cell)
    {
        if (tiles.TryGetValue(cell, out Tile tile))
        {
            tile.remaining = rounds;
            return;
        }
        tiles.Add(cell, new Tile { remaining = rounds });
        RedrawAround(cell);
    }

    private void EndRound()
    {
        var removed = new List<Vector3Int>();
        foreach (Vector3Int cell in new List<Vector3Int>(tiles.Keys))
        {
            Tile tile = tiles[cell];
            if (--tile.remaining > 0) continue;
            DestroyView(tile);
            tiles.Remove(cell);
            removed.Add(cell);
        }
        foreach (Vector3Int cell in removed) RedrawAround(cell);
    }

    // ---- 그림 ----

    private void RedrawAround(Vector3Int cell)
    {
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                Vector3Int at = cell + new Vector3Int(x, y, 0);
                if (tiles.TryGetValue(at, out Tile tile)) Draw(at, tile);
            }
    }

    private static void DestroyView(Tile tile)
    {
        if (tile.view == null) return;
        Sprite sprite = tile.view.sprite;
        Destroy(tile.view.gameObject);
        if (sprite != null)
        {
            Destroy(sprite.texture);
            Destroy(sprite);
        }
        tile.view = null;
    }

    private void Draw(Vector3Int cell, Tile tile)
    {
        if (grid == null || !Application.isPlaying) return;
        if (tile.view == null)
        {
            var go = new GameObject("Slime Puddle");
            go.transform.SetParent(transform, false);
            Vector3 position = grid.GetCellCenterWorld(cell);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            tile.view = go.AddComponent<SpriteRenderer>();
            // 바닥(Ground 0) 바로 위, 꽃·수풀 같은 바닥 장식(Ground 2)과 시체(Ground 10)보다 아래
            tile.view.sortingLayerName = "Ground";
            tile.view.sortingOrder = 1;
        }
        else if (tile.view.sprite != null)
        {
            Destroy(tile.view.sprite.texture);
            Destroy(tile.view.sprite);
        }

        var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Slime Puddle " + cell
        };
        texture.SetPixels32(Paint(cell));
        texture.Apply(false, true);
        float cellPixels = Pixels / Mathf.Max(0.01f, grid.cellSize.x);
        tile.view.sprite = Sprite.Create(texture, new Rect(0, 0, Pixels, Pixels), new Vector2(0.5f, 0.5f), cellPixels);
    }

    // 이 칸의 32x32 점액 그림. 이웃에 점액이 있는 쪽은 가장자리까지 채워 이어 붙인다
    private Color32[] Paint(Vector3Int cell)
    {
        bool n = Has(cell + Vector3Int.up), e = Has(cell + Vector3Int.right);
        bool s = Has(cell + Vector3Int.down), w = Has(cell + Vector3Int.left);
        bool ne = Has(cell + new Vector3Int(1, 1, 0)), nw = Has(cell + new Vector3Int(-1, 1, 0));
        bool se = Has(cell + new Vector3Int(1, -1, 0)), sw = Has(cell + new Vector3Int(-1, -1, 0));

        var inside = new bool[Pixels, Pixels];
        int ox = cell.x * Pixels, oy = cell.y * Pixels;
        for (int y = 0; y < Pixels; y++)
            for (int x = 0; x < Pixels; x++)
            {
                // 가장자리 들어감(1~4픽셀). 같은 세계 좌표의 줄은 이웃 칸과 같은 값이 나온다
                int left = w ? -1 : Inset(ox, oy + y, 11);
                int right = e ? Pixels : Pixels - 1 - Inset(ox + Pixels, oy + y, 11);
                int bottom = s ? -1 : Inset(oy, ox + x, 23);
                int top = n ? Pixels : Pixels - 1 - Inset(oy + Pixels, ox + x, 23);
                bool on = x > left && x < right && y > bottom && y < top;

                // 둥근 바깥 모서리 (양쪽 다 끊긴 모서리)
                const int r = 9;
                if (on && !n && !e && x > right - r && y > top - r) on = Within(x, y, right - r, top - r, r);
                if (on && !n && !w && x < left + r && y > top - r) on = Within(x, y, left + r, top - r, r);
                if (on && !s && !e && x > right - r && y < bottom + r) on = Within(x, y, right - r, bottom + r, r);
                if (on && !s && !w && x < left + r && y < bottom + r) on = Within(x, y, left + r, bottom + r, r);

                // 안쪽 모서리: 양옆은 이어졌는데 대각선이 비면 모서리를 둥글게 파낸다
                const int notch = 5;
                if (on && n && e && !ne && Within(x, y, Pixels, Pixels, notch)) on = false;
                if (on && n && w && !nw && Within(x, y, -1, Pixels, notch)) on = false;
                if (on && s && e && !se && Within(x, y, Pixels, -1, notch)) on = false;
                if (on && s && w && !sw && Within(x, y, -1, -1, notch)) on = false;

                inside[x, y] = on;
            }

        var pixels = new Color32[Pixels * Pixels];
        uint seed = Hash(cell.x, cell.y, 7);
        for (int y = 0; y < Pixels; y++)
            for (int x = 0; x < Pixels; x++)
            {
                if (!inside[x, y])
                {
                    // 바로 위 1~2픽셀이 점액이면 바닥에 그림자
                    if ((y + 1 < Pixels && inside[x, y + 1]) || (y + 2 < Pixels && inside[x, y + 2]))
                        pixels[y * Pixels + x] = Drop;
                    continue;
                }
                bool edge = Outside(inside, x + 1, y, e) || Outside(inside, x - 1, y, w) ||
                            Outside(inside, x, y + 1, n) || Outside(inside, x, y - 1, s);
                Color32 color;
                if (edge) color = Rim;
                else if (Outside(inside, x, y + 1, n) || Outside(inside, x, y + 2, n)) color = Gloss;
                else if (Outside(inside, x, y - 2, s) || Outside(inside, x, y - 3, s)) color = Deep;
                else color = (Hash(ox + x, oy + y, 31) % 23) == 0 ? Murk : Body;
                pixels[y * Pixels + x] = color;
            }

        // 반짝이는 점 한 줄과 거품 하나 (칸마다 자리가 다르다)
        int gx = 8 + (int)(seed % 12), gy = 12 + (int)(seed / 13 % 10);
        Dot(pixels, inside, gx, gy, Shine); Dot(pixels, inside, gx + 1, gy, Shine); Dot(pixels, inside, gx - 1, gy - 1, Shine);
        int bx = 6 + (int)(seed / 7 % 20), by = 5 + (int)(seed / 11 % 20);
        if (InsideAll(inside, bx, by, 1))
        {
            Dot(pixels, inside, bx, by + 1, Rim); Dot(pixels, inside, bx, by - 1, Rim);
            Dot(pixels, inside, bx + 1, by, Rim); Dot(pixels, inside, bx - 1, by, Rim);
        }
        return pixels;
    }

    // 칸 밖 픽셀은 그쪽이 이어진 칸이면 점액으로 본다
    private static bool Outside(bool[,] inside, int x, int y, bool connected)
    {
        if (x < 0 || y < 0 || x >= Pixels || y >= Pixels) return !connected;
        return !inside[x, y];
    }

    private static bool InsideAll(bool[,] inside, int cx, int cy, int radius)
    {
        for (int y = cy - radius - 1; y <= cy + radius + 1; y++)
            for (int x = cx - radius - 1; x <= cx + radius + 1; x++)
                if (x < 0 || y < 0 || x >= Pixels || y >= Pixels || !inside[x, y]) return false;
        return true;
    }

    private static void Dot(Color32[] pixels, bool[,] inside, int x, int y, Color32 color)
    {
        if (x < 0 || y < 0 || x >= Pixels || y >= Pixels || !inside[x, y]) return;
        pixels[y * Pixels + x] = color;
    }

    private static bool Within(int x, int y, float cx, float cy, float radius)
    {
        float dx = x + 0.5f - (cx + 0.5f), dy = y + 0.5f - (cy + 0.5f);
        return dx * dx + dy * dy <= radius * radius;
    }

    // 세계 좌표의 한 줄(line) 위 위치(along)에서 가장자리가 들어간 정도 1~4. 4픽셀마다 값을 정하고 그 사이를 잇는다
    private static int Inset(int line, int along, uint salt)
    {
        int step = Mathf.FloorToInt(along / 4f);
        float t = (along - step * 4) / 4f;
        float a = Hash(line, step, salt) % 1000 / 1000f;
        float b = Hash(line, step + 1, salt) % 1000 / 1000f;
        return 1 + Mathf.RoundToInt(Mathf.Lerp(a, b, t * t * (3f - 2f * t)) * 3f);
    }

    private static uint Hash(int x, int y, uint salt)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + salt * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    // ---- 플레이어 효과 ----

    // 적의 직접 공격에 대한 회피율 감소(%). 플레이어가 점액 위에 서 있을 때만
    public static float DodgePenalty(Component unit)
    {
        if (Active == null || unit == null || !unit.TryGetComponent(out PlayerController player)) return 0f;
        return Has(player.CurrentCell) ? Active.dodgePenalty : 0f;
    }

    // 점액 칸을 드나드는 걸음이면 그림 이동 시간을 늘릴 배율
    public static float StepDurationScale(Vector3Int from, Vector3Int to) => Has(from) || Has(to) ? 2f : 1f;

    // 전투 중 점액 칸에서 걸어 나가려 할 때: 처음 시도면 true(발이 붙어 이번 턴은 못 움직임),
    // 이미 한 턴을 썼으면 false(이번에는 움직인다). 다른 점액 칸에 들어서면 다시 한 턴이 든다.
    public static bool TryHoldPlayer(PlayerController player)
    {
        if (Active == null || player == null) return false;
        Vector3Int cell = player.CurrentCell;
        bool inCombat = TurnManager.Instance != null && TurnManager.Instance.IsInCombat;
        if (!inCombat || !Has(cell))
        {
            Active.heldCell = null;
            Active.releasedCell = null;
            return false;
        }
        if (Active.releasedCell == cell) return false;
        if (Active.heldCell == cell)
        {
            Active.heldCell = null;
            Active.releasedCell = cell;
            return false;
        }
        Active.heldCell = cell;
        Active.releasedCell = null;
        return true;
    }
}
