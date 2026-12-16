using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 화면 위쪽 가운데의 튜토리얼 안내창. 제목(지금 할 일)과 설명(누를 키)을 보여 준다.
    // 무엇을 보여 줄지는 PrologueTutorial, TownTutorialGuide가 정한다. 이 창은 표시만 한다.
    // 외형과 위치는 Prefabs/UI/TutorialHint 프리팹에서 고친다.
    public sealed class TutorialHint : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform panel;
        [SerializeField] private Text stepText;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;

        [Header("Close (X)")]
        [Tooltip("오른쪽 위 X 버튼. 지금 안내만 닫는다. 다음 단계 안내는 다시 나타난다 (안 해도 되는 단계는 X로 건너뛴다)")]
        [SerializeField] private Button closeButton;
        [Tooltip("X 클릭이 땅 클릭(이동)으로 새지 않게 AbyssHUD에 등록하는 이 캔버스의 Raycaster")]
        [SerializeField] private GraphicRaycaster raycaster;
        [Tooltip("처음 X를 눌렀을 때 한 번 보여 주는 알림 (비우면 보여 주지 않는다)")]
        [SerializeField] private string firstCloseNotice = "Closed tutorials can be reread in ESC > SETTINGS > TUTORIAL.";

        [Header("Side layout (상점처럼 가운데 큰 창이 열려 있을 때)")]
        [Tooltip("화면 왼쪽 가운데 기준 위치와 크기. 위쪽 기본 배치는 프리팹의 Panel 위치를 그대로 쓴다")]
        [SerializeField] private Vector2 sidePosition = new Vector2(28f, 0f);
        [SerializeField] private Vector2 sideSize = new Vector2(470f, 560f);

        [Header("Top layout height")]
        [Tooltip("위쪽 안내창은 설명이 길면 아래로 늘어난다. 프리팹 Panel 높이보다 작아지지는 않고, 이 높이까지만 늘어난다")]
        [SerializeField] private float maxTopHeight = 380f;

        [Header("Pacing")]
        [Tooltip("새 안내가 와도 지금 안내를 최소 이만큼(초) 보여 준 뒤에 바꾼다 (빠르게 진행해도 읽을 틈을 준다)")]
        [SerializeField, Min(0f)] private float minVisibleSeconds = 2.5f;
        [Tooltip("목표를 이뤘을 때 제목 색 (MarkDone)")]
        [SerializeField] private Color doneTitleColor = new Color(0.45f, 1f, 0.5f);

        [Header("Motion")]
        [Tooltip("나타날 때 위에서 내려오는 거리 (픽셀)")]
        [SerializeField] private float slideDistance = 40f;
        [SerializeField] private float fadeDuration = 0.25f;

        private Vector2 topAnchor;
        private Vector2 topPivot;
        private Vector2 topPosition;
        private Vector2 topSize;
        private Vector2 restPosition;
        private bool onSide;
        private Coroutine motion;
        private string fittedBody;
        private float shownAt;
        private Color titleColor;
        // 최소 표시 시간이 지나기 전에 온 안내. 시간이 되면 Update가 띄운다 (여러 개가 오면 마지막 것만 남는다)
        private bool hasPending;
        private string pendingStep, pendingTitle, pendingBody;
        private bool pendingSide;
        private static bool closeNoticeShown;

        public bool IsShown { get; private set; }

        // 플레이어가 X를 눌러 안내를 닫았을 때. 해도 되고 안 해도 되는 단계는 이것을 보고 건너뛴다
        public event System.Action ClosedByPlayer;

        private void Awake()
        {
            topAnchor = panel.anchorMin;
            topPivot = panel.pivot;
            topPosition = panel.anchoredPosition;
            topSize = panel.sizeDelta;
            restPosition = topPosition;
            titleColor = titleText.color;
            group.alpha = 0f;
            SetClickable(false);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        // 한국어·러시아어 번역(UITextLocalizer)이 글을 바꾼 뒤에도 맞도록, 본문 글이 바뀔 때마다 창 높이를 다시 맞춘다
        private void LateUpdate()
        {
            if (onSide || bodyText.text == fittedBody) return;
            fittedBody = bodyText.text;
            RectTransform body = bodyText.rectTransform;
            float needed = -body.offsetMax.y + bodyText.preferredHeight + body.offsetMin.y;
            panel.sizeDelta = new Vector2(topSize.x, Mathf.Clamp(needed, topSize.y, maxTopHeight));
        }

        private void OnEnable() => AbyssHUD.AddPointerBlocker(raycaster);

        private void OnDisable() => AbyssHUD.RemovePointerBlocker(raycaster);

        // 보이는 동안만 X를 누를 수 있다. 창 바탕과 글자는 클릭을 막지 않는다 (X 버튼만 막는다)
        private void SetClickable(bool clickable)
        {
            group.blocksRaycasts = clickable;
            group.interactable = clickable;
        }

        // X 버튼: 지금 안내만 닫는다. 튜토리얼 진행은 그대로라서 다음 안내가 오면 다시 나타난다
        public void Close()
        {
            if (!IsShown) return;
            GameSfx.PlayUi(SfxId.UiBack);
            Hide();
            ClosedByPlayer?.Invoke();
            if (closeNoticeShown || string.IsNullOrEmpty(firstCloseNotice)) return;
            closeNoticeShown = true;
            AbyssHUD.Notify(firstCloseNotice);
        }

        // step: "STEP 2 / 7" 같은 작은 글자. 비우면 숨긴다.
        // side: 켜면 화면 왼쪽에 세로로 긴 창으로 보여 준다 (가운데 상점 창을 가리지 않게)
        public void Show(string step, string title, string body, bool side = false)
        {
            if (IsShown && TimeUntilReplaceable > 0f)
            {
                hasPending = true;
                pendingStep = step;
                pendingTitle = title;
                pendingBody = body;
                pendingSide = side;
                return;
            }
            ShowNow(step, title, body, side);
        }

        // 지금 안내를 더 보여 줘야 하는 남은 시간 (초). 튜토리얼은 이만큼 기다렸다가 다음 단계로 넘어간다
        public float TimeUntilReplaceable => IsShown ? Mathf.Max(0f, shownAt + minVisibleSeconds - Time.unscaledTime) : 0f;

        // 목표를 이뤘을 때: 제목을 완료 색으로 바꿔 다음 안내 전에 "해냈다"를 보여 준다
        public void MarkDone()
        {
            if (IsShown) titleText.color = doneTitleColor;
        }

        private void Update()
        {
            if (hasPending && TimeUntilReplaceable <= 0f)
                ShowNow(pendingStep, pendingTitle, pendingBody, pendingSide);
        }

        private void ShowNow(string step, string title, string body, bool side)
        {
            hasPending = false;
            shownAt = Time.unscaledTime;
            titleText.color = titleColor;
            stepText.text = step;
            stepText.gameObject.SetActive(!string.IsNullOrEmpty(step));
            titleText.text = title;
            bodyText.text = body;
            SetLayout(side);
            IsShown = true;
            SetClickable(true);
            Play(true);
            TutorialJournal.Record(step, title, body);
        }

        private void SetLayout(bool side)
        {
            if (side == onSide) return;
            onSide = side;
            Vector2 anchor = side ? new Vector2(0f, 0.5f) : topAnchor;
            panel.anchorMin = panel.anchorMax = anchor;
            panel.pivot = side ? new Vector2(0f, 0.5f) : topPivot;
            panel.sizeDelta = side ? sideSize : topSize;
            fittedBody = null; // 위쪽으로 돌아오면 LateUpdate가 높이를 다시 잰다
            restPosition = side ? sidePosition : topPosition;
            panel.anchoredPosition = restPosition;
        }

        public void Hide()
        {
            hasPending = false;
            if (!IsShown) return;
            IsShown = false;
            SetClickable(false);
            Play(false);
        }

        private void Play(bool show)
        {
            if (motion != null) StopCoroutine(motion);
            if (!isActiveAndEnabled)
            {
                group.alpha = show ? 1f : 0f;
                panel.anchoredPosition = restPosition;
                return;
            }
            motion = StartCoroutine(show ? ShowRoutine() : FadeRoutine(group.alpha, 0f));
        }

        // 바뀔 때마다 위에서 살짝 내려오며 나타나서 새 안내라는 것을 알 수 있게 한다
        private IEnumerator ShowRoutine()
        {
            GameSfx.PlayUi(SfxId.UiMove);
            float startAlpha = group.alpha > 0.5f ? 0.35f : 0f;
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / fadeDuration);
                group.alpha = Mathf.Lerp(startAlpha, 1f, k);
                panel.anchoredPosition = restPosition + Vector2.up * (slideDistance * (1f - k));
                yield return null;
            }
            group.alpha = 1f;
            panel.anchoredPosition = restPosition;
        }

        private IEnumerator FadeRoutine(float from, float to)
        {
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / fadeDuration);
                yield return null;
            }
            group.alpha = to;
        }
    }
}
