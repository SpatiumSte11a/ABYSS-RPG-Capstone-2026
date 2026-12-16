using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 튜토리얼에서 "지금 여기를 누르세요"를 눈에 띄게 보여 주는 강조 표시.
    //  - 몬스터 같은 월드 대상: 그 칸 둘레에 깜빡이는 사각 테두리(LineRenderer) + 위에 말풍선
    //  - HUD 버튼·단축바 칸 같은 UI 대상: 그 칸 둘레에 깜빡이는 테두리 + 위에 말풍선
    //  말풍선에는 글(예: RIGHT-CLICK)과 마우스 그림이 있고, 눌러야 할 버튼 쪽이 깜빡인다.
    // 무엇을 가리킬지는 PrologueTutorial이 정한다. 이 컴포넌트는 표시만 한다.
    // 색과 크기는 Inspector에서, 모양은 Prefabs/UI/TutorialHint 프리팹의 Callout 아래에서 고친다.
    public sealed class TutorialCallout : MonoBehaviour
    {
        public enum MouseButton { None, Left, Right }

        [Header("Parts (TutorialHint 프리팹의 Callout 아래)")]
        [Tooltip("모든 강조 UI를 담는 부모. 캔버스 전체 크기로 늘려 둔다")]
        [SerializeField] private RectTransform root;
        [Tooltip("UI 대상 둘레의 테두리. 자식 Image 4개(위·아래·왼쪽·오른쪽 변)가 색을 바꾼다")]
        [SerializeField] private RectTransform uiFrame;
        [SerializeField] private Image[] uiFrameEdges = new Image[0];
        [Tooltip("월드 대상(몬스터) 칸 둘레의 테두리")]
        [SerializeField] private LineRenderer worldFrame;
        [Tooltip("대상 위에 뜨는 말풍선 (글 + 마우스 그림)")]
        [SerializeField] private RectTransform bubble;
        [SerializeField] private Text bubbleText;
        [SerializeField] private GameObject mouseIcon;
        [SerializeField] private Image mouseLeftButton;
        [SerializeField] private Image mouseRightButton;

        [Header("Look")]
        [Tooltip("게임에서 쓰지 않는 강한 색 두 가지 사이를 오가며 깜빡인다")]
        [SerializeField] private Color pulseColorA = new Color(1f, 0.15f, 0.85f);
        [SerializeField] private Color pulseColorB = new Color(1f, 0.95f, 0.2f);
        [SerializeField] private Color mouseButtonIdle = new Color(0.2f, 0.2f, 0.3f);
        [SerializeField, Min(0.1f)] private float pulseSpeed = 5f;
        [Tooltip("UI 대상보다 테두리를 이만큼(화면 픽셀) 크게 그린다")]
        [SerializeField] private float uiPadding = 6f;
        [Tooltip("월드 테두리 두께 (칸 단위)")]
        [SerializeField] private float worldLineWidth = 0.08f;
        [Tooltip("말풍선과 대상 사이 간격 (화면 픽셀)")]
        [SerializeField] private float bubbleGap = 10f;

        private Transform worldTarget;
        private Grid worldGrid;
        private Camera worldCamera;
        private RectTransform uiTarget;
        private MouseButton mouse;
        private Canvas canvas;
        private bool onWorld;
        private bool bubbleBeside;
        private readonly Vector3[] corners = new Vector3[4];

        public bool IsShown { get; private set; }

        private void Awake()
        {
            canvas = GetComponentInParent<Canvas>();
            Hide();
        }

        // 몬스터 같은 월드 대상의 칸을 강조한다 (대상이 움직이면 따라간다)
        public void PointAtWorld(Transform target, Grid grid, Camera camera, string text, MouseButton button)
        {
            uiTarget = null;
            worldTarget = target;
            worldGrid = grid;
            worldCamera = camera;
            onWorld = true;
            bubbleBeside = false;
            Show(text, button);
        }

        // HUD 버튼, 단축바 칸, 장비 칸 같은 UI를 강조한다.
        // beside: 말풍선을 대상 위가 아니라 오른쪽에 둔다 (세로로 붙은 메뉴 버튼처럼 위 칸을 가리면 안 될 때)
        public void PointAtUI(RectTransform target, string text, MouseButton button = MouseButton.None, bool beside = false)
        {
            worldTarget = null;
            uiTarget = target;
            onWorld = false;
            bubbleBeside = beside;
            Show(text, button);
        }

        public void Hide()
        {
            worldTarget = null;
            uiTarget = null;
            IsShown = false;
            if (root != null) root.gameObject.SetActive(false);
            if (worldFrame != null) worldFrame.enabled = false;
        }

        private void Show(string text, MouseButton button)
        {
            mouse = button;
            bubbleText.text = text;
            mouseIcon.SetActive(button != MouseButton.None);
            IsShown = true;
            root.gameObject.SetActive(true);
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (!IsShown) return;

            // 따라가던 대상이 사라지거나(몬스터 처치) 꺼지면(창 닫힘) 숨긴다
            bool lost = onWorld
                ? worldTarget == null || !worldTarget.gameObject.activeInHierarchy || worldGrid == null || worldCamera == null
                : uiTarget == null || !uiTarget.gameObject.activeInHierarchy;
            if (lost)
            {
                Hide();
                return;
            }

            float wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
            Color color = Color.Lerp(pulseColorA, pulseColorB, wave);
            Rect screenRect = onWorld ? PlaceWorldFrame(color, wave) : PlaceUIFrame(color);
            PlaceBubble(screenRect, color, wave);
        }

        // 대상이 서 있는 칸의 네 모서리에 선을 긋고, 그 칸이 화면에서 차지하는 사각형을 돌려준다
        private Rect PlaceWorldFrame(Color color, float wave)
        {
            uiFrame.gameObject.SetActive(false);
            Vector3Int cell = worldGrid.WorldToCell(worldTarget.position);
            Vector3 min = worldGrid.CellToWorld(cell);
            Vector3 size = worldGrid.cellSize;
            worldFrame.enabled = true;
            worldFrame.startColor = worldFrame.endColor = color;
            worldFrame.startWidth = worldFrame.endWidth = worldLineWidth * (1f + wave * 0.5f);
            worldFrame.SetPosition(0, new Vector3(min.x, min.y, 0f));
            worldFrame.SetPosition(1, new Vector3(min.x + size.x, min.y, 0f));
            worldFrame.SetPosition(2, new Vector3(min.x + size.x, min.y + size.y, 0f));
            worldFrame.SetPosition(3, new Vector3(min.x, min.y + size.y, 0f));

            Vector3 low = worldCamera.WorldToScreenPoint(min);
            Vector3 high = worldCamera.WorldToScreenPoint(min + size);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        // UI 대상 둘레에 테두리를 맞추고, 대상의 화면 사각형을 돌려준다 (Overlay 캔버스라 월드 좌표 = 화면 픽셀)
        private Rect PlaceUIFrame(Color color)
        {
            worldFrame.enabled = false;
            uiTarget.GetWorldCorners(corners);
            Rect screenRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);

            uiFrame.gameObject.SetActive(true);
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            uiFrame.anchoredPosition = ScreenToLocal(screenRect.center);
            uiFrame.sizeDelta = (screenRect.size + Vector2.one * uiPadding * 2f) / scale;
            foreach (Image edge in uiFrameEdges)
                edge.color = color;
            return screenRect;
        }

        // 말풍선을 대상 바로 위에 놓는다. 화면 위쪽에 넘치면 대상 아래로 내린다
        private void PlaceBubble(Rect target, Color color, float wave)
        {
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            float bubbleHeight = bubble.rect.height * scale;
            float above = target.yMax + uiPadding + bubbleGap + bubbleHeight * 0.5f;
            float y = above + bubbleHeight * 0.5f <= Screen.height ? above : target.yMin - uiPadding - bubbleGap - bubbleHeight * 0.5f;
            // 화면 가장자리의 버튼(LEARN 등)을 가리켜도 말풍선이 화면 밖으로 잘리지 않게 좌우를 맞춘다
            // 몬스터가 아직 화면 밖이면 그쪽 가장자리에 붙어서 방향을 알려 준다
            float halfWidth = bubble.rect.width * scale * 0.5f;
            float halfHeight = bubbleHeight * 0.5f;
            float wantedX = target.center.x;
            if (bubbleBeside)
            {
                wantedX = target.xMax + uiPadding + bubbleGap + halfWidth;
                y = target.center.y;
            }
            float x = Mathf.Clamp(wantedX, halfWidth + bubbleGap, Mathf.Max(halfWidth + bubbleGap, Screen.width - halfWidth - bubbleGap));
            y = Mathf.Clamp(y, halfHeight + bubbleGap, Mathf.Max(halfHeight + bubbleGap, Screen.height - halfHeight - bubbleGap));
            bubble.anchoredPosition = ScreenToLocal(new Vector2(x, y));
            bubbleText.color = color;

            bool blinkOn = wave > 0.35f;
            mouseLeftButton.color = mouse == MouseButton.Left && blinkOn ? color : mouseButtonIdle;
            mouseRightButton.color = mouse == MouseButton.Right && blinkOn ? color : mouseButtonIdle;
        }

        private Vector2 ScreenToLocal(Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, null, out Vector2 local);
            return local;
        }
    }
}
