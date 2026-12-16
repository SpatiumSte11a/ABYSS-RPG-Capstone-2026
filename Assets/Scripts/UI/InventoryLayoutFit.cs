using UnityEngine;

namespace Abyss.UI
{
    // 편집 모드와 실행 모드에서 같은 내부 배치를 사용한다.
    [ExecuteAlways, RequireComponent(typeof(RectTransform))]
    public sealed class InventoryLayoutFit : MonoBehaviour
    {
        [SerializeField] private RectTransform content;
        [SerializeField, Min(0)] private float topPadding = 54;
        [SerializeField, Min(0)] private float bottomPadding = 88;
        [SerializeField, Min(0)] private float sidePadding = 20;

        private void OnEnable() => Fit();
        private void OnRectTransformDimensionsChange() => Fit();
        private void OnValidate() => Fit();

        public void SetContent(RectTransform target)
        {
            content = target;
            topPadding = bottomPadding = sidePadding = 0;
            Fit();
        }

        private void Fit()
        {
            if (content == null || content.rect.width <= 0 || content.rect.height <= 0) return;
            Rect area = ((RectTransform)transform).rect;
            if (area.width <= 0 || area.height <= 0) return;
            float width = Mathf.Max(1, area.width - sidePadding * 2);
            float height = Mathf.Max(1, area.height - topPadding - bottomPadding);
            float scale = Mathf.Min(1, Mathf.Min(width / content.rect.width, height / content.rect.height));
            Vector3 size = new Vector3(scale, scale, 1);
            if (content.localScale != size) content.localScale = size;
        }
    }
}
