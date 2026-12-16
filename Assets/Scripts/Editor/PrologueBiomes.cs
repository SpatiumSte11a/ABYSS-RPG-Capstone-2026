using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// 프롤로그 맵·스토리 그림을 만들 때 쓰는 타일 정보 (에디터 전용).
// 두 타일시트에 같은 배치의 색 묶음이 4개 있다: 초록(숲) / 보라(광산) / 갈색(사막) / 파랑(얼음).
// 좌표는 PNG 그림의 왼쪽 위 기준 픽셀 위치(32칸 단위)이고, 같은 칸을 가리키는 기존 Tile 에셋을 찾아 쓴다.
public static class AbyssTileSheet
{
    public const string SheetA = "Assets/Art/AbyssDungeon/Tilesets/Tiles(32x32_Slice).png";   // 초록 위, 보라 아래
    public const string SheetB = "Assets/Art/AbyssDungeon/Tilesets/Tiles_Desert_Ice.png";     // 갈색 위, 파랑 아래

    private static Dictionary<string, Tile> tiles;

    public static Tile Get(string sheet, Vector2Int pixel)
    {
        if (tiles == null) Load();
        tiles.TryGetValue(Key(sheet, pixel.x, pixel.y), out Tile tile);
        if (tile == null) Debug.LogWarning($"No Tile asset for {sheet} at ({pixel.x},{pixel.y}).");
        return tile;
    }

    public static Sprite GetSprite(string sheet, Vector2Int pixel)
    {
        Tile tile = Get(sheet, pixel);
        return tile != null ? tile.sprite : null;
    }

    private static string Key(string sheet, int x, int y) => sheet + ":" + x + ":" + y;

    private static void Load()
    {
        tiles = new Dictionary<string, Tile>();
        foreach (string guid in AssetDatabase.FindAssets("t:Tile", new[] { "Assets/Tilemaps/Tiles" }))
        {
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(AssetDatabase.GUIDToAssetPath(guid));
            if (tile == null || tile.sprite == null) continue;
            Texture2D texture = tile.sprite.texture;
            Rect rect = tile.sprite.rect;
            int imageY = texture.height - (int)rect.y - (int)rect.height;
            string key = Key(AssetDatabase.GetAssetPath(texture), (int)rect.x, imageY);
            if (!tiles.ContainsKey(key)) tiles.Add(key, tile);
        }
    }
}

// 한 지역(색 묶음)에서 쓸 타일 목록
public sealed class PrologueBiome
{
    // 2칸 높이 장식: 아래 칸은 Walls(막힘), 위 칸은 Canopy(플레이어가 뒤로 지나감)
    public struct Tall
    {
        public Vector2Int top;
        public Vector2Int bottom;
        public Tall(int x, int topY, int bottomY) { top = new Vector2Int(x, topY); bottom = new Vector2Int(x, bottomY); }
    }

    // 2칸 높이 건물. x는 왼쪽 칸, topY는 지붕 줄, 너비만큼 오른쪽으로 이어진다
    public struct Building
    {
        public int x;
        public int topY;
        public int width;
        public Building(int x, int topY, int width) { this.x = x; this.topY = topY; this.width = width; }
    }

    public string sheet;
    public Vector2Int[] floor;
    public Vector2Int[] road;
    public Vector2Int[] water;
    public Vector2Int[] waterFace;
    public Tall[] tall;
    public Vector2Int[] small;
    public Vector2Int[] decor;
    public Vector2Int[] props;
    public Vector2Int[] fence;
    public Vector2Int chest;
    public Building[] homeBuildings;
    public Building nookBuilding;
    // 막힌 지역을 2칸 나무로 채울지 (false면 fence 벽돌·나무벽으로 채운다)
    public bool fillWithTall;
    // 광산 레일처럼 큰길 가운데에 겹쳐 그릴 장식 (없으면 길 타일만)
    public Vector2Int? roadOverlay;
    public Color light = Color.white;

    private static Vector2Int[] Row(int y, params int[] xs)
    {
        var cells = new Vector2Int[xs.Length];
        for (int i = 0; i < xs.Length; i++) cells[i] = new Vector2Int(xs[i], y);
        return cells;
    }

    private static Vector2Int[] Floors(int top)
    {
        var cells = new List<Vector2Int>();
        for (int x = 32; x <= 256; x += 32)
        {
            cells.Add(new Vector2Int(x, top));
            cells.Add(new Vector2Int(x, top + 32));
        }
        return cells.ToArray();
    }

