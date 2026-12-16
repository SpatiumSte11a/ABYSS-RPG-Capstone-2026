using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // ESC > SETTINGS > TUTORIAL 창. 지금까지 본 튜토리얼 안내(TutorialJournal)를 카드 한 장씩 넘겨 보여 준다.
    // 여닫기와 BACK·ESC는 PauseSettingsMenu가 맡고, 이 컴포넌트는 카드 내용과 PREV / NEXT만 맡는다.
    // 외형과 배치는 AbyssHUD 프리팹의 Game Menu > Tutorial Panel에서 고친다.
    public sealed class TutorialCardViewer : MonoBehaviour
    {
        [Header("Card")]
        [Tooltip("넘길 때 옆으로 밀려 들어오는 카드 틀")]
        [SerializeField] private RectTransform card;
        [SerializeField] private CanvasGroup cardGroup;
        [SerializeField] private Text stepText;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [Tooltip("아직 본 튜토리얼이 없을 때 보이는 글")]
        [SerializeField] private Text emptyText;

        [Header("Paging")]
        [Tooltip("\"3 / 8\" 처럼 지금 카드 번호를 보여 준다")]
        [SerializeField] private Text pageText;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button backButton;

        [Header("Motion")]
        [Tooltip("카드를 넘길 때 옆에서 밀려 들어오는 거리 (픽셀)")]
        [SerializeField] private float slideDistance = 60f;
        [SerializeField] private float slideDuration = 0.18f;

        private readonly List<TutorialJournal.Card> cards = new List<TutorialJournal.Card>();
        private Vector2 cardRestPosition;
        private bool initialized;
        private int index;
        private Coroutine motion;

        public Button BackButton => backButton;

        private void Initialize()
        {
            if (initialized) return;
            initialized = true;
            cardRestPosition = card.anchoredPosition;
            previousButton.onClick.AddListener(() => Turn(-1));
            nextButton.onClick.AddListener(() => Turn(1));
        }

        // 창을 열 때마다 최신 목록을 읽고 첫 카드부터 보여 준다. 처음 고를 버튼을 돌려준다
        public Selectable Open()
        {
            Initialize();
            cards.Clear();
            cards.AddRange(TutorialJournal.Cards);
            index = 0;
            StopMotion();
            ShowCard();
            return cards.Count > 1 ? nextButton : backButton;
        }

        // 끝에서 이어진다: 첫 카드에서 PREV를 누르면 가장 최근 카드, 마지막 카드에서 NEXT를 누르면 첫 카드
        private void Turn(int direction)
        {
            if (cards.Count < 2) return;
            int target = (index + direction + cards.Count) % cards.Count;
            index = target;
            ShowCard();
            StopMotion();
            if (isActiveAndEnabled) motion = StartCoroutine(SlideIn(direction));
        }

        private void ShowCard()
        {
            bool hasCards = cards.Count > 0;
            emptyText.gameObject.SetActive(!hasCards);
            stepText.gameObject.SetActive(hasCards);
            titleText.gameObject.SetActive(hasCards);
            bodyText.gameObject.SetActive(hasCards);
            pageText.text = hasCards ? (index + 1) + " / " + cards.Count : string.Empty;

            if (hasCards)
            {
                TutorialJournal.Card shown = cards[index];
                stepText.text = shown.step;
                stepText.gameObject.SetActive(!string.IsNullOrEmpty(shown.step));
                titleText.text = shown.title;
                bodyText.text = shown.body;
            }

            // 버튼을 끄면 Unity가 선택을 지우므로, 끄기 전에 무엇이 선택돼 있었는지 기억한다
            var events = UnityEngine.EventSystems.EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            previousButton.interactable = cards.Count > 1;
            nextButton.interactable = cards.Count > 1;
            KeepSelectionUsable(events, selected);
        }

        // 끝 카드에서 PREV / NEXT가 꺼지면, 그 버튼에 있던 선택을 다른 버튼으로 옮긴다
        private void KeepSelectionUsable(UnityEngine.EventSystems.EventSystem events, GameObject selected)
        {
            if (events == null) return;
            if (selected == previousButton.gameObject && !previousButton.interactable)
                events.SetSelectedGameObject(nextButton.interactable ? nextButton.gameObject : backButton.gameObject);
            else if (selected == nextButton.gameObject && !nextButton.interactable)
                events.SetSelectedGameObject(previousButton.interactable ? previousButton.gameObject : backButton.gameObject);
        }

        // NEXT면 오른쪽에서, PREV면 왼쪽에서 카드가 밀려 들어온다 (일시정지 중에도 움직이게 unscaled 시간)
        private IEnumerator SlideIn(int direction)
        {
            Vector2 start = cardRestPosition + Vector2.right * (slideDistance * direction);
            for (float t = 0f; t < slideDuration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / slideDuration);
                card.anchoredPosition = Vector2.Lerp(start, cardRestPosition, k);
                cardGroup.alpha = Mathf.Lerp(0.2f, 1f, k);
                yield return null;
            }
            card.anchoredPosition = cardRestPosition;
            cardGroup.alpha = 1f;
            motion = null;
        }

        private void StopMotion()
        {
            if (motion != null) StopCoroutine(motion);
            motion = null;
            if (!initialized) return;
            card.anchoredPosition = cardRestPosition;
            cardGroup.alpha = 1f;
        }

        private void OnDisable() => StopMotion();
    }
}
