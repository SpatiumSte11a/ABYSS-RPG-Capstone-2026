using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Abyss.UI
{
    // Appearance and button placement live in QuestShopUI.prefab.
    public sealed class QuestEndingScreen : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private UnityEngine.UI.Button continueButton;
        [SerializeField] private UnityEngine.UI.Button mainMenuButton;
        [SerializeField] private UnityEngine.UI.Text rewardText;
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        private static QuestEndingScreen current;
        private float previousTimeScale;
        // 예전 엔딩 창이나 새 엔딩(EndingSequence)이 떠 있으면 true. HUD 창·일시정지 메뉴가 이 값을 보고 열리지 않는다
        public static bool IsOpen => PanelOpen || EndingSequence.IsOpen;
        private static bool PanelOpen => current != null && current.panel != null && current.panel.activeSelf;

        private void Awake()
        {
            current = this;
            panel.SetActive(false);
            continueButton.onClick.AddListener(Continue);
            mainMenuButton.onClick.AddListener(GoToMainMenu);
        }

        public static bool Show(PlayerController player, QuestData quest)
        {
            var screen = current != null ? current : FindAnyObjectByType<QuestEndingScreen>();
            if (screen == null || screen.panel == null) return false;
            if (PanelOpen) return true;
            current = screen;
            screen.previousTimeScale = Time.timeScale;
            screen.rewardText.text = "Reward received: " + quest.RewardText("  /  ");
            screen.panel.SetActive(true);
            screen.panel.transform.SetAsLastSibling();
            GameSfx.PlayUi(SfxId.Victory);
            PlayerInputLock.Lock(player);
            Time.timeScale = 0f;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(screen.continueButton.gameObject);
            return true;
        }

        public void Continue()
        {
            if (!PanelOpen || current != this) return;
            panel.SetActive(false);
            Time.timeScale = previousTimeScale;
            PlayerInputLock.Unlock();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void GoToMainMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError($"Scene '{mainMenuSceneName}' is missing from the build scene list.", this);
                return;
            }
            var hud = AbyssHUD.Active;
            var menu = hud != null && hud.gameMenu != null
                ? hud.gameMenu.GetComponent<PauseSettingsMenu>() : null;
            if (menu == null || !menu.OpenSaveBeforeExit(
                () =>
                {
                    mainMenuButton.interactable = continueButton.interactable = false;
                    SceneFader.LoadScene(mainMenuSceneName);
                },
                () =>
                {
                    menu.gameObject.SetActive(false);
                    panel.SetActive(true);
                    if (EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
                }))
            {
                rewardText.text = "Unable to save right now. Please try again.";
                return;
            }
            panel.SetActive(false);
        }

        private void OnDisable()
        {
            if (current != this) return;
            if (PanelOpen)
            {
                panel.SetActive(false);
                Time.timeScale = previousTimeScale;
                PlayerInputLock.Unlock();
            }
            current = null;
        }
    }
}
