using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Selection arrows shared by the pause menu, settings and load panels.
    public sealed class PauseMenuCursor : MonoBehaviour
    {
        [SerializeField] private RectTransform left;
        [SerializeField] private RectTransform right;
        private RectTransform target;

#if UNITY_EDITOR
        public void Initialize(Sprite leftSprite, Sprite rightSprite)
        {
            if (left == null) left = CreateArrow("Cursor Left", leftSprite);
            if (right == null) right = CreateArrow("Cursor Right", rightSprite);
            Hide();
        }
#endif
        public bool IsArrow(Transform child) => child == left || child == right;

        private void OnEnable() => MainMenuSelectable.Selected += Follow;
        private void OnDisable() => MainMenuSelectable.Selected -= Follow;
        private void Update() => Reposition();

        public void Hide()
        {
            if (left != null) left.gameObject.SetActive(false);
            if (right != null) right.gameObject.SetActive(false);
            target = null;
        }

        public void BringForward()
        {
            left?.SetAsLastSibling();
            right?.SetAsLastSibling();
        }

        private void Follow(MainMenuSelectable selectable)
        {
            if (!gameObject.activeInHierarchy || left == null || right == null || !selectable.transform.IsChildOf(transform)) return;
            target = selectable.CursorTarget;
            left.gameObject.SetActive(true);
            right.gameObject.SetActive(true);
            BringForward();
            Canvas.ForceUpdateCanvases();
            Reposition();
        }

        private void Reposition()
        {
            if (target == null || !target.gameObject.activeInHierarchy) return;
            var parent = (RectTransform)left.parent;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);
            float y = (min.y + max.y) * .5f;
            float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 6f) * 3f);
            left.anchoredPosition = new Vector2(min.x - 14f - bob, y);
            right.anchoredPosition = new Vector2(max.x + 14f + bob, y);
        }

#if UNITY_EDITOR
        private RectTransform CreateArrow(string name, Sprite sprite)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(transform, false);
            var rect = obj.GetComponent<RectTransform>();
            PauseMenuViewFactory.Place(rect, Vector2.zero, new Vector2(64f, 64f));
            var image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return rect;
        }
#endif
    }
}
