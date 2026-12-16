using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Hold Key(기본 왼쪽 Alt)를 누르고 있는 동안, 마우스를 올린 적의 이름과 체력을 마우스 옆에 보여준다.
    // 적이 없는 칸이면 상자·부술 수 있는 소품의 이름과 상태(남은 타격 수, 열었는지)를 보여준다.
    // 평소에는 숨겨서 마우스 주변을 가리지 않는다.
    // 어떤 적에 마우스를 올렸는지는 TacticalOverlay가 찾은 결과(Target)를 그대로 쓴다.
    // 창의 모양은 AbyssHUD 프리팹의 'Enemy Info'에서 고친다.
    public sealed class EnemyInfoTooltip : MonoBehaviour
    {
        [Tooltip("마우스를 올린 적을 알려주는 TacticalOverlay. AbyssHUD 프리팹의 'Tactical Overlay'")]
        [SerializeField] private TacticalOverlay overlay;
        [SerializeField] private BossHealthDisplay bossHealthDisplay;

        [Tooltip("보여주고 숨길 툴팁 창. AbyssHUD 프리팹의 'Enemy Info'")]
        [SerializeField] private RectTransform panel;

        [Tooltip("이름과 체력을 쓸 글자. 'Enemy Info'의 자식 'Label'")]
        [SerializeField] private Text label;

        [Tooltip("마우스 위치에서 창을 띄울 거리 (화면 픽셀, 기준 해상도 1600x900)")]
        [SerializeField] private Vector2 offset = new Vector2(18f, 18f);

        [Tooltip("누르고 있는 동안만 정보를 보여줄 키. 오른쪽 Alt는 한국어 키보드에서 한/영 키라서 왼쪽 Alt를 쓴다")]
        [SerializeField] private Key holdKey = Key.LeftAlt;

        [Tooltip("부술 수 있는 소품 이름 색 (PropHighlights의 테두리 색과 맞춘다)")]
        [SerializeField] private Color breakableNameColor = new Color(1f, 0.62f, 0.3f, 1f);
        [Tooltip("상자 이름 색")]
        [SerializeField] private Color chestNameColor = new Color(1f, 0.88f, 0.35f, 1f);
        [Tooltip("마우스를 올린 소품의 상태를 다시 읽는 간격 (초). 때려서 남은 타격 수가 바뀐 것을 반영한다")]
        [SerializeField, Min(0.05f)] private float propRefreshInterval = 0.25f;

        private EnemyController shownEnemy;
        private bool hasPropCell;
        private Vector3Int propCell;
        private string propText;
        private float nextPropRead;
        private UnitStats shownStats;
        private string shownText;

        private void LateUpdate()
        {
            if (overlay == null || panel == null || label == null)
                return;

            EnemyController enemy = overlay.Target;
            bool held = Keyboard.current != null && Keyboard.current[holdKey].isPressed;

            // 적이 없는 칸: 상자·부술 수 있는 소품이면 그 정보를 보여준다
            if (held && enemy == null && Mouse.current != null && TryPropText(out string prop))
            {
                shownEnemy = null;
                ShowText(prop);
                return;
            }

            if (!held || enemy == null || Mouse.current == null)
            {
                if (panel.gameObject.activeSelf)
                    panel.gameObject.SetActive(false);

                shownEnemy = null;
                return;
            }

            // 다른 적으로 바뀔 때만 UnitStats를 다시 찾는다
            if (enemy != shownEnemy)
            {
                shownEnemy = enemy;
                shownStats = enemy.GetComponent<UnitStats>();
            }

            if (shownStats == null)
                return;

            string text = EnemyDisplayName(enemy) + "\nHP " + shownStats.CurrentHealth + " / " + shownStats.MaxHealth;
            ShowText(text);
        }

        private void ShowText(string text)
        {
            if (text != shownText)
            {
                shownText = text;
                label.text = text;
            }

            if (!panel.gameObject.activeSelf)
                panel.gameObject.SetActive(true);

            MoveNextToMouse();
        }

        // 마우스를 올린 칸의 소품 설명. 칸이 바뀌었거나 간격이 지났을 때만 다시 읽는다 (소품 찾기는 무겁다)
        private bool TryPropText(out string text)
        {
            text = null;
            PlayerController player = overlay.Player;
            if (!overlay.HasHoverCell || player == null || !player.TryGetComponent(out PlayerPropInteractor props))
            {
                hasPropCell = false;
                return false;
            }

            Vector3Int cell = overlay.HoverCell;
            if (!hasPropCell || cell != propCell || Time.unscaledTime >= nextPropRead)
            {
                hasPropCell = true;
                propCell = cell;
                nextPropRead = Time.unscaledTime + propRefreshInterval;
                propText = props.TryDescribe(cell, out PlayerPropInteractor.PropInfo info) ? PropText(info) : null;
            }

            text = propText;
            return text != null;
        }

        private string PropText(PlayerPropInteractor.PropInfo info)
        {
            bool chest = info.Kind == PropInteractionKind.Chest;
            string name = "<color=#" + ColorUtility.ToHtmlStringRGB(chest ? chestNameColor : breakableNameColor) + ">" +
                info.Name + "</color>";
            if (!chest)
                return name + "\nBreakable  " + info.HitsLeft + " / " + info.HitsTotal;
            return name + "\n" + (info.Opened ? "Opened" : "Click next to it to open");
        }

        private void MoveNextToMouse()
        {
            RectTransform area = (RectTransform)panel.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, Mouse.current.position.ReadValue(), null, out Vector2 mouse);

            Vector2 position = mouse + offset;

            // 화면 오른쪽이나 위쪽 밖으로 나가면 마우스 반대편에 띄운다
            if (position.x + panel.rect.width > area.rect.xMax)
                position.x = mouse.x - offset.x - panel.rect.width;

            if (position.y + panel.rect.height > area.rect.yMax)
                position.y = mouse.y - offset.y - panel.rect.height;

            panel.anchoredPosition = position;
        }

        // Keep prefab names stable and send the English display name through UITextLocalizer.
        private string EnemyDisplayName(EnemyController enemy)
        {
            if (enemy.IsPassiveTrainingTarget)
                return "Training Dummy";

            if (enemy.IsBoss && bossHealthDisplay != null)
                return bossHealthDisplay.BossName(enemy);

            string cleanName = enemy.name.Replace("(Clone)", "").Trim();
            if (cleanName.StartsWith("Arena_", System.StringComparison.Ordinal))
                cleanName = cleanName.Substring("Arena_".Length);

            string displayName = cleanName switch
            {
                "Gob2" => "Goblin Archer",
                "Dragon1" => "Dune Dragon",
                "Dragon2" => "Ashscale Dragon",
                "Dragon3" => "Ember Dragon",
                "Dragon4" => "Obsidian Dragon",
                "DragonBoss" => "Great Dragon",
                "LizardTrident" => "Trident Lizard",
                _ => null
            };
            if (displayName != null)
                return displayName;

            System.Text.StringBuilder result = new System.Text.StringBuilder();

            for (int i = 0; i < cleanName.Length; i++)
            {
                if (i > 0 && char.IsUpper(cleanName[i]) && !char.IsUpper(cleanName[i - 1]))
                    result.Append(' ');

                result.Append(cleanName[i]);
            }

            return result.ToString();
        }
    }
}
