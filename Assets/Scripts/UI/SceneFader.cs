using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Abyss.UI
{
    // 씬 전환 페이드. 씬마다 SceneFader 프리팹을 하나 놓아 둔다.
    // - 씬이 시작되면 검은 화면에서 서서히 밝아진다 (페이드 인)
    // - SceneFader.LoadScene으로 이동하면 화면이 어두워진 뒤 다음 씬을 연다 (페이드 아웃)
    // 이 씬에 SceneFader가 없으면 LoadScene은 바로 씬을 연다.
    public class SceneFader : MonoBehaviour
    {
        [Tooltip("화면 전체를 덮는 검은 이미지의 CanvasGroup")]
        [SerializeField] private CanvasGroup overlay;
        [SerializeField, Min(0f)] private float fadeInDuration = 0.35f;
        [SerializeField, Min(0f)] private float fadeOutDuration = 0.25f;

        public static SceneFader Current { get; private set; }

        private bool isLoading;

        // 페이드가 있으면 어두워진 뒤, 없으면 바로 씬을 연다.
        // 게임 오버·일시정지처럼 게임 시간이 멈춘 상태에서 불러도 되도록, 씬을 여는 순간에 시간을 다시 흐르게 한다.
        public static void LoadScene(string sceneName)
        {
            if (Current != null)
            {
                Current.FadeOutAndLoad(sceneName);
                return;
            }

            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }

        private void Awake()
        {
            Current = this;
            overlay.alpha = 1f;
        }

        private void Start()
        {
            StartCoroutine(Fade(1f, 0f, fadeInDuration));
        }

        private void OnDestroy()
        {
            if (Current == this)
                Current = null;
        }

        private void FadeOutAndLoad(string sceneName)
        {
            if (isLoading)
                return;

            isLoading = true;
            StopAllCoroutines();
            StartCoroutine(FadeOutRoutine(sceneName));
        }

        private IEnumerator FadeOutRoutine(string sceneName)
        {
            yield return Fade(overlay.alpha, 1f, fadeOutDuration);
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }

        // 일시정지(timeScale 0) 중에도 움직이도록 unscaled 시간을 쓴다
        private IEnumerator Fade(float from, float to, float duration)
        {
            float time = 0f;

            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                overlay.alpha = Mathf.Lerp(from, to, time / duration);
                yield return null;
            }

            overlay.alpha = to;
        }
    }
}
