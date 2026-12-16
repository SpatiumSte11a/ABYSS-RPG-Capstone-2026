using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // STATS [C] 창의 능력치 이름(STR~PER)에 마우스를 올리면 뜨는 툴팁 하나.
    // 프리팹에 미리 만들어 둔 패널을 켜고 끄기만 한다 (실행 중에 UI를 만들지 않는다).
    //  - 내용: AttributeTooltipText. 값: StatsWindow의 읽기 전용 값 (기본 능력치, 장비 보너스, 임시 배분, AttributeBalance)
    //  - 띄운 동안 StatsWindow.Refreshed(+ / - / APPLY / 플레이어 연결 변경)마다 다시 그린다
    //  - 창이 닫히거나 플레이어 연결이 끊기면 숨긴다
    // 이 패널은 마우스를 막지 않는다 (CanvasGroup Blocks Raycasts 끔, 글자·배경 Raycast Target 끔).
    // 위에 그려지도록 자체 Canvas(Override Sorting)를 가진다. 위치는 부모(HUD Canvas) 안으로 맞춘다.
    [RequireComponent(typeof(RectTransform))]
    public sealed class AttributeTooltip : MonoBehaviour
    {
        [SerializeField] private StatsWindow window;
        [SerializeField] private Text text;

        [Tooltip("능력치 이름과 툴팁 사이 간격")]
        [SerializeField] private float gap = 8f;

        [Tooltip("글자 위아래 여백의 합 (Text의 Rect 여백과 같게)")]
        [SerializeField] private float padding = 32f;

        [SerializeField] private AttributeTooltipText.Colors colors = AttributeTooltipText.Colors.Default;

        private static readonly Vector3[] Corners = new Vector3[4];

        private AttributeTooltipTrigger current;
        private bool listening;

        public StatsWindow Window => window;
        public Text Content => text;
        public AttributeTooltipTrigger Current => current;

        public void Show(AttributeTooltipTrigger trigger)
        {
            current = trigger;
            Listen(true);
            Redraw();
        }

        // 이 trigger가 띄운 툴팁일 때만 숨긴다 (다른 이름으로 옮겨 간 경우는 그대로 둔다)
        public void HideFor(AttributeTooltipTrigger trigger)
        {
            if (current == trigger)
                Hide();
        }

        public void Hide()
        {
            current = null;
            Listen(false);

            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        // 지금 띄운 능력치로 다시 그린다. 보여줄 수 없는 상태면 숨긴다
        public void Redraw()
        {
            if (current == null || text == null || window == null ||
                !IsShown(window) || !IsShown(current) || !window.IsBound)
            {
                Hide();
                return;
            }

            AttributeType type = current.Attribute;
            string built = AttributeTooltipText.Build(
                type,
                window.Balance,
                window.BaseAttribute(type),
                window.EquipmentBonus(type),
                window.PendingPoints(type),
                colors);

            if (built == null)
            {
                Hide();
                return;
            }

            // 높이는 화면에 실제로 보일 글(번역된 글)로 잰다 (InventoryUIBridge.ShowTooltipText와 같은 방법)
            RectTransform panel = (RectTransform)transform;
            var settings = Resources.Load<LocalizationSettings>(LocalizationSettings.ResourcePath);
            if (settings != null && settings.uiFont != null) text.font = settings.uiFont;
            text.text = Localization.Translate(built);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, text.preferredHeight + padding);
            Place(panel, current.Target);

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
        }

        private void OnEnable() => Localization.Changed += Redraw;

        private void LateUpdate()
        {
            if (current == null) return;
            if (window == null || !IsShown(window) || !IsShown(current) || !window.IsBound)
            { Hide(); return; }
            Place((RectTransform)transform, current.Target);
        }

        private void OnDisable()
        {
            Localization.Changed -= Redraw;
            current = null;
            Listen(false);
        }

        private void OnDestroy()
        {
            Listen(false);
        }

        private void Listen(bool on)
        {
            if (on == listening || window == null)
                return;

            listening = on;

            if (on)
                window.Refreshed += Redraw;
            else
                window.Refreshed -= Redraw;
        }

        // 능력치 이름의 오른쪽에 위쪽을 맞춰 놓는다. 오른쪽에 자리가 없으면 왼쪽. 부모(Canvas) 밖으로 나가지 않게 한다
        private void Place(RectTransform panel, RectTransform target)
        {
            var area = panel.parent as RectTransform;
            if (area == null || target == null)
                return;

            target.GetWorldCorners(Corners);
            Vector3 topLeft = area.InverseTransformPoint(Corners[1]);
            Vector3 topRight = area.InverseTransformPoint(Corners[2]);

            Rect bounds = area.rect;
            Vector2 size = panel.rect.size;

            float x = topRight.x + gap;
            if (x + size.x > bounds.xMax)
                x = topLeft.x - gap - size.x;
            x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));

            float top = Mathf.Clamp(topRight.y, Mathf.Min(bounds.yMax, bounds.yMin + size.y), bounds.yMax);

            // 왼쪽 위 모서리 → 패널 Pivot 위치
            panel.localPosition = new Vector3(
                x + size.x * panel.pivot.x,
                top - size.y * (1f - panel.pivot.y),
                0f);
        }

        // 편집 모드 검사에서도 같게 동작하도록 isActiveAndEnabled 대신 직접 확인한다
        private static bool IsShown(Behaviour behaviour)
        {
            return behaviour.enabled && behaviour.gameObject.activeInHierarchy;
        }
    }
}
