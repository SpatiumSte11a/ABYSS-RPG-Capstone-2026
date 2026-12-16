using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 마우스를 올린 적(Target)과 전투 중 내 턴에 바로 공격할 수 있는 적(Attackable)을 찾아서 공개한다.
    // 화면에는 아무것도 그리지 않는다. 표시는 TargetMarkers(발밑 선택 표시)와 EnemyInfoTooltip(정보창)이 맡는다.
    // 적 체력바는 각 적의 UnitHealthBar 컴포넌트가 담당한다.
    [DefaultExecutionOrder(-5)] // 표시 컴포넌트보다 먼저 이번 프레임의 대상을 갱신한다.
    public sealed class TacticalOverlay : GridOverlayGraphic
    {
        // 지금 마우스를 올린, 화면에 보이는 살아 있는 적. 없으면 null
        public EnemyController Target { get; private set; }

        // 전투 중 내 턴에 지금 무기 사거리 안에 있어서 바로 공격할 수 있는, 화면에 보이는 적들
        public IReadOnlyList<EnemyController> Attackable => attackable;
        private readonly List<EnemyController> attackable = new();
        [SerializeField] private SkillPreview skillPreview;

        // 마우스를 올린, 화면에 보이는 칸 (적이 없어도). Alt 정보창의 소품 표시가 쓴다
        public bool HasHoverCell { get; private set; }
        public Vector3Int HoverCell { get; private set; }
        public PlayerController Player => player;
        public bool IsCellVisible(Vector3Int cell) => Visible(cell);
        public bool SelectingSkill => skillPreview != null && skillPreview.IsSelecting;

        protected override void LateUpdate()
        {
            base.LateUpdate();
            HasHoverCell = CanDraw && (SelectingSkill || !AbyssHUD.BlocksGameplayInput) &&
                TryGetHover(out Vector3Int hover) && Visible(hover) && SetHover(hover);
            Target = FindTarget();
            FindAttackable();
        }

        private bool SetHover(Vector3Int cell)
        {
            HoverCell = cell;
            return true;
        }

        private EnemyController FindTarget()
        {
            if (!CanDraw || (!SelectingSkill && AbyssHUD.BlocksGameplayInput)) return null;
            if (!TryGetHover(out var hover) || !Visible(hover)) return null;

            var enemy = EnemyController.GetEnemyAtCell(hover);
            if (enemy == null || !enemy.isActiveAndEnabled) return null;
            var stats = enemy.GetComponent<UnitStats>();
            if (stats == null || stats.IsDead) return null;
            return enemy;
        }

        private void FindAttackable()
        {
            attackable.Clear();
            if (!CanDraw || !IsReady() || (!SelectingSkill && !TurnManager.Instance.IsInCombat)) return;

            // 실제 공격(PlayerController)과 같은 사거리·같은 판정을 쓴다. 무기를 바꾸면 바로 따라간다.
            int range = SelectingSkill ? skillPreview.Range : player.GetAttackRange();

            foreach (var enemy in EnemyController.AllEnemies)
            {
                if (enemy == null || !enemy.isActiveAndEnabled) continue;
                if (SelectingSkill
                    ? !CombatSystem.IsInAttackRange(player.CurrentCell, enemy.CurrentCell, range)
                    : !player.CanBasicAttackCell(enemy.CurrentCell)) continue;
                if (Visible(enemy.CurrentCell) && (!SelectingSkill || skillPreview.CanTarget(enemy)))
                    attackable.Add(enemy);
            }
        }

        // 예전에는 여기서 Canvas 위에 빛나는 테두리를 그렸다. 지금은 TargetMarkers가 바닥에 표시한다.
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
        }

        private bool IsReady() => TurnManager.Instance.CanPlayerAct && !player.IsActing;
    }
}
