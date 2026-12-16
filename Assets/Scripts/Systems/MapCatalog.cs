using System;
using UnityEngine;

// 씬 이름 → 화면에 보여 줄 맵 이름·아이콘·바닥 재질·배경 음악.
// 맵 이름 표시(MapNameDisplay)·저장 슬롯(SaveSlotView)·발소리(GameSfx)·배경 음악(BackgroundMusic)이 같이 쓴다.
// 맵 정보는 여기 한 곳에서 바꾼다. 목록에 없는 씬은 씬 이름을 그대로 보여 주고, 아이콘·음악은 비우고, 발소리는 돌바닥으로 낸다.
// 발소리는 먼저 플레이어가 밟은 바닥 타일 그림(Tile Sheet Grounds)으로 정하고, 거기 없는 타일이면 씬의 ground를 쓴다.
[CreateAssetMenu(menuName = "AbyssRPG/Map Catalog", fileName = "MapCatalog")]
public sealed class MapCatalog : ScriptableObject
{
    // 새 재질은 맨 뒤에 추가한다 (에셋에는 번호로 저장된다)
    public enum Ground { Stone, Grass, Ice, Sand }

    public enum SheetHalf { Top, Bottom }

    // 타일 시트 한 장의 위쪽/아래쪽 절반이 어떤 바닥인지.
    // 예: Tiles(32x32_Slice) 위 = 초록 숲(Grass), 아래 = 보라 동굴(Stone) / Tiles_Desert_Ice 위 = 사막(Sand), 아래 = 얼음(Ice)
    [Serializable]
    public struct TileSheetGround
    {
        [Tooltip("바닥 타일 그림이 들어 있는 시트 이미지")]
        public Texture2D sheet;
        [Tooltip("시트의 위쪽 절반인지 아래쪽 절반인지")]
        public SheetHalf half;
        [Tooltip("이 부분의 타일을 밟을 때 낼 발소리 재질")]
        public Ground ground;
    }

    [Serializable]
    public struct Entry
    {
        [Tooltip("Build Settings에 있는 씬 이름 (예: SlimeForest)")]
        public string sceneName;
        [Tooltip("화면에 보여 줄 이름 (예: Slime Forest)")]
        public string displayName;
        [Tooltip("저장 슬롯에 보여 줄 작은 그림")]
        public Sprite icon;
        [Tooltip("타일로 정할 수 없을 때 쓰는 이 씬의 바닥 재질 (돌바닥 / 풀밭 / 얼음 / 모래)")]
        public Ground ground;
        [Tooltip("이 씬의 배경 음악 (비우면 음악 없이 조용히). 다음 씬이 같은 음악이면 끊기지 않고 이어진다")]
        public AudioClip music;
    }

    [SerializeField] private Entry[] entries = Array.Empty<Entry>();

    [Header("Footsteps by floor tile")]
    [SerializeField] private TileSheetGround[] tileSheetGrounds = Array.Empty<TileSheetGround>();

    // 바닥 타일 그림으로 발소리 재질을 찾는다. 목록에 없는 그림이면 false
    public bool TryGetTileGround(Sprite tileSprite, out Ground ground)
    {
        ground = Ground.Stone;
        if (tileSprite == null) return false;

        Texture2D texture = tileSprite.texture;
        bool topHalf = tileSprite.rect.center.y >= texture.height * 0.5f;   // 스프라이트 좌표는 아래가 0
        foreach (TileSheetGround rule in tileSheetGrounds)
        {
            if (rule.sheet != texture) continue;
            if ((rule.half == SheetHalf.Top) != topHalf) continue;
            ground = rule.ground;
            return true;
        }
        return false;
    }

    public string GetDisplayName(string sceneName)
    {
        return TryGet(sceneName, out Entry entry) && !string.IsNullOrEmpty(entry.displayName)
            ? entry.displayName
            : sceneName;
    }

    public Sprite GetIcon(string sceneName)
    {
        return TryGet(sceneName, out Entry entry) ? entry.icon : null;
    }

    public Ground GetGround(string sceneName)
    {
        return TryGet(sceneName, out Entry entry) ? entry.ground : Ground.Stone;
    }

    public AudioClip GetMusic(string sceneName)
    {
        return TryGet(sceneName, out Entry entry) ? entry.music : null;
    }

    private bool TryGet(string sceneName, out Entry found)
    {
        foreach (Entry entry in entries)
        {
            if (entry.sceneName == sceneName)
            {
                found = entry;
                return true;
            }
        }

        found = default;
        return false;
    }
}
