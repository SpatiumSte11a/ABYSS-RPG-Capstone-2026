using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    [RequireComponent(typeof(Button))]
    public sealed class ButtonPressOffset : MonoBehaviour, IPointerDownHandler,
        IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public RectTransform content;
        [Min(0)] public float distance = 2f;
        [Tooltip("SetLatched로 눌린 채 고정됐을 때의 content 글자색")]
        public Color latchedTextColor = new Color(1f, 0.82f, 0.45f, 1f);
        private Button button;
        private Vector2 originalPosition;
        private bool held, shifted, latched;
        private Selectable.Transition unlatchedTransition;
        private Color unlatchedTextColor;

        public bool IsLatched => latched;

        private void Awake() => button = GetComponent<Button>();

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (button == null) button = GetComponent<Button>();
            held = button.IsActive() && button.IsInteractable();
            SetPressed(held);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            held = false;
            SetPressed(false);
        }

        public void OnPointerEnter(PointerEventData e) => SetPressed(held);
        public void OnPointerExit(PointerEventData e) => SetPressed(false);

        private void LateUpdate()
        {
            if (held && !button.IsInteractable())
            {
                held = false;
                SetPressed(false);
            }
        }

        // 눌린 모양으로 고정한다. 고정 중에는 호버·포커스가 스프라이트를 바꾸지 못하게 Button의 전환을 잠시 끈다.
        public void SetLatched(bool value)
        {
            if (latched == value) return;
            latched = value;
            if (button == null) button = GetComponent<Button>();
            if (latched)
            {
                unlatchedTransition = button.transition;
                button.transition = Selectable.Transition.None;
                button.image.overrideSprite = button.spriteState.pressedSprite;
            }
            else
            {
                button.image.overrideSprite = null;
                button.transition = unlatchedTransition;
            }
            if (content != null && content.TryGetComponent(out Text label))
            {
                if (latched) unlatchedTextColor = label.color;
                label.color = latched ? latchedTextColor : unlatchedTextColor;
            }
            SetPressed(held);
        }

        private void OnDisable()
        {
            held = false;
            SetPressed(false);
        }

        private void SetPressed(bool pressed)
        {
            pressed = pressed || latched;
            if (content == null || shifted == pressed) return;
            if (pressed) originalPosition = content.anchoredPosition;
            content.anchoredPosition = pressed
                ? originalPosition + Vector2.down * distance : originalPosition;
            shifted = pressed;
        }
    }
}
