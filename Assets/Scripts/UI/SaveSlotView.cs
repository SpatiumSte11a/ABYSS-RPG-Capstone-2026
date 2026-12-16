using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 저장 슬롯 버튼 하나의 표시 (맵 아이콘, 맵 이름, 클래스·레벨·골드, 저장 날짜·시간).
    // ESC 메뉴(PauseSettingsMenu)와 메인 메뉴(MainMenuUI)의 슬롯 버튼에 하나씩 붙어 있다.
    // 버튼 클릭·선택은 기존 Button이 그대로 맡고, 이 컴포넌트는 글자와 그림만 바꾼다.
    public class SaveSlotView : MonoBehaviour
    {
        [SerializeField] private MapCatalog mapCatalog;

        [Header("Parts")]
        [SerializeField] private Image icon;
        [SerializeField] private Text slotLabel;
        [SerializeField] private Text mapName;
        [SerializeField] private Text info;
        [SerializeField] private Text date;
        [SerializeField] private Text time;

        // 덮어쓰기 확인 창 같은 곳에 한 줄로 보여 줄 설명
        public string Description { get; private set; } = "EMPTY";

        // 디스크의 슬롯 파일을 읽어 표시한다. 불러올 수 있는 저장이면 true
        public bool Refresh(int slot, PlayerSaveCatalog saveCatalog)
        {
            slotLabel.text = "SLOT " + (slot + 1);

            if (!SaveSlots.Exists(slot))
            {
                ShowEmpty();
                return false;
            }

            if (!PlayerSaveFile.TryReadSummary(SaveSlots.GetPath(slot), saveCatalog, out PlayerSaveFile.SlotSummary summary))
            {
                ShowDamaged();
                return false;
            }

            Show(summary);
            return true;
        }

        private void ShowEmpty()
        {
            ShowMessage("EMPTY");
        }

        private void ShowDamaged()
        {
            ShowMessage("DAMAGED SAVE");
        }

        private void Show(PlayerSaveFile.SlotSummary summary)
        {
            string displayName = mapCatalog != null ? mapCatalog.GetDisplayName(summary.SceneName) : summary.SceneName;
            Sprite mapIcon = mapCatalog != null ? mapCatalog.GetIcon(summary.SceneName) : null;

            icon.sprite = mapIcon;
            icon.enabled = mapIcon != null;
            mapName.text = displayName;

            string className = string.IsNullOrEmpty(summary.ClassName) ? "" : summary.ClassName + "   ";
            info.text = className + "LV " + summary.Level + "   " + summary.Gold + " G";

            date.text = summary.SavedAtLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            time.text = summary.SavedAtLocal.ToString("HH:mm", CultureInfo.InvariantCulture);

            Description = displayName + "  " + className + "LV " + summary.Level;
        }

        private void ShowMessage(string message)
        {
            icon.sprite = null;
            icon.enabled = false;
            mapName.text = message;
            info.text = "";
            date.text = "";
            time.text = "";
            Description = message;
        }
    }
}
