using System;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 새 게임 캐릭터 선택 창 (Prefabs/UI/ClassSelection). 화면 배치와 제목·소제목 같은 고정 문구는 프리팹에 저장돼 있고,
    // 이 컴포넌트는 PlayerClassDefinition 값(초상화·대기 동작·능력치·시작 무기)과 캐릭터 이름·출신·이야기·타고난 특성 문구를 채운다.
    // 화면 표시만 바뀌었다. 확정하면 지금처럼 PlayerClassDefinition을 넘기고, 특성 효과는 여기서 적용하지 않는다.
    // 창 열기/닫기, ESC, 씬 이동은 MainMenuUI가 맡는다. BACK은 아무것도 확정하지 않는다.
    public sealed class ClassSelectionWindow : MonoBehaviour
    {
        [Serializable]
        public struct ClassCard
        {
            public Button button;
            public Image portrait;
            public Image weaponIcon;
            public Text nameLabel;
            public Text weaponLabel;
            [Tooltip("고른 카드에만 켜지는 금색 테두리")]
            public GameObject selectedOutline;
        }

        [Serializable]
        public struct AttributeCell
        {
            public Text label;
            public Text value;
            [Tooltip("주 능력치 칸에만 켜지는 테두리")]
            public GameObject mainOutline;
        }

        [Serializable]
        public struct SkillRow
        {
            public Image icon;
            public Text nameLabel;
            public Text description;
        }

        [Tooltip("MainMenuUI가 이 창을 열고 닫을 때 쓰는 CanvasGroup (이 오브젝트)")]
        [SerializeField] private CanvasGroup panel;

        [Header("Classes (cards use the same order)")]
        [SerializeField] private PlayerClassDefinition[] classes = Array.Empty<PlayerClassDefinition>();
        [SerializeField] private ClassCard[] cards = Array.Empty<ClassCard>();

        [Header("Preview")]
        [Tooltip("캐릭터 이름")]
        [SerializeField] private Text classNameText;
        [Tooltip("짧은 출신 설명")]
        [SerializeField] private Text roleText;
        [SerializeField] private Image portraitImage;
        [SerializeField] private Image previewImage;
        [SerializeField] private UISpriteAnimator previewAnimator;
        [Tooltip("배경 이야기")]
        [SerializeField] private Text descriptionText;
        [Tooltip("더 쓰지 않는다. 연결돼 있으면 비워 둔다")]
        [SerializeField] private Text playstyleText;

        [Header("Details")]
        [Tooltip("STR, AGI, VIT, WIS, PER 순서")]
        [SerializeField] private AttributeCell[] attributeCells = Array.Empty<AttributeCell>();
        [SerializeField] private Image weaponIconImage;
        [SerializeField] private Text weaponNameText;
        [SerializeField] private Text weaponStatsText;
        [Tooltip("앞의 두 칸에 타고난 특성 두 개를 보여 준다. 남는 칸은 비운다")]
        [SerializeField] private SkillRow[] skillRows = Array.Empty<SkillRow>();

        [Header("Buttons")]
        [SerializeField] private Button backButton;
        [SerializeField] private Button confirmButton;
        [Tooltip("START DEMO: plays the chosen class's prologue, then the Showcase hub. Optional")]
        [SerializeField] private Button demoButton;
        [Tooltip("데이터가 비었을 때 이유를 보여 줄 문구")]
        [SerializeField] private Text messageText;

        [Header("Colors")]
        [SerializeField] private Color baseValueColor = new Color(0.79f, 0.74f, 0.66f);
        [Tooltip("기본값 10보다 높은 능력치")]
        [SerializeField] private Color bonusValueColor = new Color(0.98f, 0.8f, 0.38f);
        [SerializeField] private Color labelColor = new Color(0.55f, 0.58f, 0.76f);
        [SerializeField] private Color mainLabelColor = new Color(0.98f, 0.8f, 0.38f);

        [Header("Innate trait icons (optional)")]
        [Tooltip("캐릭터마다 두 칸: Aldric 0-1, Gareth 2-3, Elias 4-5, Raven 6-7. 비우면 아이콘을 숨긴다")]
        [SerializeField] private Sprite[] traitIcons = new Sprite[TraitsPerCharacter * 4];

        private const int TraitsPerCharacter = 2;

        private static readonly AttributeType[] AttributeOrder =
            { AttributeType.STR, AttributeType.AGI, AttributeType.VIT, AttributeType.WIS, AttributeType.PER };

        // 선택 화면에만 쓰는 캐릭터 문구. 특성 효과는 아직 게임에 적용되지 않는다
        private Action<PlayerClassDefinition> confirmed;
        private Action<PlayerClassDefinition> demoStarted;
        private Action back;
        private int selectedIndex = -1;
        private bool listenersAdded;

        public CanvasGroup Panel => panel;
        public PlayerClassDefinition Current => IsValidIndex(selectedIndex) ? classes[selectedIndex] : null;

        // 지금 고른 카드 (창을 열 때 포커스를 줄 곳)
        public Selectable SelectedCard => selectedIndex >= 0 && selectedIndex < cards.Length
            ? cards[selectedIndex].button
            : backButton;

        // MainMenuUI.Awake에서 호출한다. 프리팹이 씬의 MainMenuUI를 직접 참조하지 않게 콜백으로 받는다.
        // 다시 호출하면 콜백만 바꾸고 버튼 리스너는 한 번만 붙인다
        public void Initialize(Action<PlayerClassDefinition> onConfirmed, Action onBack,
            Action<PlayerClassDefinition> onDemo = null)
        {
            confirmed = onConfirmed;
            back = onBack;
            demoStarted = onDemo;

            for (int i = 0; i < cards.Length; i++)
                FillCard(cards[i], i < classes.Length ? classes[i] : null);

            if (listenersAdded)
                return;
            listenersAdded = true;

            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                if (cards[i].button != null)
                    cards[i].button.onClick.AddListener(() => Select(index));
            }

            // 리스너는 필드를 호출 시점에 읽으므로 나중에 바뀐 콜백도 그대로 쓴다
            if (backButton != null)
                backButton.onClick.AddListener(() => back?.Invoke());
            if (confirmButton != null)
                confirmButton.onClick.AddListener(Confirm);
            if (demoButton != null)
                demoButton.onClick.AddListener(StartDemo);
        }

        // 창을 열 때마다 호출한다. 이번 실행에서 이미 시작한 클래스가 있으면 그것을, 없으면 첫 클래스를 보여 준다
        public void Open(PlayerClassDefinition preferred)
        {
            int index = preferred != null ? Array.IndexOf(classes, preferred) : -1;
            Select(index >= 0 ? index : 0);
        }

        public void Select(int index)
        {
            selectedIndex = index;

            for (int i = 0; i < cards.Length; i++)
                if (cards[i].selectedOutline != null)
                    cards[i].selectedOutline.SetActive(i == index);

            PlayerClassDefinition definition = Current;
            bool complete = definition != null && definition.IsComplete;
            if (confirmButton != null)
                confirmButton.interactable = complete;
            if (demoButton != null)
                demoButton.interactable = complete;
            SetText(messageText, definition == null ? "NO CHARACTER DATA" : complete ? string.Empty : "CHARACTER DATA IS INCOMPLETE");

            if (definition != null)
                ShowDetails(definition);
        }

        private void Confirm()
        {
            PlayerClassDefinition definition = Current;
            if (definition != null && definition.IsComplete)
                confirmed?.Invoke(definition);
        }

        private void StartDemo()
        {
            PlayerClassDefinition definition = Current;
            if (definition != null && definition.IsComplete)
                demoStarted?.Invoke(definition);
        }

        private void FillCard(ClassCard card, PlayerClassDefinition definition)
        {
            if (definition == null)
            {
                if (card.button != null)
                    card.button.interactable = false;
                return;
            }

            CharacterPresentation character = CharacterPresentationCatalog.Get(definition);
            SetSprite(card.portrait, definition.portrait);
            SetSprite(card.weaponIcon, definition.startingWeapon != null ? definition.startingWeapon.icon : null);
            SetText(card.nameLabel, Upper(character != null ? character.name : definition.displayName));
            SetText(card.weaponLabel, definition.startingWeapon != null ? definition.startingWeapon.DisplayName : "NO WEAPON");
        }

        private void ShowDetails(PlayerClassDefinition definition)
        {
            CharacterPresentation character = CharacterPresentationCatalog.Get(definition);
            SetText(classNameText, Upper(character != null ? character.name : definition.displayName));
            SetText(roleText, Upper(character != null ? character.origin : definition.role));
            SetText(descriptionText, character != null ? character.story : definition.description);
            SetText(playstyleText, string.Empty);
            SetSprite(portraitImage, definition.portrait);

            if (previewAnimator != null)
                previewAnimator.frames = definition.previewFrames;
            Sprite firstFrame = definition.previewFrames != null && definition.previewFrames.Length > 0
                ? definition.previewFrames[0]
                : null;
            SetSprite(previewImage, firstFrame);

            for (int i = 0; i < attributeCells.Length && i < AttributeOrder.Length; i++)
                ShowAttribute(attributeCells[i], AttributeOrder[i], definition);

            ShowWeapon(definition.startingWeapon);

            for (int i = 0; i < skillRows.Length; i++)
                ShowTrait(skillRows[i], character, i);
        }

        private void ShowAttribute(AttributeCell cell, AttributeType type, PlayerClassDefinition definition)
        {
            int value = definition.GetAttribute(type);
            bool main = type == definition.mainAttribute;

            SetText(cell.value, value.ToString());
            if (cell.value != null)
                cell.value.color = value > 10 ? bonusValueColor : baseValueColor;
            if (cell.label != null)
            {
                cell.label.color = main ? mainLabelColor : labelColor;
                cell.label.fontStyle = main ? FontStyle.Bold : FontStyle.Normal;
            }
            if (cell.mainOutline != null)
                cell.mainOutline.SetActive(main);
        }

        private void ShowWeapon(ItemData weapon)
        {
            EquipmentItemData stats = weapon != null ? weapon.equipment : null;
            SetSprite(weaponIconImage, weapon != null ? weapon.icon : null);
            SetText(weaponNameText, weapon != null ? Upper(weapon.DisplayName) : "NO WEAPON");

            if (stats == null)
            {
                SetText(weaponStatsText, string.Empty);
                return;
            }

            string bonus = stats.attributeBonus > 0 ? $"   +{stats.attributeBonus} {stats.bonusAttribute}" : string.Empty;
            SetText(weaponStatsText, $"DMG {stats.baseDamage}   RANGE {stats.attackRange}{bonus}");
        }

        // 특성 칸은 두 개뿐이다. 그 뒤 칸이나 문구가 없는 캐릭터는 비워 둔다
        private void ShowTrait(SkillRow row, CharacterPresentation character, int traitIndex)
        {
            bool hasTrait = character != null && traitIndex < TraitsPerCharacter;
            int iconIndex = hasTrait ? character.iconOffset + traitIndex : -1;
            Sprite icon = traitIcons != null && iconIndex >= 0 && iconIndex < traitIcons.Length
                ? traitIcons[iconIndex]
                : null;

            SetSprite(row.icon, icon);
            SetText(row.nameLabel, hasTrait ? Upper(character.traitNames[traitIndex]) : string.Empty);
            SetText(row.description, hasTrait ? character.traitDescriptions[traitIndex] : string.Empty);
        }

        private bool IsValidIndex(int index) => index >= 0 && index < classes.Length && classes[index] != null;

        private static string Upper(string text) => string.IsNullOrEmpty(text) ? string.Empty : text.ToUpperInvariant();

        private static void SetText(Text target, string text)
        {
            if (target != null)
                target.text = text ?? string.Empty;
        }

        // 그림이 없으면 흰 사각형 대신 칸을 숨긴다
        private static void SetSprite(Image target, Sprite sprite)
        {
            if (target == null)
                return;
            target.sprite = sprite;
            target.enabled = sprite != null;
        }
    }
}
