using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 창 안의 캐릭터 그림과 클래스 이름을 HUD에 연결된 실제 플레이어(UnitStatsUIBridge.Bound)에서 읽어 보여준다.
    //  - 장비창: 출신 외형과 무기 자세가 그대로 보이도록 플레이어의 현재 그림을 복사한다.
    //  - STATS 창: 클래스 초상화와 클래스 이름. 클래스 없이 시작했으면 현재 그림을 쓰고 클래스는 "—"로 둔다.
    // 창이 켜져 있을 때만 돈다. 그림은 Animator가 바꾸는 값이라 변경 이벤트가 없고,
    // 클래스는 연결 뒤(PlayerPersistence.Start)에 정해지므로 값을 저장해 두지 않고 플레이어에서 다시 읽는다.
    public sealed class PlayerPortraitView : MonoBehaviour
    {
        [Tooltip("HUD 루트의 UnitStatsUIBridge")]
        [SerializeField] private UnitStatsUIBridge statsBridge;

        [Tooltip("그림을 넣을 Image")]
        [SerializeField] private Image picture;

        [Tooltip("켜면 클래스 초상화를 먼저 쓴다 (STATS 창). 끄면 플레이어의 현재 그림만 쓴다 (장비창)")]
        [SerializeField] private bool preferClassPortrait;

        [Tooltip("캐릭터 이름. 비워 두면 글자는 바꾸지 않는다")]
        [SerializeField] private Text identityText;

        private UnitStats player;
        private PlayerPersistence persistence;
        private PlayerClassSetup classSetup;
        private PlayerAppearance appearance;

        // 창을 여는 첫 화면부터 이전 플레이어의 그림이 보이지 않게 한다
        private void OnEnable()
        {
            Refresh();
        }

        private void LateUpdate()
        {
            Refresh();
        }

        private void Refresh()
        {
            CachePlayer();

            // 시작 데이터를 넣기 전의 플레이어는 아직 프리팹 기본 외형이므로 보여주지 않는다
            bool ready = player != null && (persistence == null || persistence.IsRestored);
            PlayerClassDefinition definition = ready && classSetup != null ? classSetup.Definition : null;

            Sprite sprite = preferClassPortrait && definition != null ? definition.portrait : null;
            if (sprite == null && ready && appearance != null)
                sprite = appearance.CurrentSprite;

            if (picture != null)
            {
                picture.sprite = sprite;
                picture.enabled = sprite != null;
            }

            RefreshIdentity(definition);
        }

        // 플레이어가 바뀔 때만 컴포넌트를 찾는다
        private void CachePlayer()
        {
            UnitStats current = statsBridge != null ? statsBridge.Bound : null;
            if (ReferenceEquals(current, player))
                return;

            player = current;
            persistence = player != null ? player.GetComponent<PlayerPersistence>() : null;
            classSetup = player != null ? player.GetComponent<PlayerClassSetup>() : null;
            appearance = player != null ? player.GetComponent<PlayerAppearance>() : null;
        }

        // Read the selected character identity from the bound player, including loaded games.
        private void RefreshIdentity(PlayerClassDefinition definition)
        {
            CharacterPresentation character = CharacterPresentationCatalog.Get(definition);
            string characterName = character != null ? Abyss.Localization.Translate(character.name) : "—";
            string identity = Abyss.Localization.Translate("Name") + " : " + characterName;
            if (character != null) identity += "\n" + Abyss.Localization.Translate(character.epithet);
            if (identityText == null || identityText.text == identity) return;
            identityText.text = identity;
        }
    }
}
