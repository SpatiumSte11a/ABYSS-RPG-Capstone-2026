using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 적 선택에 필요한 플레이어 참조와 마우스의 타일 좌표를 제공한다.
    // 기존 프리팹 연결을 유지하기 위해 Graphic 기반은 남겨 둔다.
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class GridOverlayGraphic : MaskableGraphic
    {
        [SerializeField] protected PlayerController player;
        [SerializeField] protected FogOfWar fog;
        float nextSearch;
        protected Camera WorldCamera => player != null ? player.MovementCamera : null;
        protected bool CanDraw => Application.isPlaying && player != null && player.isActiveAndEnabled &&
            player.MovementGrid != null && WorldCamera != null && canvas != null &&
            TurnManager.Instance != null && TurnManager.Instance.CurrentState != TurnState.GameOver;

        protected override void Awake() { base.Awake(); raycastTarget = false; }

        protected virtual void LateUpdate()
        {
            if (Time.unscaledTime >= nextSearch)
            {
                if (player == null) player = FindAnyObjectByType<PlayerController>();
                if (fog == null) fog = FindAnyObjectByType<FogOfWar>();
                nextSearch = Time.unscaledTime + .5f;
            }
        }

        protected bool Visible(Vector3Int cell) => fog == null || fog.IsCellVisible(cell);

        protected bool TryGetHover(out Vector3Int cell)
        {
            cell = default;
            if (Mouse.current == null || !WorldCamera.pixelRect.Contains(Mouse.current.position.ReadValue())) return false;
            var mouse = Mouse.current.position.ReadValue();
            var world = WorldCamera.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -WorldCamera.transform.position.z));
            cell = player.MovementGrid.WorldToCell(world);
            return true;
        }

    }
}
