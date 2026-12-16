using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 설정 창의 언어 줄. 누를 때마다 English → 한국어 → Русский 순서로 바뀌고, 열린 화면의 글자가 바로 바뀐다.
    // 메인 메뉴 설정 창과 게임 중 일시정지 설정 창(AbyssHUD)에 하나씩 있다.
    public sealed class LanguageSelector : MonoBehaviour
    {
        [SerializeField] private Button button;
        [Tooltip("지금 언어 이름을 보여 줄 글자 (LocalizationIgnore가 붙어 있어야 번역되지 않는다)")]
        [SerializeField] private Text valueText;

        private void Awake()
        {
            button.onClick.AddListener(Next);
        }

        private void OnEnable()
        {
            Localization.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            Localization.Changed -= Refresh;
        }

        // English → 한국어 → Русский → English 순서로 돈다 (GameLanguage에 적힌 순서)
        private void Next()
        {
            int count = System.Enum.GetValues(typeof(GameLanguage)).Length;
            var next = (GameLanguage)(((int)Localization.Language + 1) % count);
            Localization.SetLanguage(next);
            GameSfx.PlayUi(SfxId.UiConfirm);
        }

        private void Refresh()
        {
            valueText.text = "<  " + DisplayName(Localization.Language) + "  >";
        }

        // 언어 이름은 그 언어로 쓴다 (모르는 언어를 골라도 돌아갈 수 있게)
        private static string DisplayName(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.Korean: return "한국어";
                case GameLanguage.Russian: return "РУССКИЙ";
                default: return "ENGLISH";
            }
        }
    }
}
