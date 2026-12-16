using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 메인 메뉴에서 직업을 고르고 시작할 때 묻는 창: "튜토리얼을 보시겠습니까?"
    //  - YES: 그대로 시작한다 (스토리 → 프롤로그 맵 → 마을 안내 → 던전 안내)
    //  - NO : 튜토리얼 카드는 ESC > SETTINGS > TUTORIAL에서 볼 수 있다고 알려 주고, OK를 누르면 튜토리얼 없이 시작한다
    //  - ESC: 아무것도 정하지 않고 직업 선택 화면으로 돌아간다
    // 무엇을 골랐는지는 MainMenuUI가 받아서 TutorialProgress에 넘긴다. 이 창은 묻고 알려 주기만 한다.
    // 외형과 배치는 MainMenu 씬의 Tutorial Choice 오브젝트에서 고친다.
    public sealed class TutorialChoiceDialog : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Text messageText;
        [SerializeField] private Button yesButton;
        [SerializeField] private Button noButton;
        [Tooltip("NO를 고른 뒤 안내를 읽고 누르는 버튼")]
        [SerializeField] private Button okButton;

        [Header("Text")]
        [TextArea(1, 3)]
        [SerializeField] private string question = "Would you like to play the tutorial?";
        [TextArea(2, 4)]
        [SerializeField] private string skipNotice =
            "The tutorial will be skipped.\nYou can read every tutorial anytime in ESC > SETTINGS > TUTORIAL.";

        [SerializeField, Min(0.01f)] private float fadeDuration = 0.15f;

        private Action<bool> chosen;
        private Selectable returnFocus;
        private Coroutine fade;
        private int closedFrame = -1;

        public bool IsOpen { get; private set; }

        // 메인 메뉴의 ESC 처리가 이 창과 같은 프레임에 겹치지 않도록, 닫힌 프레임까지 열린 것으로 본다
        public bool BlocksMenuInput => IsOpen || closedFrame == Time.frameCount;

        private void Awake()
        {
            yesButton.onClick.AddListener(ChooseYes);
            noButton.onClick.AddListener(ChooseNo);
            okButton.onClick.AddListener(ConfirmSkip);
            SetVisible(false);
            group.alpha = 0f;
        }

        // skipTutorials: 아니요 → OK까지 고르면 true, 예를 고르면 false
        public void Ask(Selectable cancelFocus, Action<bool> onChosen)
        {
            if (IsOpen) return;
            chosen = onChosen;
            returnFocus = cancelFocus;
            IsOpen = true;
            ShowQuestion();
            SetVisible(true);
            Play(1f);
        }

        private void Update()
        {
            if (!IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                (gamepad != null && gamepad.buttonEast.wasPressedThisFrame))
                Close(null);
        }

        private void ShowQuestion()
        {
            messageText.text = question;
            yesButton.gameObject.SetActive(true);
            noButton.gameObject.SetActive(true);
            okButton.gameObject.SetActive(false);
            Select(yesButton);
        }

        private void ChooseYes() => Close(false);

        private void ChooseNo()
        {
            messageText.text = skipNotice;
            yesButton.gameObject.SetActive(false);
            noButton.gameObject.SetActive(false);
            okButton.gameObject.SetActive(true);
            Select(okButton);
        }

        private void ConfirmSkip() => Close(true);

        // skip이 null이면 취소 (직업 선택 화면으로 돌아간다)
        private void Close(bool? skip)
        {
            if (!IsOpen) return;
            IsOpen = false;
            closedFrame = Time.frameCount;
            Action<bool> callback = chosen;
            chosen = null;
            Play(0f);

            if (skip.HasValue)
                callback?.Invoke(skip.Value);
            else
                Select(returnFocus);
        }

        private void SetVisible(bool visible)
        {
            group.interactable = visible;
            group.blocksRaycasts = visible;
            if (visible) gameObject.SetActive(true);
        }

        private void Play(float target)
        {
            if (fade != null) StopCoroutine(fade);
            group.interactable = target > 0f;
            group.blocksRaycasts = target > 0f;
            fade = StartCoroutine(FadeRoutine(target));
        }

        private IEnumerator FadeRoutine(float target)
        {
            float start = group.alpha;
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(start, target, t / fadeDuration);
                yield return null;
            }
            group.alpha = target;
        }

        private static void Select(Selectable selectable)
        {
            if (selectable == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }
}
