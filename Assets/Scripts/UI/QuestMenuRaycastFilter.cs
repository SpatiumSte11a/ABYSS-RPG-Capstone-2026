using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Keep the quest backdrop modal, except for the pause gear while the menu is closed.
    [DisallowMultipleComponent]
    public sealed class QuestMenuRaycastFilter : MonoBehaviour, ICanvasRaycastFilter
    {
        private Button menuButton;
        private GameObject gameMenu;

        public void Bind(Button button, GameObject menu)
        {
            menuButton = button;
            gameMenu = menu;
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (menuButton == null || !menuButton.isActiveAndEnabled || !menuButton.IsInteractable() ||
                (gameMenu != null && gameMenu.activeInHierarchy)) return true;

            var rect = menuButton.transform as RectTransform;
            if (rect == null) return true;
            var canvas = menuButton.GetComponentInParent<Canvas>();
            Camera camera = eventCamera;
            if (canvas != null)
            {
                var root = canvas.rootCanvas;
                camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            }
            return !RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, camera);
        }
    }
}
