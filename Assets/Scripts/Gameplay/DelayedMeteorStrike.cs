using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 예고한 월드 칸을 고정한다. 적 행동이 끝난 뒤, 플레이어 입력을 풀기 전에 한 번 낙하한다.
public sealed class DelayedMeteorStrike : MonoBehaviour
{
    [SerializeField] private Material warningMaterial;
    [SerializeField] private Color warningColor = new Color(1, .35f, .08f, .2f);
    private UISkillData skill;
    private PlayerSkills owner;
    private UnitStats casterStats;
    private Grid grid;
    private Vector3Int center;
    private readonly List<Vector3Int> cells = new();
    private TurnManager turns;
    private GameObject warning;
    private Mesh warningMesh;
    private bool resolving;
    private Vector3 launchPoint;
    private MeteorPortalView portal;
    private FireballMissileView meteor;
    public bool HasPendingStrike => skill != null;

    private void Start()
    {
        turns = TurnManager.Instance;
        if (turns != null) turns.BeforePlayerTurn += Resolve;
    }

    public void Queue(UISkillData next, PlayerSkills caster, Vector3Int target, List<Vector3Int> affected)
    {
        Cancel();
        skill = next;
        owner = caster;
        casterStats = caster.Stats;
        casterStats.Died += Cancel;
        grid = caster.Player.MovementGrid;
        center = target;
        cells.AddRange(affected);
        Vector3 point = grid.GetCellCenterWorld(center);
        launchPoint = PortalPosition(point, skill.fireball, Camera.main);
        if (Application.isPlaying)
        {
            ShowWarning();
            if (skill.fireball.meteorPortalPrefab != null)
                portal = Instantiate(skill.fireball.meteorPortalPrefab, launchPoint, Quaternion.identity);
        }
    }

    public IEnumerator Resolve()
    {
        if (!HasPendingStrike || resolving) yield break;
        if (owner == null || owner.Stats == null || owner.Stats.IsDead || grid == null)
        {
            Cancel();
            yield break;
        }
        resolving = true;
        if (Application.isPlaying)
        {
            Vector3 point = grid.GetCellCenterWorld(center);
            // 적 턴이 아주 짧아도 마법진이 열린 뒤에 운석을 내보낸다.
            float openWait = 0;
            while (portal != null && portal.isActiveAndEnabled && !portal.IsOpen && openWait < 1f)
            {
                openWait += Time.deltaTime;
                yield return null;
            }
            if (!HasPendingStrike || owner == null || owner.Stats == null || owner.Stats.IsDead)
            {
                Cancel();
                yield break;
            }
            meteor = Instantiate(skill.fireball.missilePrefab, launchPoint, Quaternion.identity);
            meteor.transform.localScale *= 1.8f;
            bool landed = false;
            float fallTime = meteor.Duration(launchPoint, point, skill.fireball.meteorFallDuration);
            var emergence = meteor.GetComponent<MeteorFlightView>();
            float timeout = Mathf.Max(3f, (emergence != null ? emergence.Duration(fallTime) : fallTime) + 1f);
            if (emergence != null)
                emergence.Launch(launchPoint, point, fallTime, () => landed = true);
            else
            {
                meteor.LaunchWithDuration(launchPoint, point, fallTime, () => landed = true);
                if (portal != null) portal.Release();
            }
            // 잘못 비활성화된 연출 때문에 턴이 영구히 잠기지 않게 한다.
            float elapsed = 0;
            while (!landed && meteor != null && elapsed < timeout)
            {
                if (emergence != null && emergence.HasClearedPortal && portal != null) portal.Release();
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!landed && meteor != null) Destroy(meteor.gameObject);
            meteor = null;
            // 정상 착지 때에는 마법진의 닫힘 애니메이션이 끝나게 둔다. 취소 시에는 Cancel이 즉시 정리한다.
            if (portal != null) { portal.Release(); portal = null; }
        }
        if (owner != null && owner.Stats != null && !owner.Stats.IsDead && skill != null)
        {
            ApplyImpact();
            if (Application.isPlaying)
            {
                // 대상 수와 관계없이 운석 한 번의 착지에 화면도 한 번만 흔든다.
                Camera main = Camera.main;
                if (main != null && main.TryGetComponent(out CameraFollow follow))
                    follow.Shake(skill.fireball.cameraShakeDistance, skill.fireball.cameraShakeDuration);
                if (skill.fireball.impactPrefab != null)
                {
                    Vector3 point = grid.GetCellCenterWorld(center);
                    var impact = Instantiate(skill.fireball.impactPrefab, point, Quaternion.identity);
                    impact.transform.localScale *= skill.areaRadius * 2 + 1;
                    impact.Play(point, point, Color.white);
                }
            }
        }
        Cancel();
    }

