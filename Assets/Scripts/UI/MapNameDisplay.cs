using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 맵에 들어오면 화면 가운데 위에 맵 이름을 크게 잠깐 보여 주고,
    // 사라진 뒤에는 왼쪽 위에 작은 글씨로 계속 표시한다.
    // 씬마다 MapNameDisplay 프리팹을 하나 놓는다. 이름은 Map Catalog(GameData/MapCatalog)에서 지금 씬 이름으로 찾는다.
    public class MapNameDisplay : MonoBehaviour
    {
        [Tooltip("씬 이름 → 맵 이름·아이콘 목록. 저장 슬롯과 같은 이름을 쓴다")]
        [SerializeField] private MapCatalog mapCatalog;
        [Tooltip("비워 두면 Map Catalog의 이름을 쓴다. 이 씬만 다른 이름을 보여 주고 싶을 때만 적는다")]
        [SerializeField] private string mapName = "";

        [Header("Big title (top center)")]
        [SerializeField] private CanvasGroup banner;
        [SerializeField] private Text bannerText;

        [Header("Small label (top left)")]
        [SerializeField] private CanvasGroup corner;
        [SerializeField] private Text cornerText;

        [Header("Timing (seconds)")]
        [Tooltip("씬 페이드 인이 끝날 때쯤 시작하도록 기다리는 시간")]
        [SerializeField, Min(0f)] private float startDelay = 0.3f;
        [SerializeField, Min(0f)] private float bannerFadeIn = 0.4f;
        [SerializeField, Min(0f)] private float bannerHold = 1.6f;
        [SerializeField, Min(0f)] private float bannerFadeOut = 0.5f;
        [SerializeField, Min(0f)] private float cornerFadeIn = 0.4f;

        private void Start()
        {
            string shownName = mapName;
            if (string.IsNullOrEmpty(shownName))
            {
                string sceneName = gameObject.scene.name;
                shownName = mapCatalog != null ? mapCatalog.GetDisplayName(sceneName) : sceneName;
            }

            bannerText.text = shownName;
            cornerText.text = shownName;
            banner.alpha = 0f;
            corner.alpha = 0f;

            StartCoroutine(ShowRoutine());
        }

        private IEnumerator ShowRoutine()
        {
            yield return Wait(startDelay);
            yield return Fade(banner, 0f, 1f, bannerFadeIn);
            yield return Wait(bannerHold);
            yield return Fade(banner, 1f, 0f, bannerFadeOut);
            yield return Fade(corner, 0f, 1f, cornerFadeIn);
        }

        // 가운데 큰 글씨로 잠깐 알린다 (예: 4층 보스방 "BOSS ROOM"). 왼쪽 위 맵 이름은 그대로 둔다
        public void ShowBanner(string text, Color color, float hold = 2.5f)
        {
            StopAllCoroutines();
            corner.alpha = 1f;
            StartCoroutine(BannerRoutine(text, color, hold));
        }

        private IEnumerator BannerRoutine(string text, Color color, float hold)
        {
            Color normal = bannerText.color;
            bannerText.text = text;
            bannerText.color = color;
            yield return Fade(banner, banner.alpha, 1f, bannerFadeIn);
            yield return Wait(hold);
            yield return Fade(banner, 1f, 0f, bannerFadeOut);
            bannerText.color = normal;
        }

        // SceneFader와 같이 unscaled 시간을 쓴다 (일시정지 중에도 진행)
        private static IEnumerator Wait(float seconds)
        {
            float time = 0f;

            while (time < seconds)
            {
                time += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
        {
            float time = 0f;

            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, time / duration);
                yield return null;
            }

            group.alpha = to;
        }
    }
}
