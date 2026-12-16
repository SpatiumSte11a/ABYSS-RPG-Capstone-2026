using Abyss.UI;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// 발소리 확인용 씬(FootstepTest)의 안내 패널. 실제 게임에서는 쓰지 않는다.
//  - 플레이어가 지금 밟고 있는 바닥 재질과, 그 칸에서 나는 발소리 이름을 보여 준다.
//  - 버튼(이름 = SfxId)을 누르면 그 발소리를 걷지 않고 바로 들을 수 있다.
// 판정은 게임과 같은 MapCatalog(타일 시트 → 바닥 재질)를 쓴다. 패널 모양은 씬의 FootstepTest/Canvas에서 고친다.
// F6으로 패널을 숨기거나 다시 보인다.
public sealed class FootstepTestDisplay : MonoBehaviour
{
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private MapCatalog mapCatalog;
    [SerializeField] private GameObject panel;
    [SerializeField] private GraphicRaycaster raycaster;
    [Tooltip("지금 밟은 바닥과 발소리를 보여 줄 글자")]
    [SerializeField] private Text currentText;
    [Tooltip("누르면 발소리를 바로 내는 버튼 (버튼 이름 = SfxId)")]
    [SerializeField] private Button[] footstepButtons = System.Array.Empty<Button>();

    private void Awake()
    {
        foreach (Button button in footstepButtons)
        {
            if (button == null || !System.Enum.TryParse(button.name, out SfxId id)) continue;
            button.onClick.AddListener(() => GameSfx.PlayUi(id));
        }
    }

    // 패널을 눌러도 땅 클릭(이동)으로 새지 않게 HUD에 알린다
    private void OnEnable() => AbyssHUD.AddPointerBlocker(raycaster);

    private void OnDisable() => AbyssHUD.RemovePointerBlocker(raycaster);

    private void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.f6Key.wasPressedThisFrame && panel != null)
            panel.SetActive(!panel.activeSelf);

        if (currentText == null) return;
        PlayerController player = entitySpawner != null ? entitySpawner.CurrentPlayer : null;
        Tilemap floor = player != null ? player.MovementFloor : null;
        if (floor == null || mapCatalog == null)
        {
            currentText.text = "Waiting for the player...";
            return;
        }

        Sprite sprite = floor.GetSprite(floor.WorldToCell(player.transform.position));
        if (mapCatalog.TryGetTileGround(sprite, out MapCatalog.Ground ground))
            currentText.text = $"Floor: {ground.ToString().ToUpperInvariant()}\nSound: {GameSfx.FootstepOf(ground)}";
        else
            currentText.text = "Floor: unknown tile\nSound: map default";
    }
}
