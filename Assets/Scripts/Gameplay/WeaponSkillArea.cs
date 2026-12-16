using System;

using System.Collections.Generic;

using Abyss.UI;

using UnityEngine;



// 무기 스킬의 선택 가능 칸과 영향 칸. 마우스 표시, 연출 위치, 실제 피해가 이 결과 하나를 공유한다.

// visible이 null이면 모든 칸을 보이는 칸으로 본다(편집 모드 검사용).

public static class WeaponSkillArea

{

    // 오른쪽부터 반시계 방향. 인덱스 ±1이 45도 회전이다.

    private static readonly Vector3Int[] Directions =

    {

        new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(-1, 1, 0),

        new(-1, 0, 0), new(-1, -1, 0), new(0, -1, 0), new(1, -1, 0)

    };



    // 가로·세로·정대각선 위의 칸이면 8방향 단위 벡터, 아니면 zero

    public static Vector3Int Direction(Vector3Int from, Vector3Int to)

    {

        Vector3Int delta = to - from;

        delta.z = 0;

        if (delta == Vector3Int.zero) return Vector3Int.zero;

        int ax = Mathf.Abs(delta.x), ay = Mathf.Abs(delta.y);

        if (ax != 0 && ay != 0 && ax != ay) return Vector3Int.zero;

        return new Vector3Int(Math.Sign(delta.x), Math.Sign(delta.y), 0);

    }



    public static Vector3Int Rotate(Vector3Int direction, int steps)

    {

        int index = Array.IndexOf(Directions, direction);

        return index < 0 ? Vector3Int.zero : Directions[((index + steps) % 8 + 8) % 8];

    }



    // 사거리가 정해진 궁수 스킬은 Long Draw(+칸)를 한 번 더한다. 사거리 0(무기 사거리)은 GetAttackRange가 이미 한 번 더한다.

    public static int Range(UISkillData skill, PlayerController player)

    {

        WeaponSkillShape shape = skill.weaponSkill.shape;

        if (shape == WeaponSkillShape.FrontArc || shape == WeaponSkillShape.Around) return 1;

        return skill.range > 0 ? skill.range + RangeBonus(skill, player) : player.GetAttackRange();

    }



    private static int RangeBonus(UISkillData skill, PlayerController player) =>

        skill.skillClass == SkillClass.Archer && skill.weaponSkill.extra != WeaponSkillExtra.SmokeLeap && player.TryGetComponent(out SkillCombatEffects effects)

            ? effects.WeaponPassiveBonus(SkillPassive.WeaponRange) : 0;



    private static bool Open(PlayerController player, Vector3Int cell, Func<Vector3Int, bool> visible) =>

        player.IsFloorTile(cell) && !player.IsWallTile(cell) && (visible == null || visible(cell));



    private static bool HasLivingEnemy(Vector3Int cell)

    {

        EnemyController enemy = EnemyController.GetEnemyAtCell(cell);

        return enemy != null && enemy.TryGetComponent(out UnitStats stats) && !stats.IsDead;

    }



    // 이 칸을 클릭해서 스킬을 쓸 수 있는가

    public static bool CanSelect(UISkillData skill, PlayerController player, Vector3Int cell, Func<Vector3Int, bool> visible)

