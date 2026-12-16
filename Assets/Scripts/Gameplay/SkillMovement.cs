using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 이동하는 무기 스킬(Retreating Shot·Retreating Slash·Ambush)의 경로를 시전 전에 한 번 정한다.
// 걸음은 상하좌우 한 칸씩이고 PlayerController.SkillStep이 걷기 직전에 다시 확인한다. 경로 계산은 기존 GridPathfinder를 쓴다.
// 매 프레임 마우스 표시에서는 부르지 않는다(얼어붙은 바닥 검사가 그 라운드의 발묶임을 기록하기 때문).
public static class SkillMovement
{
    // 대상 주변 8칸. 같은 거리면 이 순서로 고른다
    private static readonly Vector3Int[] Around =
    {
        new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(-1, 1, 0),
        new(-1, 0, 0), new(-1, -1, 0), new(0, -1, 0), new(1, -1, 0)
    };

    // 이동하지 않는 스킬은 빈 경로로 true. 갈 수 없으면 false와 알림 문구
    public static bool TryPlan(UISkillData skill, PlayerController player, Vector3Int selected, out List<Vector3Int> path, out string reason)
    {
        path = new List<Vector3Int>();
        reason = null;
        WeaponSkillSettings settings = skill.weaponSkill;
        if (settings.warriorAction == WarriorSkillAction.ShieldCharge)
        {
            if (!TryPlanShieldCharge(player, selected, 3, out path)) reason = "No clear charge path within 3 tiles.";
            else if (WarriorBuffStatus.HoldsInPlace(player)) reason = "Cannot charge while Iron Wall is active.";
            else if (FrostedGround.HoldsInPlace(player, player.CurrentCell)) reason = "You are frozen.";
            return reason == null;
        }
        if (settings.extra == WeaponSkillExtra.SmokeLeap)
        {
            if (!CanSmokeLeap(player, selected, settings.moveSteps)) reason = "Choose a free tile within 3 tiles.";
            else if (WarriorBuffStatus.HoldsInPlace(player)) reason = "Cannot leap while Iron Wall is active.";
            else if (FrostedGround.HoldsInPlace(player, player.CurrentCell)) reason = "You are frozen.";
            if (reason == null) path.Add(selected);
            return reason == null;
        }
        if (settings.IsRogueUtility && settings.MovesCaster)
        {
            if (!TryRoguePath(skill, player, selected, out path)) reason = "No valid shadow movement destination.";
            else if (WarriorBuffStatus.HoldsInPlace(player)) reason = "Cannot move while Iron Wall is active.";
            else if (FrostedGround.HoldsInPlace(player, player.CurrentCell)) reason = "You are frozen.";
            return reason == null;
        }
        if (!settings.MovesCaster) return true;
        if (WarriorBuffStatus.HoldsInPlace(player)) { reason = "Cannot move while Iron Wall is active."; return false; }

        if (settings.extra == WeaponSkillExtra.Retreat)
        {
            if (TryFindRetreat(player, selected, out Vector3Int step)) path.Add(step);
            else reason = "No free tile to step back to.";
        }
        else if (!TryFindAmbushPath(player, selected, settings.moveSteps, out path))
        {
            path = new List<Vector3Int>();
            reason = "No free tile next to the target within " + settings.moveSteps + " steps.";
        }

        // 호환용 확인: 얼어 있으면 이동을 막는다(얼어 있는 동안에는 TurnManager가 턴을 넘기므로 보통은 여기까지 오지 않는다)
        if (reason == null && FrostedGround.HoldsInPlace(player, player.CurrentCell))
            reason = "You are frozen.";
        return reason == null;
    }

    public static bool TryRoguePath(UISkillData skill, PlayerController player, Vector3Int selected, out List<Vector3Int> path)
    {
        path = new List<Vector3Int>();
        if (player == null || WarriorBuffStatus.HoldsInPlace(player)) return false;
        switch (skill.weaponSkill.extra)
        {
            case WeaponSkillExtra.ShadowApproach:
                return TryFindAmbushPath(player, selected, skill.weaponSkill.moveSteps, out path, allowAdjacent: true);
            case WeaponSkillExtra.EvasiveStep:
                // 플레이어를 가운데로 한 5x5(Move Steps 2 = 대각선 포함 2칸) 안의 빈 칸. 상하좌우로 Move Steps x 2걸음 안에 닿아야 한다
                // (모서리 칸은 4걸음). 벽을 크게 돌아가는 길이나 적이 막은 길은 안 된다.
                if (!IsFreeCell(player, selected) || EnemyController.GridDistance(player.CurrentCell, selected) > skill.weaponSkill.moveSteps) return false;
                path = player.FindSkillPath(selected);
                if (path.Count == 0 || path.Count > skill.weaponSkill.moveSteps * 2) return false;
                foreach (Vector3Int step in path) if (!IsFreeCell(player, step)) return false;
                return true;
            case WeaponSkillExtra.ShadowSwap:
                if (!CanShadowSwap(player, EnemyController.GetEnemyAtCell(selected), skill.range)) return false;
                path.Add(selected); return true;
        }
        return false;
    }

    public static bool CanShadowSwap(PlayerController player, EnemyController enemy, int range = 2) =>
        player != null && enemy != null && enemy.CanShadowSwap && enemy.Walls == player.MovementWalls &&
        !WarriorBuffStatus.HoldsInPlace(player) && EnemyController.GridDistance(player.CurrentCell, enemy.CurrentCell) >= 1 &&
        EnemyController.GridDistance(player.CurrentCell, enemy.CurrentCell) <= range &&
        player.IsWalkableCell(enemy.CurrentCell) && player.IsWalkableCell(player.CurrentCell) &&
        player.HasFireLineOfSight(player.CurrentCell, enemy.CurrentCell);

