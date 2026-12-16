using System;
using UnityEngine;

namespace Abyss.UI
{
    // 엔딩 크레딧에 들어갈 글 (Resources/EndingCredits.asset). 이름과 감사 문구는 여기서 채운다.
    // 글은 영어 원문으로 쓰고 번역 표(ko_ui / ru_ui)에서 바꾼다. 사람 이름은 번역 표에 없으면 그대로 보인다.
    [CreateAssetMenu(menuName = "Abyss/UI/Ending Credits", fileName = "EndingCredits")]
    public sealed class EndingCreditsSettings : ScriptableObject
    {
        public const string ResourcePath = "EndingCredits";

        [Serializable]
        public sealed class Section
        {
            [Tooltip("구역 제목. 예: DEVELOPMENT")]
            public string heading = "DEVELOPMENT";
            [Tooltip("이 구역에 한 줄씩 나올 이름")]
            public string[] names = Array.Empty<string>();
        }

        [Header("1. 승리 화면")]
        public string winTitle = "WIN";
        [TextArea(2, 5)] public string winMessage = "Thank you for playing!";

        [Header("2. 크레딧 (위로 올라간다)")]
        public string gameTitle = "ABYSS";
        public Section[] sections = Array.Empty<Section>();

        [Header("3. 감사 인사")]
        [TextArea(2, 6)] public string thanksMessage = "Thank you to everyone who helped make this game.";

        [Header("4. 플레이 기록 화면 맨 아래 (Steam, Discord 등)")]
        public string[] footerLines = Array.Empty<string>();

        [Header("Speed")]
        [Tooltip("크레딧이 올라가는 속도 (화면 픽셀/초, 기준 해상도 1600x900)")]
        [Min(1f)] public float creditsScrollSpeed = 70f;
        [Tooltip("플레이 기록이 올라가는 속도")]
        [Min(1f)] public float logScrollSpeed = 60f;
        [Tooltip("아무 키나 누르고 있을 때 빨라지는 배율 (플레이 기록 화면)")]
        [Min(1f)] public float speedUpMultiplier = 4f;

        public static EndingCreditsSettings Current
        {
            get
            {
                if (cached == null) cached = Resources.Load<EndingCreditsSettings>(ResourcePath);
                if (cached == null) cached = CreateInstance<EndingCreditsSettings>();
                return cached;
            }
        }
        private static EndingCreditsSettings cached;
    }
}