    {

        if (skill == null || !skill.IsWeaponSkill || player == null) return false;

        if (skill.weaponSkill.IsRogueUtility && skill.weaponSkill.MovesCaster)
            return Open(player, cell, visible) && CombatSystem.IsInAttackRange(player.CurrentCell, cell, Range(skill, player)) &&
                player.HasFireLineOfSight(player.CurrentCell, cell) &&
                (skill.weaponSkill.extra == WeaponSkillExtra.EvasiveStep || HasLivingEnemy(cell)) &&
                SkillMovement.TryRoguePath(skill, player, cell, out _);

        if (skill.weaponSkill.extra == WeaponSkillExtra.SmokeLeap)
            return (visible == null || visible(cell)) && SkillMovement.CanSmokeLeap(player, cell, skill.weaponSkill.moveSteps);

        Vector3Int origin = player.CurrentCell;

        int range = Range(skill, player);

        switch (skill.weaponSkill.shape)

        {

            case WeaponSkillShape.Single:

            case WeaponSkillShape.Chain:

                if (skill.weaponSkill.warriorAction == WarriorSkillAction.ShieldCharge)
                    return !WarriorBuffStatus.HoldsInPlace(player) && Open(player, cell, visible) &&
                        SkillMovement.TryPlanShieldCharge(player, cell, 3, out _) && player.HasFireLineOfSight(origin, cell);

                // Ctrl 수동 공격: 단일 대상(연쇄 제외)은 적이 없는 칸도 고를 수 있다
                bool manual = skill.weaponSkill.shape == WeaponSkillShape.Single && ManualAttack.IsHeld;
                return Open(player, cell, visible) && (HasLivingEnemy(cell) || manual) &&

                    CombatSystem.IsInAttackRange(origin, cell, range) && player.HasFireLineOfSight(origin, cell);

            case WeaponSkillShape.GroundArea:

                return Open(player, cell, visible) &&

                    CombatSystem.IsInAttackRange(origin, cell, range) && player.HasFireLineOfSight(origin, cell);

            case WeaponSkillShape.Around:

                return cell == origin || (CombatSystem.IsInAttackRange(origin, cell, 1) && Open(player, cell, visible));

            case WeaponSkillShape.Cross:
                return Mathf.Abs(cell.x - origin.x) + Mathf.Abs(cell.y - origin.y) == 1 && cell.z == origin.z &&
                    Open(player, cell, visible) && player.HasFireLineOfSight(origin, cell);

            case WeaponSkillShape.FrontArc:

            case WeaponSkillShape.Line:

            case WeaponSkillShape.Fan:

                // 고른 칸 자체가 실제 영향 칸에 들어갈 때만 유효하다. 벽 너머 칸은 고를 수 없다.

                return Direction(origin, cell) != Vector3Int.zero &&

                    CombatSystem.IsInAttackRange(origin, cell, range) &&

                    AffectedCells(skill, player, cell, visible).Contains(cell);

        }

        return false;

    }



    // 사거리 표시용. 단일 대상은 적이 없는 칸도 사거리로 보여주고, 나머지는 고를 수 있는 칸과 같다.

    public static bool InReach(UISkillData skill, PlayerController player, Vector3Int cell, Func<Vector3Int, bool> visible)

    {

        if (skill == null || !skill.IsWeaponSkill || player == null) return false;

        if (skill.weaponSkill.warriorAction == WarriorSkillAction.ShieldCharge) return CanSelect(skill, player, cell, visible);

        WeaponSkillShape shape = skill.weaponSkill.shape;

        if (shape != WeaponSkillShape.Single && shape != WeaponSkillShape.Chain) return CanSelect(skill, player, cell, visible);

        return Open(player, cell, visible) && CombatSystem.IsInAttackRange(player.CurrentCell, cell, Range(skill, player)) &&

            player.HasFireLineOfSight(player.CurrentCell, cell);

    }



    // 스킬이 실제로 닿는 칸. 벽·바닥 밖·안 보이는 칸은 빠진다.

    public static List<Vector3Int> AffectedCells(UISkillData skill, PlayerController player, Vector3Int selected, Func<Vector3Int, bool> visible)

