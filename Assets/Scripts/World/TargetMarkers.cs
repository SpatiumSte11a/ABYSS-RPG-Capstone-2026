using System.Collections.Generic;
using UnityEngine;

namespace Abyss.UI
{
    // 적의 발밑에 선택 표시를 그린다.
    //  - 전투 중 내 턴에 바로 공격할 수 있는 적: Attackable Color (빨강)
    //  - 마우스를 올린 적 (공격할 수 없을 때): Hover Color (주황)
    // 월드 공간(Sorting Layer World)에 그려서 바닥 위, 유닛 그림 아래에 보인다.
    // 어떤 적인지는 TacticalOverlay가 찾은 결과(Target, Attackable)를 그대로 쓴다.
    // 표시 모양(그림, 크기, 그리는 순서)은 Marker Prefab에서 고친다.
    public sealed class TargetMarkers : MonoBehaviour
    {
        [Tooltip("마우스를 올린 적과 공격 가능한 적을 알려주는 TacticalOverlay. AbyssHUD 프리팹의 'Tactical Overlay'")]
        [SerializeField] private TacticalOverlay overlay;

        [Tooltip("적 발밑에 띄울 표시 프리팹 (Assets/Prefabs/TargetMarker.prefab)")]
        [SerializeField] private MeshRenderer markerPrefab;

        [Tooltip("마우스를 올린 적의 표시 색")]
        [SerializeField] private Color hoverColor = new Color(1f, .7f, .2f, .85f);

        [Tooltip("전투 중 내 턴에 바로 공격할 수 있는 적의 표시 색")]
        [SerializeField] private Color attackableColor = new Color(1f, .3f, .3f, .85f);

        private readonly List<MeshRenderer> pool = new();
        private MaterialPropertyBlock hoverProperties;
        private MaterialPropertyBlock attackableProperties;
        private int used;

        private void Awake()
        {
            hoverProperties = new MaterialPropertyBlock();
            attackableProperties = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (overlay == null || !overlay.isActiveAndEnabled || markerPrefab == null)
            {
                HideMarkers();
                return;
            }

            hoverProperties.SetColor("_Color", hoverColor);
            attackableProperties.SetColor("_Color", attackableColor);
            used = 0;

            IReadOnlyList<EnemyController> attackable = overlay.Attackable;

            foreach (EnemyController enemy in attackable)
                Show(enemy, attackableProperties);

            // 마우스를 올린 적이 공격 가능한 적이면 이미 빨간 표시가 있으므로 주황은 띄우지 않는다
            EnemyController target = overlay.Target;

            if (target != null && !overlay.SelectingSkill && !Contains(attackable, target))
                Show(target, hoverProperties);

            // 남는 표시는 숨긴다
            for (int i = used; i < pool.Count; i++)
                pool[i].enabled = false;
        }

        private void Show(EnemyController enemy, MaterialPropertyBlock properties)
        {
            if (enemy == null || !enemy.isActiveAndEnabled)
                return;

            var stats = enemy.GetComponent<UnitStats>();
            if (stats == null || stats.IsDead)
                return;

            if (used == pool.Count)
                pool.Add(Instantiate(markerPrefab));   // HUD(화면 UI) 아래가 아니라 게임 세계에 둔다

            MeshRenderer marker = pool[used];
            used++;

            marker.transform.position = enemy.transform.position;
            // 여러 칸을 차지하는 큰 적(EnemyFootprint, 2x2 등)은 차지한 칸 전체를 감싸게 키운다 (몸 위치는 그 칸들의 가운데)
            int size = enemy.TryGetComponent(out EnemyFootprint footprint) ? footprint.Size : 1;
            marker.transform.localScale = markerPrefab.transform.localScale * size;
            marker.SetPropertyBlock(properties);
            marker.enabled = true;
        }

        private static bool Contains(IReadOnlyList<EnemyController> enemies, EnemyController enemy)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == enemy)
                    return true;
            }

            return false;
        }

        private void OnDisable() => HideMarkers();

        private void HideMarkers()
        {
            foreach (MeshRenderer marker in pool)
            {
                if (marker != null)
                    marker.enabled = false;
            }
        }

        private void OnDestroy()
        {
            foreach (MeshRenderer marker in pool)
            {
                if (marker != null)
                    Destroy(marker.gameObject);
            }
        }
    }
}
