using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace Abyss.UI
{
    public sealed class ItemContextMenu : MonoBehaviour
    {
        [SerializeField] private InventoryUIBridge bridge;
        [SerializeField] private RectTransform panel;
        [FormerlySerializedAs("useButton"), SerializeField] private Button actionButton;
        [FormerlySerializedAs("equipButton"), SerializeField] private Button discardButton;
        [FormerlySerializedAs("assignButton"), SerializeField] private Button cancelButton;
        [SerializeField] private Button dismissButton;
        private int index;
        private bool isEquipment;
        private void Awake()
        {
            actionButton.onClick.AddListener(() =>
            {
                Close();
                if (isEquipment) bridge.Equip(index);
                else bridge.Use(index);
            });
            discardButton.onClick.AddListener(() => { Close(); bridge.Discard(index); });
            cancelButton.onClick.AddListener(Close);
            dismissButton.onClick.AddListener(Close);
        }
        public void Open(int slot, ItemData item, RectTransform target)
        {
            index = slot;
            isEquipment = item.category == ItemCategory.Equipment;
            actionButton.GetComponentInChildren<Text>(true).text = isEquipment ? "EQUIP" : "USE";
            SetAvailable(actionButton, isEquipment ? bridge != null && bridge.MeetsRequirements(item) : item.CanUse);
            SetAvailable(discardButton, item.category != ItemCategory.Quest);
            SetAvailable(cancelButton, true);
            RectTransform area = (RectTransform)panel.parent;
            Vector3 top = target.TransformPoint(new Vector3(target.rect.center.x, target.rect.yMax, 0));
            Vector3 point = area.InverseTransformPoint(top);
            point.y += 1;
            float available = Mathf.Max(1, area.rect.yMax - point.y - 4);
            float scale = Mathf.Min(1, available / panel.rect.height);
            panel.localScale = new Vector3(scale, scale, 1);
            float width = panel.rect.width * scale;
            point.x = Mathf.Clamp(point.x - width * 0.5f, area.rect.xMin, Mathf.Max(area.rect.xMin, area.rect.xMax - width));
            // 왼쪽 위 피벗을 기준으로 메뉴 하단이 아이템 바로 위에 오도록 배치한다.
            panel.anchoredPosition = new Vector2(point.x, point.y + panel.rect.height * scale);
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
        }
        public void Close() => gameObject.SetActive(false);
        private static void SetAvailable(Button button, bool available)
        {
            button.interactable = available;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
                label.color = available ? new Color(0.95f, 0.93f, 1f) : new Color(0.38f, 0.36f, 0.45f);
            Outline border = button.GetComponent<Outline>();
            if (border != null)
                border.effectColor = available ? new Color(0.58f, 0.52f, 0.8f) : new Color(0.22f, 0.20f, 0.30f);
        }
    }
}