    // 목표 칸은 그대로 두고 공중 출구만 카메라 안쪽 대각선 위에 배치한다.
    private static Vector3 PortalPosition(Vector3 point, FireballSettings settings, Camera camera)
    {
        float side = camera != null && point.x > camera.transform.position.x ? -1f : 1f;
        Vector3 position = point + Vector3.up * settings.meteorHeight + Vector3.right * settings.meteorHorizontalOffset * side;
        if (settings.meteorPortalPrefab == null || camera == null || !camera.orthographic) return position;
        float depth = camera.WorldToViewportPoint(point).z;
        if (depth <= 0) return position;
        Vector3 min = camera.ViewportToWorldPoint(new Vector3(.12f, .1f, depth));
        Vector3 max = camera.ViewportToWorldPoint(new Vector3(.88f, .86f, depth));
        position.x = Mathf.Clamp(position.x, Mathf.Min(min.x, max.x), Mathf.Max(min.x, max.x));
        position.y = Mathf.Max(point.y + 1.25f, Mathf.Min(position.y, max.y));
        position.z = point.z;
        return position;
    }

    private void ApplyImpact()
    {
        if (Application.isPlaying) GameSfx.Play(SfxId.FireballImpact);
        foreach (Vector3Int cell in cells)
        {
            var enemy = EnemyController.GetEnemyAtCell(cell);
            if (enemy == null || !enemy.TryGetComponent(out UnitStats target) || target.IsDead || target == owner.Stats) continue;
            if(!SmokeScreen.PlayerSpellHits(owner,target))continue;
            var result = WeaponSkillDamage.ResolveSpell(skill.fireball.impactDamage,
                skill.fireball.wisPercentPerPoint, skill, owner, target);
            int applied = target.ApplyCombatResult(result);
            if (!result.hit) continue;
            WarriorLifestealStatus.OnDirectDamage(owner.Stats, target, applied);
            if (Application.isPlaying) UnitImpactFeedback.Report(owner, target, result, applied, false);
            if (target.IsDead && owner.Progression != null && enemy.TryGetComponent(out EnemyExperienceReward reward))
                owner.Progression.AddExperience(reward.Experience);
        }
        // 직격만 처리한다. 잔불/화상을 생성하거나 시전자에게 피해를 주지 않는다.
    }

    private void ShowWarning()
    {
        warning = new GameObject("Meteor Warning", typeof(MeshFilter), typeof(MeshRenderer));
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var colors = new List<Color>();
        Vector3 right = grid.transform.TransformVector(Vector3.right * grid.cellSize.x * .46f);
        Vector3 up = grid.transform.TransformVector(Vector3.up * grid.cellSize.y * .46f);
        foreach (Vector3Int cell in cells)
        {
            Vector3 point = grid.GetCellCenterWorld(cell);
            int i = vertices.Count;
            vertices.Add(point - right - up); vertices.Add(point - right + up);
            vertices.Add(point + right + up); vertices.Add(point + right - up);
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            for (int corner = 0; corner < 4; corner++) colors.Add(warningColor);
        }
        warningMesh = new Mesh { name = "Meteor warning cells" };
        warningMesh.SetVertices(vertices); warningMesh.SetColors(colors); warningMesh.SetTriangles(triangles, 0);
        warningMesh.RecalculateBounds();
        warning.GetComponent<MeshFilter>().sharedMesh = warningMesh;
        var visual = warning.GetComponent<MeshRenderer>();
        visual.sharedMaterial = warningMaterial;
        visual.sortingLayerName = "Effects";
        visual.sortingOrder = 1;
    }

    private void Cancel()
    {
        if (casterStats != null) casterStats.Died -= Cancel;
        casterStats = null;
        skill = null; owner = null; grid = null; cells.Clear(); resolving = false;
        if (warning != null) Destroy(warning);
        if (warningMesh != null) Destroy(warningMesh);
        warning = null; warningMesh = null;
        if (portal != null) Destroy(portal.gameObject);
        if (meteor != null) Destroy(meteor.gameObject);
        portal = null; meteor = null;
    }
    private void OnDisable() => Cancel();
    private void OnDestroy()
    {
        Cancel();
        if (turns != null) turns.BeforePlayerTurn -= Resolve;
    }
}
