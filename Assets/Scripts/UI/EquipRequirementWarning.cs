using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 능력치가 모자라서 장비를 끼지 못했을 때, 장착하려던 칸 바로 위에 잠깐 뜨는 빨간 경고 글.
    // 예: "STR 12 or higher is needed to equip!" (한국어: "힘 12 이상이어야 장착할 수 있어요!")
    // 언제 띄울지는 InventoryUIBridge가 정한다 (InventoryActions.RequirementNotMet). 이 컴포넌트는 보여 주기만 한다.
    // 글자 모양·색은 AbyssHUD 프리팹의 INVENTORY [I] > Equip Requirement Warning에서 고친다.
    public sealed class EquipRequirementWarning : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private CanvasGroup group;

        [Header("Timing (seconds)")]
        [Tooltip("경고를 보여 주는 시간 (사라지기 시작할 때까지)")]
        [SerializeField, Min(0.5f)] private float visibleSeconds = 5f;
        [SerializeField, Min(0.05f)] private float fadeSeconds = 0.4f;

        [Header("Placement")]
        [Tooltip("칸 위쪽 끝과 경고 글 아래쪽 끝 사이 간격 (픽셀)")]
        [SerializeField] private float gapAboveSlot = 6f;

        private RectTransform rect;
        private Coroutine routine;

        private void Awake()
        {
            rect = (RectTransform)transform;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        // 장비의 요구 능력치로 문구를 만든다. 두 번째 요구 능력치가 있으면 한 줄 더 쓴다
        public static string BuildMessage(EquipmentItemData item)
        {
            string message = Line(item.requiredAttribute, item.requiredBaseAttribute);
            if (item.requiredSecondaryBaseAttribute > 0)
                message += "\n" + Line(item.requiredSecondaryAttribute, item.requiredSecondaryBaseAttribute);
            return message;
        }

        private static string Line(AttributeType attribute, int value) =>
            attribute + " " + value + " or higher is needed to equip!";

        public void Show(RectTransform slot, string message)
        {
            if (slot == null) return;
            if (rect == null) rect = (RectTransform)transform;
            label.text = message;
            PlaceAbove(slot);
            transform.SetAsLastSibling(); // 같은 창의 다른 칸·글보다 위에 그린다
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(ShowRoutine());
        }

        // 칸의 위쪽 가운데에 경고 글의 아래쪽 가운데를 맞춘다 (캔버스 크기 조정과 상관없이 맞도록 월드 좌표로 계산한다)
        private void PlaceAbove(RectTransform slot)
        {
            Vector3[] corners = new Vector3[4];
            slot.GetWorldCorners(corners); // 0 왼쪽 아래, 1 왼쪽 위, 2 오른쪽 위, 3 오른쪽 아래
            Vector3 topCenter = (corners[1] + corners[2]) * 0.5f;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.position = topCenter + rect.up * gapAboveSlot * rect.lossyScale.y;
        }

        private IEnumerator ShowRoutine()
        {
            group.alpha = 1f;
            yield return new WaitForSecondsRealtime(visibleSeconds);
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / fadeSeconds;
                yield return null;
            }
            group.alpha = 0f;
            routine = null;
        }

        private void OnDisable()
        {
            // 가방 창을 닫으면 경고도 지운다 (다시 열었을 때 남아 있지 않게)
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (group != null) group.alpha = 0f;
        }
    }
}