    {

        var cells = new List<Vector3Int>();

        if (skill == null || !skill.IsWeaponSkill || player == null) return cells;

        Vector3Int origin = player.CurrentCell;

        Vector3Int direction = Direction(origin, selected);

        switch (skill.weaponSkill.shape)

        {

            case WeaponSkillShape.Single:

                if (Open(player, selected, visible)) cells.Add(selected);

                break;

            case WeaponSkillShape.Cross:

                if (Mathf.Abs(selected.x - origin.x) + Mathf.Abs(selected.y - origin.y) != 1 || selected.z != origin.z) break;

                Vector3Int center = selected;

                if (!Open(player, center, visible)) break;

                foreach (Vector3Int crossOffset in new[] { Vector3Int.zero, Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down })

                {

                    Vector3Int crossCell = center + crossOffset;

                    if (crossCell != origin && Open(player, crossCell, visible) && player.HasFireLineOfSight(origin, crossCell)) cells.Add(crossCell);

                }

                break;

            case WeaponSkillShape.FrontArc:

                if (direction == Vector3Int.zero) break;

                for (int step = -1; step <= 1; step++)

                {

                    Vector3Int cell = origin + Rotate(direction, step);

                    if (Open(player, cell, visible)) cells.Add(cell);

                }

                break;

            case WeaponSkillShape.Line:

                if (direction == Vector3Int.zero) break;

                for (int i = 1; i <= Range(skill, player); i++)

                {

                    Vector3Int cell = origin + direction * i;

                    if (!Open(player, cell, visible)) break;

                    cells.Add(cell);

                }

                break;

            case WeaponSkillShape.Around:

                foreach (Vector3Int offset in Directions)

                    if (Open(player, origin + offset, visible)) cells.Add(origin + offset);

                break;

            case WeaponSkillShape.Fan:

                if (direction == Vector3Int.zero) break;

                // 가운데 줄기와 양옆 45도 줄기. 줄기는 서로 겹치지 않아서 적은 많아야 한 번 들어간다

                for (int step = -1; step <= 1; step++)

                    AddRay(cells, skill, player, Rotate(direction, step), visible);

                break;

            case WeaponSkillShape.GroundArea:

                int radius = Mathf.Max(0, skill.areaRadius);

                for (int y = -radius; y <= radius; y++)

                    for (int x = -radius; x <= radius; x++)

                    {

                        Vector3Int cell = selected + new Vector3Int(x, y, 0);

                        if (Open(player, cell, visible) && player.HasFireLineOfSight(selected, cell)) cells.Add(cell);

                    }

                break;

            case WeaponSkillShape.Chain:

                // 첫 대상은 고를 수 있는 적일 때만(사거리·Long Draw 한 번·시야). 칸 순서가 곧 화살이 튕기는 순서다

                if (CanSelect(skill, player, selected, visible)) AddChain(cells, skill.weaponSkill, player, selected, visible);

                break;

        }

        return cells;

    }



    // 튕기는 화살 경로: 직전 대상에서 chainJumpRange칸 안, 벽에 막히지 않고 보이는 살아 있는 적 중 가장 가까운 적.

    // 거리가 같으면 x, 다음 y가 작은 칸. 같은 적은 다시 넣지 않고 시전자 칸은 넣지 않는다. 최대 chainTargets명

    private static void AddChain(List<Vector3Int> cells, WeaponSkillSettings settings, PlayerController player, Vector3Int first, Func<Vector3Int, bool> visible)

    {

        var hit = new List<EnemyController> { EnemyController.GetEnemyAtCell(first) };

        cells.Add(first);

        Vector3Int previous = first;

        int jump = Mathf.Max(1, settings.chainJumpRange);

        while (cells.Count < settings.chainTargets)

        {

            Vector3Int? next = null;

            for (int x = -jump; x <= jump; x++)

                for (int y = -jump; y <= jump; y++)

                {

                    Vector3Int cell = previous + new Vector3Int(x, y, 0);

                    if (cell == previous || cell == player.CurrentCell || !Open(player, cell, visible) || !HasLivingEnemy(cell)) continue;

                    if (hit.Contains(EnemyController.GetEnemyAtCell(cell)) || !player.HasFireLineOfSight(previous, cell)) continue;

                    // x, y 오름차순으로 훑으므로 거리가 더 짧을 때만 바꾸면 같은 거리에서는 x·y가 작은 칸이 남는다

                    if (next == null || EnemyController.GridDistance(previous, cell) < EnemyController.GridDistance(previous, next.Value))

                        next = cell;

                }

            if (next == null) break;

            hit.Add(EnemyController.GetEnemyAtCell(next.Value));

            cells.Add(next.Value);

            previous = next.Value;

        }

    }



