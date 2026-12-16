using UnityEngine;

namespace Abyss
{
    // 언어·글꼴 설정 한 곳 (Assets/Resources/LocalizationSettings.asset).
    // 게임 시작 전에 UITextLocalizer가 이 에셋 하나만 Resources에서 읽고, 나머지는 여기 연결된 참조를 쓴다.
    //  - Korean Tables: "영어<TAB>한국어" 한 줄씩 적은 텍스트 파일 (Assets/Localization/Korean)
    //  - UI Font: 모든 UI 글자에 쓸 글꼴. 한글이 들어 있어야 한다 (Galmuri11)
    [CreateAssetMenu(menuName = "AbyssRPG/Localization Settings", fileName = "LocalizationSettings")]
    public sealed class LocalizationSettings : ScriptableObject
    {
        public const string ResourcePath = "LocalizationSettings";

        [Tooltip("한국어 번역표. 여러 파일로 나눠도 된다 (위 파일이 먼저 적용된다)")]
        public TextAsset[] koreanTables = new TextAsset[0];
        [Tooltip("러시아어 번역표 (Assets/Localization/Russian). 형식은 한국어 표와 같다")]
        public TextAsset[] russianTables = new TextAsset[0];

        [Header("Font")]
        [Tooltip("실행 중 모든 UI Text에 적용할 글꼴. 비우면 원래 글꼴을 그대로 쓴다")]
        public Font uiFont;
        [Tooltip("새 글꼴이 원래 글꼴보다 크거나 작게 보일 때 글자 크기에 곱한다")]
        [Range(0.6f, 1.4f)] public float fontSizeScale = 1f;
        [Tooltip("줄 간격에 곱한다 (한글이 위아래로 붙어 보이면 키운다)")]
        [Range(0.8f, 1.6f)] public float lineSpacingScale = 1f;

        [Header("Fit (Korean / Russian)")]
        [Tooltip("번역한 글이 글자 상자보다 길면 글자 크기를 줄여서 상자 안에 맞춘다. 영어일 때는 원래 크기 그대로다")]
        public bool shrinkToFit = true;
        [Tooltip("줄일 수 있는 한계 (원래 글자 크기에 곱한다). 이보다 작아져야 하면 번역을 짧게 고친다")]
        [Range(0.5f, 1f)] public float minFontScale = 0.7f;
        [Tooltip("이보다 작게는 줄이지 않는다 (픽셀 글꼴이 읽히지 않는 크기)")]
        [Min(1)] public int minFontSize = 9;

        [Header("Runtime")]
        [Tooltip("새로 생긴 UI 글자를 찾는 간격 (초)")]
        [Min(0.05f)] public float scanInterval = 0.2f;
    }
}
