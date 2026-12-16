using System;
using UnityEngine;

// 마을 던전 포탈의 층 선택 창(DungeonFloorSelect)에 보여 줄 층 목록과 창 모양.
// 포탈은 실행 중에 붙는 컴포넌트라 Inspector 칸이 없어서, 설정은 Resources/DungeonFloorSelect 에셋에 둔다.
// 목록 순서 = 창에 보이는 순서. 맨 위가 지하 1층(가장 쉬운 던전)이고 아래로 갈수록 깊어진다.
[CreateAssetMenu(menuName = "AbyssRPG/World/Dungeon Floor Select", fileName = "DungeonFloorSelect")]
public sealed class DungeonFloorSelectSettings : ScriptableObject
{
    public const string ResourcePath = "DungeonFloorSelect";

    [Serializable]
    public sealed class Floor
    {
        [Tooltip("층 번호 표시 (영어 원문, 번역 표에서 바뀐다). 예: [B1]")]
        public string label = "[B1]";
        [Tooltip("층 이름 (영어 원문, 번역 표에서 바뀐다)")]
        public string title = "Goblin Den";
        [Tooltip("들어갈 씬 이름. Build Settings의 씬 목록에 있어야 한다")]
        public string scene = "DungeonFloor01_Goblins";
        [Tooltip("이 층이 열리려면 '완료(보상까지 받음)'해야 하는 퀘스트. 보통 바로 위층의 보스 퀘스트. 비우면 처음부터 열림")]
        public QuestData requiredQuest;
        [Tooltip("이 층의 보스 퀘스트. 완료하면 배너에 CLEAR가 보인다")]
        public QuestData clearQuest;
        [Tooltip("배너 오른쪽에 크게 보일 그림 (보통 이 층 보스)")]
        public Sprite art;
        [Tooltip("그림에서 얼굴이 있는 높이 (그림 맨 위 0 ~ 맨 아래 1). 이 높이가 배너 안에 보이도록 그림을 올리거나 내린다")]
        [Range(0f, 1f)] public float artFace = 0.3f;
        [Tooltip("배너 높이 대비 그림의 크기")]
        [Min(0.1f)] public float artSizeMultiplier = 1.75f;
        [Tooltip("배너 그림의 좌우 위치 보정")]
        public float artOffsetX;
        [Tooltip("추천 레벨. 보스 그림 오른쪽 위에 'LV. 5'처럼 보인다. 0이면 표시하지 않는다")]
        [Min(0)] public int recommendedLevel = 5;
        [Tooltip("배너 바탕색")]
        public Color color = new Color(0.25f, 0.18f, 0.12f, 1f);
    }

    public Floor[] floors = Array.Empty<Floor>();

    [Header("창 크기 (1600x900 기준 픽셀)")]
    public float windowWidth = 540f;
    public float bannerHeight = 120f;
    public float bannerSpacing = 10f;
    [Tooltip("스크롤 없이 한 번에 보이는 배너 수. 층이 이보다 많으면 스크롤로 내린다")]
    public int visibleBanners = 3;

    [Header("틀 그림 (인벤토리·핫바와 같은 것). 비우면 단색")]
    [Tooltip("창 전체 틀. 인벤토리 창의 Type2(288x224_Slice) Panel")]
    public Sprite windowFrame;
    [Tooltip("층 배너·닫기 버튼 틀. Buttons/Type3 SquareButton_0")]
    public Sprite bannerFrame;
    [Tooltip("마우스를 올렸을 때. SquareButton_1")]
    public Sprite bannerHoverFrame;
    [Tooltip("눌렀을 때. SquareButton_2")]
    public Sprite bannerPressedFrame;
    [Tooltip("틀 그림 배율 (Image의 Pixels Per Unit Multiplier). 0.5면 도트가 두 배로 보인다. HUD와 같은 0.5")]
    public float framePixelMultiplier = 0.5f;

    [Header("색")]
    public Color frameColor = new Color(0.32f, 0.36f, 0.6f, 1f);
    public Color frameHoverColor = new Color(0.92f, 0.81f, 0.7f, 1f);
    public Color windowColor = new Color(0.086f, 0.078f, 0.176f, 0.98f);
    public Color labelColor = new Color(0.92f, 0.81f, 0.7f, 1f);
    public Color clearColor = new Color(1f, 0.86f, 0.5f, 1f);
    public Color enterColor = new Color(0.6f, 1f, 0.7f, 1f);
    public Color lockedColor = new Color(0.6f, 0.6f, 0.72f, 1f);

    private static DungeonFloorSelectSettings current;

    public static DungeonFloorSelectSettings Current
    {
        get
        {
            if (current == null) current = Resources.Load<DungeonFloorSelectSettings>(ResourcePath);
            return current;
        }
    }
}