    private static Vector2Int[] Join(params Vector2Int[][] parts)
    {
        var cells = new List<Vector2Int>();
        foreach (Vector2Int[] part in parts) cells.AddRange(part);
        return cells.ToArray();
    }

    // 궁수: 사냥꾼 숲 (초록)
    public static PrologueBiome Forest() => new PrologueBiome
    {
        sheet = AbyssTileSheet.SheetA,
        floor = Floors(256),
        road = Row(256, 704, 736),
        water = Row(64, 384, 416, 448),
        waterFace = Row(96, 384, 416, 448),
        tall = new[] { new Tall(384, 224, 256), new Tall(416, 224, 256), new Tall(448, 224, 256), new Tall(480, 224, 256) },
        small = Row(320, 384, 416, 448),
        decor = Join(Row(288, 384, 416, 448, 480), Row(192, 448, 480)),
        props = Join(Row(128, 640, 704, 736, 768), Row(160, 640, 672, 704, 736)),
        fence = Row(256, 800, 832, 864),
        chest = new Vector2Int(672, 192),
        homeBuildings = new[] { new Building(384, 128, 1), new Building(416, 128, 1), new Building(544, 128, 1), new Building(448, 128, 1), new Building(480, 128, 1) },
        nookBuilding = new Building(512, 128, 1),
        fillWithTall = true,
        light = new Color(1f, 1f, 0.95f)
    };

    // 전사: 사암 요새 (갈색)
    public static PrologueBiome Desert() => new PrologueBiome
    {
        sheet = AbyssTileSheet.SheetB,
        floor = Floors(256),
        road = Row(256, 704, 736),
        water = Row(64, 384, 416, 448),
        waterFace = Row(96, 384, 416, 448),
        tall = new[] { new Tall(384, 224, 256), new Tall(416, 224, 256) },
        small = Join(Row(288, 384, 416, 448), Row(320, 384), Row(256, 448)),
        decor = Row(256, 576, 608),
        props = Join(Row(128, 640, 704, 736, 768), Row(160, 640, 672, 704, 736)),
        fence = Row(256, 800, 832, 864),
        chest = new Vector2Int(672, 192),
        homeBuildings = new[] { new Building(384, 128, 1), new Building(416, 128, 1), new Building(448, 128, 2), new Building(608, 128, 1) },
        nookBuilding = new Building(512, 128, 3),
        fillWithTall = false,
        light = new Color(1f, 0.93f, 0.82f)
    };

    // 마법사: 서리 첨탑 (파랑)
    public static PrologueBiome Ice() => new PrologueBiome
    {
        sheet = AbyssTileSheet.SheetB,
        floor = Floors(640),
        road = Row(608, 704, 736),
        water = Row(448, 384, 416, 448),
        waterFace = Row(480, 384, 416, 448),
        tall = new[] { new Tall(384, 608, 640), new Tall(416, 608, 640) },
        small = Row(704, 384, 416, 448),
        decor = Row(672, 384, 416, 448, 480),
        props = Join(Row(480, 640, 704, 736, 768), Row(512, 640, 672, 704, 736)),
        fence = Row(608, 800, 832, 864),
        chest = new Vector2Int(672, 544),
        homeBuildings = new[] { new Building(384, 512, 1), new Building(416, 512, 1), new Building(448, 512, 2) },
        nookBuilding = new Building(512, 512, 3),
        fillWithTall = true,
        light = new Color(0.88f, 0.94f, 1f)
    };

    // 도적: 그림자 광맥 (보라)
    public static PrologueBiome Mine() => new PrologueBiome
    {
        sheet = AbyssTileSheet.SheetA,
        floor = Floors(640),
        road = Row(608, 704, 736),
        water = Row(448, 384, 416, 448),
        waterFace = Row(480, 384, 416, 448),
        tall = new Tall[0],
        small = Join(Row(704, 384, 416, 448), Row(736, 384, 416, 448), Row(768, 384, 416, 448), Row(704, 512, 544, 576), Row(736, 512, 544, 576)),
        decor = Row(640, 576, 608),
        props = Join(Row(480, 640, 704, 736, 768), Row(512, 640, 672, 704, 736)),
        fence = Row(608, 800, 832, 864),
        chest = new Vector2Int(672, 544),
        homeBuildings = new[] { new Building(384, 512, 1), new Building(416, 512, 1), new Building(448, 512, 1), new Building(480, 512, 2), new Building(576, 512, 1) },
        nookBuilding = new Building(544, 512, 1),
        fillWithTall = false,
        roadOverlay = new Vector2Int(768, 736),
        light = new Color(0.86f, 0.82f, 1f)
    };
}
