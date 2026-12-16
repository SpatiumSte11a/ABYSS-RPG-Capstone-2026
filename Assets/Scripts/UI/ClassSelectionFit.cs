using UnityEngine;

namespace Abyss.UI
{
    // 클래스 선택 창(고정 크기 Window)을 화면에 맞게 통째로 줄인다. 21:9처럼 낮은 화면에서도 잘리지 않게 한다.
    // 화면 전체를 덮는 루트(이 오브젝트)의 크기가 바뀔 때만 계산하고, 창 안의 배치는 건드리지 않고 localScale만 바꾼다.
    // 원래 크기보다 키우지는 않는다. 실행 중에만 동작하므로 프리팹 편집 화면은 항상 원래 크기다.
    [RequireComponent(typeof(RectTransform))]
    public sealed class ClassSelectionFit : MonoBehaviour
    {
        [Tooltip("줄일 대상: 가운데 고정 크기 창")]
        [SerializeField] private RectTransform window;

        [Tooltip("화면에서 남겨 둘 여백 (가로 합계, 세로 합계). 메뉴 커서와 아래 안내 문구 자리")]
        [SerializeField] private Vector2 padding = new Vector2(64f, 80f);

        private RectTransform area;

        private void OnEnable() => Fit();

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (window == null)
                return;
            if (area == null)
                area = (RectTransform)transform;

            Vector2 available = area.rect.size - padding;
            Vector2 size = window.rect.size;
            if (size.x <= 0f || size.y <= 0f || available.x <= 0f || available.y <= 0f)
                return;

            float scale = Mathf.Min(1f, available.x / size.x, available.y / size.y);
            window.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
