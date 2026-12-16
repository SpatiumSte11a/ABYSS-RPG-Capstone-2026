using UnityEngine;
using UnityEngine.InputSystem;

namespace Abyss.UI
{
    public sealed class GameCursor : MonoBehaviour
    {
        [SerializeField] private Texture2D cursorSheet;
        [SerializeField] private Vector2 hotspot;
        private Texture2D texture, pressedTexture;
        private bool pressed;
        // 씬이 바뀔 때 메인 메뉴와 던전의 커서가 잠깐 함께 존재하므로, 마지막에 켜진 커서만 기억한다.
        private static GameCursor current;

        private void Awake()
        {
            if (cursorSheet == null || !cursorSheet.isReadable || cursorSheet.width != 64 || cursorSheet.height != 32)
            {
                Debug.LogError("GameCursor: assign the readable 64x32 cursor sheet.", this);
                enabled = false;
                return;
            }
            texture = CreateFrame(32);
            pressedTexture = CreateFrame(0);
        }

        private Texture2D CreateFrame(int x)
        {
            var frame = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            frame.filterMode = FilterMode.Point;
            frame.wrapMode = TextureWrapMode.Clamp;
            frame.SetPixels(cursorSheet.GetPixels(x, 0, 32, 32));
            frame.Apply();
            return frame;
        }

        private void OnEnable()
        {
            current = this;
            Apply(false);
        }

        private void Update()
        {
            var mouse = Mouse.current;
            bool down = Application.isFocused && mouse != null &&
                (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
            if (down != pressed) Apply(down);
        }

        private void Apply(bool down)
        {
            pressed = down;
            Cursor.SetCursor(down && pressedTexture != null ? pressedTexture : texture, hotspot, CursorMode.Auto);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (isActiveAndEnabled) Apply(false);
        }

        private void OnDisable()
        {
            // 새 씬의 커서가 이미 켜졌다면 기본 커서로 되돌리지 않는다
            if (current != this) return;
            current = null;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            if (pressedTexture != null) Destroy(pressedTexture);
        }
    }
}
