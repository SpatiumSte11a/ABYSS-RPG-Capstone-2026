using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Unifies mouse and keyboard focus: hovering selects, and the selected row recolors its labels
    // and reports itself so the menu cursor can follow it.
    [RequireComponent(typeof(Selectable))]
    public sealed class MainMenuSelectable : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public static event Action<MainMenuSelectable> Selected;
        // 버튼을 눌렀을 때 (마우스 클릭·Enter). 효과음(GameSfx)이 듣는다
        public static event Action<MainMenuSelectable> Pressed;

        public Text[] labels;
        public Color normalColor = new Color(0.72f, 0.75f, 0.9f);
        public Color selectedColor = new Color(0.92f, 0.81f, 0.7f);
        public Color disabledColor = new Color(0.36f, 0.38f, 0.5f);
        [Tooltip("Rect the menu cursor brackets. Defaults to this object's rect.")]
        public RectTransform cursorTarget;

        private Selectable selectable;
        private bool isSelected;
        private bool wasInteractable;
        private bool hovered, held;
        private Graphic handleGraphic;
        private Color baseGraphicColor;
        private Sprite highlightedHandle;

        public RectTransform CursorTarget => cursorTarget != null ? cursorTarget : (RectTransform)transform;

        private void Awake()
        {
            selectable = GetComponent<Selectable>();
            if (selectable is Slider slider && slider.handleRect != null)
            {
                handleGraphic = slider.handleRect.GetComponent<Graphic>();
                highlightedHandle = slider.spriteState.highlightedSprite;
                slider.targetGraphic = handleGraphic;
                slider.transition = Selectable.Transition.None;
                if (handleGraphic is Image image) image.overrideSprite = null;
                if (handleGraphic != null) baseGraphicColor = handleGraphic.color;
            }
            wasInteractable = selectable.IsInteractable();
            if (selectable is Button button)
                button.onClick.AddListener(() => Pressed?.Invoke(this));
            Refresh();
        }

        private void OnEnable() => Refresh();

        private void OnDisable()
        {
            isSelected = hovered = held = false;
            Refresh();
        }

        private void Update()
        {
            bool interactable = selectable.IsInteractable();
            if (interactable == wasInteractable) return;
            wasInteractable = interactable;
            Refresh();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            if (selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            Refresh();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            held = selectable.IsInteractable();
            Refresh();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            held = false;
            Refresh();
        }

        public void OnSelect(BaseEventData eventData)
        {
            isSelected = true;
            Refresh();
            Selected?.Invoke(this);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            isSelected = false;
            Refresh();
        }

        private void Refresh()
        {
            if (labels == null || selectable == null) return;
            Color color = !selectable.IsInteractable() ? disabledColor
                : isSelected && !(selectable is Slider) ? selectedColor : normalColor;
            bool pressed = held && selectable.IsInteractable();
            if (handleGraphic != null)
            {
                bool highlighted = selectable.IsInteractable() && (hovered || pressed);
                if (handleGraphic is Image image)
                    image.overrideSprite = highlighted ? highlightedHandle : null;
                float brightness = !selectable.IsInteractable() ? .4f : pressed ? .45f : 1f;
                var tint = baseGraphicColor * brightness;
                tint.a = baseGraphicColor.a;
                handleGraphic.color = tint;
            }
            foreach (var label in labels)
                if (label != null) label.color = color;
        }
    }
}