    // 부채꼴 한 줄기: 벽·안 보이는 칸에서 멈추고, 관통하지 않으면 살아 있는 적이 있는 칸까지만 넣는다

    private static void AddRay(List<Vector3Int> cells, UISkillData skill, PlayerController player, Vector3Int direction, Func<Vector3Int, bool> visible)

    {

        for (int i = 1; i <= Range(skill, player); i++)

        {

            Vector3Int cell = player.CurrentCell + direction * i;

            if (!Open(player, cell, visible)) return;

            cells.Add(cell);

            if (!skill.weaponSkill.fanPierces && HasLivingEnemy(cell)) return;

        }

    }



    // 고른 칸 안내 문구(대상 선택을 시작할 때 알림으로 보여준다)

    public static string SelectionHint(UISkillData skill)

    {
        if (skill.weaponSkill.extra == WeaponSkillExtra.ShadowApproach) return "Choose an enemy with a reachable adjacent tile.";
        if (skill.weaponSkill.extra == WeaponSkillExtra.EvasiveStep) return "Choose a free tile in the 5x5 area around you.";
        if (skill.weaponSkill.extra == WeaponSkillExtra.ShadowSwap) return "Choose a movable enemy within two tiles.";

        switch (skill.weaponSkill.shape)

        {

            case WeaponSkillShape.Cross: return "Choose an adjacent tile above, below, left or right.";
            case WeaponSkillShape.Single: return "Choose a visible enemy in range.";

            case WeaponSkillShape.FrontArc: return "Choose an adjacent direction.";

            case WeaponSkillShape.Line: return "Choose a tile in a straight or diagonal line.";

            case WeaponSkillShape.Around: return "Click yourself or an adjacent tile.";

            case WeaponSkillShape.GroundArea: return "Choose a visible floor tile in range.";

            case WeaponSkillShape.Fan: return "Choose a tile in a straight or diagonal line.";

            case WeaponSkillShape.Chain: return "Choose a visible enemy in range.";

        }

        return "Choose a target.";

    }



    // player가 있으면 줄 길이는 실제 영향 칸과 같은 사거리(Long Draw 포함)

    public static string ShapeText(UISkillData skill, PlayerController player = null)

    {

        switch (skill.weaponSkill.shape)

        {

            case WeaponSkillShape.Cross: return "4-tile cross centered on the selected adjacent tile, excluding the caster";
            case WeaponSkillShape.Single: return "Single target";

            case WeaponSkillShape.FrontArc: return "Front 3 tiles (chosen direction + both sides)";

            case WeaponSkillShape.Line:

                return "Straight line, " + (player != null ? Range(skill, player) : skill.range) + " tiles, walls stop it";

            case WeaponSkillShape.Around: return "All 8 adjacent tiles";

            case WeaponSkillShape.GroundArea:

                int size = Mathf.Max(0, skill.areaRadius) * 2 + 1;

                return size + " x " + size + " area around the chosen tile";

            case WeaponSkillShape.Fan:

                return "3 arrows in a fan" + (skill.weaponSkill.fanPierces ? ", pierce enemies" : ", each stops at the first enemy") + ", walls stop them";

            case WeaponSkillShape.Chain:

                return "Ricochets up to " + skill.weaponSkill.chainTargets + " enemies, each within " + skill.weaponSkill.chainJumpRange +

                    " tiles of the last, walls stop it";

        }

        return "";

    }

}