    public static bool Swap(PlayerController player, EnemyController enemy, int range = 2)
    {
        if (!CanShadowSwap(player, enemy, range)) return false;
        Vector3Int origin = player.CurrentCell, destination = enemy.CurrentCell;
        // Both logical cells and the enemy cell index change in one synchronous transaction.
        enemy.PlaceAtCell(origin); player.PlaceAtCell(destination);
        return true;
    }

    public static bool CanSmokeLeap(PlayerController player, Vector3Int selected, int range) =>
        player != null && !WarriorBuffStatus.HoldsInPlace(player) && selected.z == player.CurrentCell.z &&
        EnemyController.GridDistance(player.CurrentCell, selected) <= range && IsFreeCell(player, selected) &&
        player.HasFireLineOfSight(player.CurrentCell, selected);

    // Pure preview/planning: an occupied destination is hit from the preceding cell.
    // Successful knockback then allows the caster to enter that final cell.
    public static bool TryPlanShieldCharge(PlayerController player, Vector3Int selected, int maxSteps, out List<Vector3Int> path)
    {
        path = new List<Vector3Int>();
        if (player == null) return false;
        Vector3Int delta = selected - player.CurrentCell;
        int distance = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);
        if (delta.z != 0 || (delta.x != 0 && delta.y != 0) || distance < 1 || distance > maxSteps) return false;
        Vector3Int step = new Vector3Int(Math.Sign(delta.x), Math.Sign(delta.y), 0);
        for (int i = 1; i <= distance; i++)
        {
            Vector3Int cell = player.CurrentCell + step * i;
            if (!player.IsWalkableCell(cell)) { path.Clear(); return false; }
            EnemyController enemy = EnemyController.GetEnemyAtCell(cell);
            if (enemy != null)
            {
                if (i == distance && enemy.TryGetComponent(out UnitStats stats) && !stats.IsDead) return true;
                path.Clear(); return false;
            }
            path.Add(cell);
        }
        return true;
    }

    // 걸어 들어갈 수 있는 빈 칸: 바닥, 벽·막는 소품 없음, 적(쓰러진 적 포함) 없음
    public static bool IsFreeCell(PlayerController player, Vector3Int cell) =>
        player != null && cell != player.CurrentCell && player.IsWalkableCell(cell) && EnemyController.GetEnemyAtCell(cell) == null;

    // threat에서 멀어지는 빈 인접 칸 한 칸. 반대쪽 축(차이가 큰 축 먼저)부터, 그다음 나머지 상하좌우 순서.
    // 대상과의 거리(체비쇼프)가 실제로 늘어나는 칸만 고른다.
    public static bool TryFindRetreat(PlayerController player, Vector3Int threat, out Vector3Int cell)
    {
        Vector3Int origin = player.CurrentCell;
        Vector3Int away = origin - threat;
        int before = EnemyController.GridDistance(origin, threat);
        foreach (Vector3Int step in RetreatOrder(away))
        {
            cell = origin + step;
            if (EnemyController.GridDistance(cell, threat) > before && IsFreeCell(player, cell)) return true;
        }
        cell = origin;
        return false;
    }

    private static List<Vector3Int> RetreatOrder(Vector3Int away)
    {
        var horizontal = new Vector3Int(Math.Sign(away.x), 0, 0);
        var vertical = new Vector3Int(0, Math.Sign(away.y), 0);
        bool horizontalFirst = Mathf.Abs(away.x) >= Mathf.Abs(away.y);
        var order = new List<Vector3Int>(4);
        AddStep(order, horizontalFirst ? horizontal : vertical);
        AddStep(order, horizontalFirst ? vertical : horizontal);
        foreach (Vector3Int direction in EnemyController.CardinalDirectionArray) AddStep(order, direction);
        return order;
    }

    private static void AddStep(List<Vector3Int> order, Vector3Int step)
    {
        if (step != Vector3Int.zero && !order.Contains(step)) order.Add(step);
    }

    // 대상 옆 빈 칸까지 maxSteps 이하인 가장 짧은 경로. 이미 옆에 있으면 다가갈 필요가 없어서 false
    public static bool TryFindAmbushPath(PlayerController player, Vector3Int target, int maxSteps, out List<Vector3Int> path, bool allowAdjacent = false)
    {
        path = null;
        Vector3Int origin = player.CurrentCell;
        int distance = EnemyController.GridDistance(origin, target);
        if (maxSteps <= 0 || distance == 0 || (distance == 1 && !allowAdjacent)) return false;
        foreach (Vector3Int offset in Around)
        {
            Vector3Int cell = target + offset;
            // 상하좌우 걸음 수는 맨해튼 거리보다 짧을 수 없다. 멀면 경로를 찾지 않는다
            int least = Mathf.Abs(cell.x - origin.x) + Mathf.Abs(cell.y - origin.y);
            if (least > maxSteps || (path != null && least >= path.Count) || !IsFreeCell(player, cell)) continue;
            List<Vector3Int> candidate = player.FindSkillPath(cell);
            if (candidate.Count > 0 && candidate.Count <= maxSteps && (path == null || candidate.Count < path.Count))
                path = candidate;
        }
        if (path == null && allowAdjacent && distance == 1)
            path = new List<Vector3Int>();
        return path != null;
    }
}
