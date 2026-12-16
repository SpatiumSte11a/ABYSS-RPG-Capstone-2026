using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Abyss.UI
{
    // Hold Key(기본 왼쪽 Alt)를 누르고 있는 동안, 화면 안의 상자와 부술 수 있는 소품의 테두리를 밝게 깜빡인다.
    // 소품은 타일이라서, 같은 그림을 위에 한 장 더 겹쳐 놓고 Glow Material(Abyss/Sprite Edge Glow)로 가장자리 픽셀만 그린다.
    // 어떤 소품이 어디 있는지는 플레이어의 PlayerPropInteractor가 알려 주고(읽기만), 안개 속 칸은 표시하지 않는다.
    // 물건을 담는 상자에는 위에 이름(Chest Label, 한국어 "상자")을 띄운다.
    // 마우스를 올린 소품의 이름·상태는 EnemyInfoTooltip이 보여 준다.
    public sealed class PropHighlights : MonoBehaviour
    {
        [Tooltip("플레이어와 안개를 알려주는 TacticalOverlay. AbyssHUD 프리팹의 'Tactical Overlay'")]
        [SerializeField] private TacticalOverlay overlay;
        [Tooltip("가장자리만 그리는 머티리얼 (Assets/Materials/PropEdgeGlow.mat). 깜빡이는 속도와 가장 어두울 때 진하기도 여기서 고친다")]
        [SerializeField] private Material glowMaterial;
        [Tooltip("누르고 있는 동안만 보여줄 키. EnemyInfoTooltip과 같은 키를 쓴다")]
        [SerializeField] private Key holdKey = Key.LeftAlt;
        [SerializeField] private Color breakableColor = new Color(1f, 0.62f, 0.3f, 1f);
        [SerializeField] private Color chestColor = new Color(1f, 0.88f, 0.35f, 1f);
        [Tooltip("이미 연 상자")]
        [SerializeField] private Color openedChestColor = new Color(0.65f, 0.65f, 0.75f, 0.8f);
        [Header("Chest name")]
        [Tooltip("상자 위에 띄울 글자 프리팹 (Assets/Prefabs/FloatingText.prefab). 비우면 이름을 띄우지 않는다")]
        [SerializeField] private FloatingText namePrefab;
        [Tooltip("상자 위에 띄울 이름. 한국어 설정에서는 번역 파일의 글로 바뀐다")]
        [SerializeField] private string chestLabel = "Chest";
        [Tooltip("상자 그림 꼭대기와 이름 사이 간격 (월드 단위, 1픽셀 = 0.03125)")]
        [SerializeField] private float nameGap = 0.2f;

        [Tooltip("소품 목록을 다시 모으는 간격 (초). 부서지거나 열린 소품을 반영한다")]
        [SerializeField, Min(0.05f)] private float refreshInterval = 0.25f;
        [Tooltip("화면 밖으로 더 찾아볼 칸 수 (큰 소품이 화면 가장자리에 걸칠 때)")]
        [SerializeField, Min(0)] private int viewMargin = 2;

        private readonly List<SpriteRenderer> pool = new();
        private readonly List<FloatingText> names = new();
        private readonly Dictionary<Vector3Int, Vector3> chestTops = new();
        private readonly Dictionary<Vector3Int, bool> chestOpened = new();
        private readonly List<PlayerPropInteractor.PropOutline> outlines = new();
        private float nextRefresh;
        private bool showing;

        private void LateUpdate()
        {
            bool held = Keyboard.current != null && Keyboard.current[holdKey].isPressed;
            if (!held || overlay == null || glowMaterial == null || overlay.Player == null)
            {
                if (showing) Hide();
                return;
            }

            // 처음 누른 순간에 바로 모으고, 누르고 있는 동안은 간격마다 다시 모은다
            if (!showing || Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + refreshInterval;
                Refresh();
            }
        }

        private void Refresh()
        {
            showing = true;
            PlayerController player = overlay.Player;
            Camera camera = player.MovementCamera;
            Grid grid = player.MovementGrid;
            if (camera == null || grid == null || !player.TryGetComponent(out PlayerPropInteractor props))
            {
                Show(0);
                return;
            }

            props.CollectOutlines(ViewArea(camera, grid), outlines);
            chestTops.Clear();
            chestOpened.Clear();
            int used = 0;
            foreach (PlayerPropInteractor.PropOutline outline in outlines)
            {
                if (!overlay.IsCellVisible(outline.Cell)) continue;
                SpriteRenderer glow = Get(used++);
                glow.sprite = outline.Sprite;
                glow.transform.position = outline.Position;
                glow.transform.localScale = outline.Scale;
                glow.color = outline.Kind == PropInteractionKind.Chest
                    ? (outline.Opened ? openedChestColor : chestColor) : breakableColor;
                // 소품 타일맵 바로 위에 그린다
                if (outline.Map.TryGetComponent(out UnityEngine.Tilemaps.TilemapRenderer mapRenderer))
                {
                    glow.sortingLayerID = mapRenderer.sortingLayerID;
                    glow.sortingOrder = mapRenderer.sortingOrder + 1;
                }

                // 상자 하나에 이름 하나: 그 상자 그림들 중 가장 높은 곳 위에 띄운다
                if (outline.Kind == PropInteractionKind.Chest)
                {
                    float top = outline.Position.y + outline.Sprite.bounds.max.y * outline.Scale.y;
                    Vector3 at = new Vector3(outline.Position.x, top + nameGap, outline.Position.z);
                    if (!chestTops.TryGetValue(outline.Cell, out Vector3 previous) || at.y > previous.y)
                        chestTops[outline.Cell] = at;
                    chestOpened[outline.Cell] = outline.Opened;
                }
            }
            Show(used);
            ShowNames();
        }

        private void ShowNames()
        {
            int used = 0;
            if (namePrefab != null)
            {
                foreach (KeyValuePair<Vector3Int, Vector3> chest in chestTops)
                {
                    if (used == names.Count)
                        names.Add(Instantiate(namePrefab));   // 게임 세계에 둔다
                    FloatingText label = names[used++];
                    label.transform.position = chest.Value;
                    label.ShowPersistent(chestLabel, chestOpened[chest.Key] ? openedChestColor : chestColor);
                    label.gameObject.SetActive(true);
                }
            }
            for (int i = used; i < names.Count; i++)
            {
                if (names[i] != null)
                    names[i].gameObject.SetActive(false);
            }
        }

        // 카메라에 보이는 칸 범위 (+ 여유 칸)
        private BoundsInt ViewArea(Camera camera, Grid grid)
        {
            Vector3 min = camera.ViewportToWorldPoint(new Vector3(0f, 0f, 0f));
            Vector3 max = camera.ViewportToWorldPoint(new Vector3(1f, 1f, 0f));
            Vector3Int from = grid.WorldToCell(min) - new Vector3Int(viewMargin, viewMargin, 0);
            Vector3Int to = grid.WorldToCell(max) + new Vector3Int(viewMargin, viewMargin, 0);
            return new BoundsInt(from.x, from.y, 0, to.x - from.x + 1, to.y - from.y + 1, 1);
        }

        private SpriteRenderer Get(int index)
        {
            if (index < pool.Count)
                return pool[index];
            // HUD(화면 UI) 아래가 아니라 게임 세계에 둔다
            var glow = new GameObject("Prop Edge Glow").AddComponent<SpriteRenderer>();
            glow.sharedMaterial = glowMaterial;
            pool.Add(glow);
            return glow;
        }

        private void Show(int count)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null)
                    pool[i].enabled = i < count;
            }
        }

        private void Hide()
        {
            showing = false;
            Show(0);
            chestTops.Clear();
            ShowNames();
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            foreach (SpriteRenderer glow in pool)
            {
                if (glow != null)
                    Destroy(glow.gameObject);
            }
            foreach (FloatingText label in names)
            {
                if (label != null)
                    Destroy(label.gameObject);
            }
        }
    }
}
