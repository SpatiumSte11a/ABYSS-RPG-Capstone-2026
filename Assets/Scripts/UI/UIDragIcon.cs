using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 드래그하는 동안만 커서를 따라다니는 아이콘 복사본. 실제 슬롯과 등록은 드롭할 때만 바뀐다.
    // 인벤토리 칸(InventorySlotView)과 스킬 노드(SkillNodeView)가 함께 쓴다.
    public static class UIDragIcon
    {
        // 끌기가 끝나 아이콘이 지워지면 null과 같아진다
        private static Image current;
        public static bool IsDragging => current != null;

        public static Image Create(Component source, Sprite sprite)
        {
            Canvas canvas = source.GetComponentInParent<Canvas>().rootCanvas;
            Image icon = new GameObject("Dragged Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(canvas.transform, false);
            icon.rectTransform.sizeDelta = new Vector2(40, 40);
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            // 다른 캔버스로 만든 창(대장장이 재설정 창, 상자 창 등) 위로 끌고 가도 가려지지 않게 맨 앞에 그린다
            Canvas front = icon.gameObject.AddComponent<Canvas>();
            front.overrideSorting = true;
            front.sortingOrder = 5000;
            current = icon;
            return icon;
        }

        public static void Move(Image icon, PointerEventData data)
        {
            Canvas canvas = icon.canvas != null ? icon.canvas.rootCanvas : icon.GetComponentInParent<Canvas>();
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform,
                data.position, camera, out Vector3 point)) icon.transform.position = point;
        }
    }
}
