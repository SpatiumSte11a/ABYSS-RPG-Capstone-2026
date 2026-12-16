using UnityEngine;
using UnityEngine.EventSystems;

namespace Abyss.UI
{
    // A read-only character passive entry. No learning, activation, SP spending or hotbar assignment.
    public sealed class CharacterTraitNode : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private BasicSkillsTabView owner;
        [SerializeField, Range(-2, 1)] private int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!eventData.dragging && owner != null) owner.ShowTraitTooltip(index, (RectTransform)transform);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null) owner.HideTraitTooltip();
        }

        private void OnDisable()
        {
            if (owner != null) owner.HideTraitTooltip();
        }
    }
}
