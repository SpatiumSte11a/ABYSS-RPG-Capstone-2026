using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 플레이어가 죽으면(TurnManager가 GameOver 상태가 되면) 게임 오버 창을 띄운다.
    // 창의 모양과 배치는 AbyssHUD 프리팹의 'Game Over' 오브젝트에서 고친다.
    // LOAD GAME은 일시정지 메뉴의 슬롯 창을 불러오기 모드로 열어서 쓴다 (같은 창을 두 번 만들지 않는다).
    // 저장된 씬이 지금 씬과 달라도 그 씬으로 불러온다.
    // RETRY는 이 씬에 들어올 때의 플레이어 데이터(PlayerSession.Entry, HP가 0보다 큰 상태)로 다시 시작한다.
    // 이 씬을 새 게임으로 시작했다면 새 게임 시작값으로 다시 시작한다. 죽은 뒤의 값은 저장하지 않는다.
    public sealed class GameOverScreen : MonoBehaviour
    {
        [Tooltip("게임 오버 때 켤 창. AbyssHUD 프리팹의 'Game Over'")]
        [SerializeField] private GameObject panel;

        [Tooltip("현재 던전을 처음부터 다시 시작하는 버튼")]
        [SerializeField] private Button retryButton;

        [Tooltip("저장 슬롯 창을 여는 버튼")]
        [SerializeField] private Button loadButton;

        [Tooltip("메인 메뉴로 돌아가는 버튼")]
        [SerializeField] private Button mainMenuButton;

        [Tooltip("저장 슬롯 창이 들어 있는 일시정지 메뉴. AbyssHUD 프리팹의 'Game Menu'")]
        [SerializeField] private PauseSettingsMenu pauseMenu;

        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private bool loadOpen;
        private bool showcaseReturning;
        private float showTime = -1f; // 창을 띄울 시각. 음수면 아직 게임 오버를 보지 못했다

        private void Awake()
        {
            if (panel != null)
                panel.SetActive(false);

            if (retryButton != null)
                retryButton.onClick.AddListener(Retry);

            if (loadButton != null)
                loadButton.onClick.AddListener(OpenLoad);

            if (mainMenuButton != null)
                mainMenuButton.onClick.AddListener(GoToMainMenu);
        }

        private void Update()
        {
            if (showcaseReturning) return;
            if (loadOpen)
            {
                UpdateLoadWindow();
                return;
            }

            if (panel == null || panel.activeSelf)
                return;

            if (TurnManager.Instance == null || TurnManager.Instance.CurrentState != TurnState.GameOver)
                return;

            // 입력과 턴은 이미 멈췄고 창만 늦게 띄운다. 게임 시간이 멈춰 있어도 창은 떠야 하므로 실제 시간으로 잰다
            if (showTime < 0f)
                showTime = Time.unscaledTime + DeathMotionTimeLeft();

            if (Time.unscaledTime >= showTime)
                Show();
        }

        // 플레이어가 쓰러지는 연출(UnitDeathMotion)의 남은 시간. 게임 오버가 시작될 때 한 번만 찾는다. 연출이 없으면 0이라 바로 뜬다
        private static float DeathMotionTimeLeft()
        {
            PlayerController player = FindAnyObjectByType<PlayerController>();
            return player != null && player.TryGetComponent(out UnitDeathMotion death) ? death.TimeLeft : 0f;
        }

        private void Show()
        {
            PlayStats.AddDeath();   // 엔딩의 플레이 기록 (RETRY해도 줄지 않는다)
            GameSfx.PlayUi(SfxId.GameOver);
            // Showcase death returns to the HUB instead of restarting the dungeon.
            // On failure, preserve the normal Game Over panel as a fallback.
            if (ShowcaseSession.ReturnAfterDeath())
            {
                showcaseReturning = true;
                return;
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            Select(retryButton);
        }

        // 화면이 어두워진 뒤 다시 연다. 게임 시간은 SceneFader가 씬을 여는 순간 다시 흐르게 한다
        private void Retry()
        {
            SceneFader.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void OpenLoad()
        {
            if (pauseMenu == null)
                return;

            // 불러오기 창은 일시정지 메뉴 안에 있으므로 메뉴를 켜고 게임 오버 창보다 위에 띄운다
            pauseMenu.gameObject.SetActive(true);
            pauseMenu.transform.SetAsLastSibling();
            pauseMenu.OpenLoad();
            loadOpen = true;
        }

        private void UpdateLoadWindow()
        {
            // 게임 오버 중에는 HUD가 Esc를 받지 않으므로 여기서 BACK과 같게 처리한다
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                pauseMenu.HandleCancel();

            if (pauseMenu.IsOpen)
                return;

            // BACK을 누르면 일시정지 메뉴를 다시 끄고 게임 오버 창으로 돌아온다
            pauseMenu.gameObject.SetActive(false);
            loadOpen = false;
            Select(loadButton);
        }

        private void GoToMainMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError($"Scene '{mainMenuSceneName}' is missing from the build scene list.", this);
                return;
            }

            SceneFader.LoadScene(mainMenuSceneName);
        }

        // 키보드 Enter로도 바로 누를 수 있게 버튼을 선택해 둔다
        private static void Select(Button button)
        {
            if (EventSystem.current != null && button != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
