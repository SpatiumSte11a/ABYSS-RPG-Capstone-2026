using System;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Informational reference tab. It does not grant skills or modify gameplay input.
    // It deliberately stays outside SkillTreeWindow's four class-specific skill tabs.
    public sealed class BasicSkillsTabView : MonoBehaviour
    {
        [SerializeField] private Button basicButton;
        [SerializeField] private Outline basicOutline;
        [SerializeField] private GameObject basicContent;
        [SerializeField] private Button[] classButtons = Array.Empty<Button>();
        [SerializeField] private GameObject[] classContents = Array.Empty<GameObject>();
        [SerializeField] private Outline[] classOutlines = Array.Empty<Outline>();
        [SerializeField] private Text tabLabel;
        [SerializeField] private Text trapLabel;
        [SerializeField] private Text weaponLabel;
        [SerializeField] private Button trapButton;
        [SerializeField] private Button weaponButton;
        [SerializeField] private Outline trapSelection;
        [SerializeField] private Outline weaponSelection;
        [SerializeField] private Text treeHeading;
        [SerializeField] private Text selectedName;
        [SerializeField] private Text selectedInfo;
        [SerializeField] private Image selectedIcon;
        [SerializeField] private Sprite trapSprite;
        [SerializeField] private Sprite weaponSprite;
        [SerializeField] private Button learnButton;

        [Header("Character passives (display only)")]
        [SerializeField] private UnitStatsUIBridge statsBridge;
        [SerializeField] private InventoryUIBridge tooltipOwner;
        [SerializeField] private Button[] traitButtons = Array.Empty<Button>();
        [SerializeField] private Text[] traitLabels = Array.Empty<Text>();
        [SerializeField] private Image[] traitImages = Array.Empty<Image>();
        [SerializeField] private Outline[] traitSelections = Array.Empty<Outline>();
        [SerializeField] private Sprite[] traitIcons = new Sprite[8];
        [SerializeField] private Text traitHeading;
        private PlayerClassDefinition shownCharacter;
        private bool traitTooltipVisible;

        private static readonly Color ActiveTabColor = new Color(0.73f, 0.55f, 1f);
        private static readonly Color InactiveTabColor = new Color(0.38f, 0.34f, 0.61f);
        private SkillTreeWindow skillWindow;
        private bool isBasicOpen;
        private int selectedEntry = -1;

        private void Awake()
        {
            HideLegacyShortcuts();
            skillWindow = GetComponent<SkillTreeWindow>();
            if (basicButton != null)
                basicButton.onClick.AddListener(OpenBasic);

            foreach (Button button in classButtons)
            {
                if (button != null)
                    button.onClick.AddListener(CloseBasic);
            }

            if (trapButton != null)
                trapButton.onClick.AddListener(() => SelectEntry(0));
            if (weaponButton != null)
                weaponButton.onClick.AddListener(() => SelectEntry(1));

            for (int i = 0; i < traitButtons.Length && i < 2; i++)
            {
                int index = i;
                if (traitButtons[i] != null) traitButtons[i].onClick.AddListener(() => SelectEntry(index + 2));
            }
            RefreshLanguage();
        }

        private void OnEnable()
        {
            Abyss.Localization.Changed += RefreshLanguage;
            CloseBasic();
        }

        private void OnDisable()
        {
            Abyss.Localization.Changed -= RefreshLanguage;
            CloseBasic();
        }

        private void OpenBasic()
        {
            if (skillWindow != null) skillWindow.HideTooltip();
            isBasicOpen = true;
            selectedEntry = -1;
            UpdateNodeSelection();

            foreach (GameObject content in classContents)
                if (content != null) content.SetActive(false);

            foreach (Outline outline in classOutlines)
                if (outline != null) outline.effectColor = InactiveTabColor;

            if (basicContent != null) basicContent.SetActive(true);
            if (basicOutline != null) basicOutline.effectColor = ActiveTabColor;
            if (learnButton != null) learnButton.gameObject.SetActive(false);
            if (selectedIcon != null) selectedIcon.enabled = false;

            RefreshLanguage();
        }

        private void HideLegacyShortcuts()
        {
            foreach (Button button in new[] { trapButton, weaponButton })
            {
                if (button == null) continue;
                foreach (Text text in button.GetComponentsInChildren<Text>(true))
                {
                    if (text == trapLabel || text == weaponLabel) continue;
                    if (text.name != "Shortcut (temporary text)") continue;
                    text.text = "";
                    text.gameObject.SetActive(false);
                }
            }
        }
        private void CloseBasic()
        {
            HideTraitTooltip();
            if (skillWindow != null) skillWindow.HideTooltip();
            if (basicContent != null) basicContent.SetActive(false);
            if (basicOutline != null) basicOutline.effectColor = InactiveTabColor;
            if (learnButton != null) learnButton.gameObject.SetActive(true);
            isBasicOpen = false;
            selectedEntry = -1;
            UpdateNodeSelection();
            // SkillTreeWindow updates regular tabs, selected details and outlines itself.
        }

        private void SelectEntry(int index)
        {
            if (!isBasicOpen) return;
            selectedEntry = index;
            UpdateNodeSelection();
            RefreshLanguage();
        }

        private void UpdateNodeSelection()
        {
            if (trapSelection != null) trapSelection.enabled = isBasicOpen && selectedEntry == 0;
            if (weaponSelection != null) weaponSelection.enabled = isBasicOpen && selectedEntry == 1;
            for (int i = 0; i < traitSelections.Length; i++)
                if (traitSelections[i] != null) traitSelections[i].enabled = isBasicOpen && selectedEntry == i + 2;
        }

        private static string T(string english) => Abyss.Localization.Translate(english);

        private void RefreshLanguage()
        {
            if (tabLabel != null) tabLabel.text = T("BASIC SKILLS");
            if (trapLabel != null) trapLabel.text = T("Trap Search") + "\n<size=9>[Q]</size>";
            if (weaponLabel != null) weaponLabel.text = T("Switch Weapons") + "\n<size=9>[R]</size>";
            RefreshTraitNodes();
            if (!isBasicOpen) return;

            if (treeHeading != null) treeHeading.text = T("BASIC SKILLS");
            if (selectedIcon != null)
            {
                selectedIcon.sprite = selectedEntry == 0 ? trapSprite : selectedEntry == 1 ? weaponSprite : TraitIcon(selectedEntry - 2);
                selectedIcon.enabled = selectedIcon.sprite != null;
                selectedIcon.color = Color.white;
            }
            if (selectedName == null || selectedInfo == null) return;

            switch (selectedEntry)
            {
                case 0:
                    selectedName.text = T("Trap Search");
                    selectedInfo.text = T("AVAILABLE BY DEFAULT") + "\n" +
                        T(TrapDescription);
                    break;
                case 1:
                    selectedName.text = T("Switch Weapons");
                    selectedInfo.text = T("AVAILABLE BY DEFAULT") + "\n" +
                        T(WeaponDescription);
                    break;
                case 2:
                case 3:
                    CharacterPresentation hero = CharacterPresentationCatalog.Get(CharacterDefinition);
                    selectedName.text = hero != null ? T(hero.traitNames[selectedEntry - 2]) : T("Basic Skills");
                    selectedInfo.text = hero != null ? T("CHARACTER PASSIVE") + "\n" + T(hero.traitDescriptions[selectedEntry - 2]) : "";
                    break;
                default:
                    selectedName.text = T("Basic Skills");
                    selectedInfo.text = T("These abilities are available from the start. Select a skill to see its controls.");
                    break;
            }
        }

        private PlayerClassDefinition CharacterDefinition
        {
            get
            {
                UnitStats player = statsBridge != null ? statsBridge.Bound : null;
                if (player != null) return player.TryGetComponent(out PlayerClassSetup setup) ? setup.Definition : null;
                return null;
            }
        }

        private Sprite TraitIcon(int index)
        {
            CharacterPresentation hero = CharacterPresentationCatalog.Get(CharacterDefinition);
            int offset = hero != null && index >= 0 && index < 2 ? hero.iconOffset + index : -1;
            return offset >= 0 && offset < traitIcons.Length ? traitIcons[offset] : null;
        }

        private void RefreshTraitNodes()
        {
            shownCharacter = CharacterDefinition;
            CharacterPresentation hero = CharacterPresentationCatalog.Get(shownCharacter);
            if (hero == null && selectedEntry >= 2) selectedEntry = -1;
            if (traitHeading != null) traitHeading.gameObject.SetActive(hero != null);
            for (int i = 0; i < traitButtons.Length; i++)
            {
                bool visible = hero != null && i < 2;
                if (traitButtons[i] != null) traitButtons[i].gameObject.SetActive(visible);
                if (!visible) continue;
                if (i < traitLabels.Length && traitLabels[i] != null)
                    traitLabels[i].text = T(hero.traitNames[i]) + "\n<size=9>" + T("PASSIVE") + "</size>";
                if (i < traitImages.Length && traitImages[i] != null)
                {
                    traitImages[i].sprite = TraitIcon(i);
                    traitImages[i].enabled = traitImages[i].sprite != null;
                }
            }
        }

        private const string TrapDescription = "Press Q to search within 3 tiles around you and reveal hidden traps. Uses one turn. Can be used on any map.";
        private const string WeaponDescription = "Equip a reserve weapon in the secondary weapon slot, then press R to swap your main and secondary weapons.";

        public void ShowTraitTooltip(int index, RectTransform anchor)
        {
            if (!isBasicOpen || tooltipOwner == null) return;
            if (index == -2 || index == -1)
            {
                string title = index == -2 ? "Trap Search" : "Switch Weapons";
                string description = index == -2 ? TrapDescription : WeaponDescription;
                tooltipOwner.ShowTooltipText(T(title) + "\n" + T("AVAILABLE BY DEFAULT") + "\n\n" + T(description), anchor, this);
                traitTooltipVisible = true;
                return;
            }
            CharacterPresentation hero = CharacterPresentationCatalog.Get(CharacterDefinition);
            if (!isBasicOpen || hero == null || index < 0 || index >= 2 || tooltipOwner == null) return;
            tooltipOwner.ShowTooltipText(T(hero.traitNames[index]) + "\n" + T("CHARACTER PASSIVE") + "\n\n" +
                T(hero.traitDescriptions[index]), anchor, this);
            traitTooltipVisible = true;
        }

        public void HideTraitTooltip()
        {
            if (traitTooltipVisible && tooltipOwner != null) tooltipOwner.HideTooltipFor(this);
            traitTooltipVisible = false;
        }

        private void LateUpdate()
        {
            // SkillTreeWindow can redraw its selected skill on cooldown/skill-point changes.
            // Keep informational details visible while our separate tab is open.
            if (!isBasicOpen) return;
            string heading = T("BASIC SKILLS");
            string name = selectedEntry == 0 ? T("Trap Search") :
                selectedEntry == 1 ? T("Switch Weapons") : selectedEntry >= 2 && selectedEntry < 4 && CharacterPresentationCatalog.Get(CharacterDefinition) is CharacterPresentation hero
                    ? T(hero.traitNames[selectedEntry - 2]) : T("Basic Skills");
            if (shownCharacter != CharacterDefinition || (treeHeading != null && treeHeading.text != heading) ||
                (selectedName != null && selectedName.text != name) ||
                (selectedIcon != null && selectedIcon.enabled != (selectedIcon.sprite != null)))
                RefreshLanguage();
        }
    }
}
