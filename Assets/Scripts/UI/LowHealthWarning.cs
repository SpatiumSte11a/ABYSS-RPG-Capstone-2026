using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 플레이어 체력이 Threshold 이하로 내려가면 HP 바를 깜빡이고 화면 가장자리를 붉게 물들인다.
    // 체력이 다시 오르면 HP 바 색을 원래대로 되돌리고 가장자리 효과를 끈다.
    // 플레이어 체력은 UnitStatsUIBridge가 연결해 둔 UnitStats에서 읽기만 한다.
    public sealed class LowHealthWarning : MonoBehaviour
    {
        [Tooltip("플레이어 체력을 알려주는 UnitStatsUIBridge. AbyssHUD 맨 위 오브젝트에 있다")]
        [SerializeField] private UnitStatsUIBridge bridge;

        [Tooltip("깜빡일 HP 바 채움 이미지")]
        [SerializeField] private Image hpFill;

        [Tooltip("화면 가장자리를 물들일 이미지. AbyssHUD 프리팹의 'Low Health Vignette'. 이 이미지의 Color가 가장 진할 때의 색이다")]
        [SerializeField] private Image vignette;

        [Tooltip("이 비율 이하일 때 경고한다. 0.3 = 체력 30%")]
        [SerializeField, Range(0f, 1f)] private float threshold = 0.3f;

        [Tooltip("깜빡일 때 HP 바가 바뀌는 색")]
        [SerializeField] private Color blinkColor = new Color(1f, 0.45f, 0.5f);

        [Tooltip("1초에 깜빡이는 빠르기")]
        [SerializeField, Min(0.1f)] private float pulseSpeed = 5f;

        private Color hpStartColor;
        private Color vignetteColor;
        private bool warning;

        private void Awake()
        {
            if (hpFill != null)
                hpStartColor = hpFill.color;

            if (vignette != null)
            {
                vignetteColor = vignette.color;
                vignette.enabled = false;
            }
        }

        private void Update()
        {
            if (bridge == null || hpFill == null || vignette == null)
                return;

            UnitStats player = bridge.Bound;
            bool low = player != null && !player.IsDead && player.MaxHealth > 0 &&
                       (float)player.CurrentHealth / player.MaxHealth <= threshold;

            if (!low)
            {
                if (warning)
                    StopWarning();

                return;
            }

            warning = true;

            // 0 → 1 → 0 으로 반복
            float pulse = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) / 2f;

            hpFill.color = Color.Lerp(hpStartColor, blinkColor, pulse);

            Color color = vignetteColor;
            color.a *= Mathf.Lerp(0.6f, 1f, pulse);
            vignette.color = color;
            vignette.enabled = true;
        }

        private void StopWarning()
        {
            warning = false;
            hpFill.color = hpStartColor;
            vignette.color = vignetteColor;
            vignette.enabled = false;
        }

        // 컴포넌트를 끄면 원래 모습으로 되돌린다
        private void OnDisable()
        {
            if (warning && hpFill != null && vignette != null)
                StopWarning();
        }
    }
}
