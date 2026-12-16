using System.Collections;
using UnityEngine;

// Opt-in enemy behavior. Unconfigured enemies retain their original rules.
[DisallowMultipleComponent]
public sealed class PresentationCombatSettings : MonoBehaviour
{
    public enum ShotKind { None, Staff, Energy, Trident }
    public ShotKind shot;
    public float accuracy = 55f;
    public float damageScale = .7f;
    public float throwWeight = .4f;
    public int range = 4;
    public int retreatLimit;
    public GameObject projectile;
    private int retreats;
    private bool retreated;
    private bool rockfallStun;
    private EnemyController enemy;
    private static readonly ShotOption Option = new();

    public static float RangedTargetBonus(EnemyController enemy)
    {
        if (enemy == null || enemy.Player == null || !EnemyLootDrop.IsBalanceDungeon(enemy.gameObject.scene.name)) return 0;
        if (!enemy.Player.TryGetComponent(out PlayerClassSetup setup) || setup.Definition == null) return 0;
        var id = setup.Definition.classId;
        return id == Abyss.UI.SkillClass.Archer ? .10f : id == Abyss.UI.SkillClass.Mage ? .05f : 0f;
    }
    public static void BeginTurn(EnemyController e)
    {
        if (!EnemyLootDrop.IsBalanceDungeon(e.gameObject.scene.name) || !e.TryGetSettings(out PresentationCombatSettings s)) return;
        if (!s.retreated) s.retreats = 0;
        s.retreated = false;
        s.rockfallStun = false;
    }
    public static bool CanRetreat(EnemyController e) => !e.TryGetSettings(out PresentationCombatSettings s) || s.retreatLimit <= 0 || s.retreats < s.retreatLimit;
    public static void MarkRetreat(EnemyController e)
    {
        if (e.TryGetSettings(out PresentationCombatSettings s) && s.retreatLimit > 0 && !RootedStatus.IsRooted(e) && !FrostedGround.HoldsInPlace(e, e.CurrentCell))
        { s.retreats++; s.retreated = true; }
    }
    public static void MarkRockfall(EnemyController e) { if (e.TryGetSettings(out PresentationCombatSettings s)) s.rockfallStun = true; }
    public static void FinishSpell(EnemyController e, int dealt)
    {
        if (!e.TryGetSettings(out PresentationCombatSettings s) || !s.rockfallStun) return;
        s.rockfallStun = false;
        if (dealt > 0 && e.TryGetSettings(out ChargeSettings charge)) PlayerStunHandler.Apply(e.PlayerStats, charge);
    }
    public static void AddShot(in EnemyContext context, CombatCandidates candidates) => Option.AddCandidates(context, candidates);
    private sealed class ShotOption : ICombatOption
    {
        public bool TryDecide(in EnemyContext context, out EnemyAction action) => CombatChoiceRule.DecideSingle(this, context, out action);
        public void OnChosen(in EnemyContext context, in CombatCandidate chosen) { }
        public void AddCandidates(in EnemyContext c, CombatCandidates candidates)
        {
            if (!EnemyLootDrop.IsBalanceDungeon(c.Enemy.gameObject.scene.name) || !c.IsHostile || !c.IsVisible || c.Memory.PendingWindUp != EnemyWindUp.None || c.DistanceToPlayer < 2 || !c.Enemy.TryGetSettings(out PresentationCombatSettings s) || s.shot == ShotKind.None || c.DistanceToPlayer > s.range || !c.CanSeePlayer || !c.Enemy.HasClearShot(c.Cell, c.PlayerCell)) return;
            if (s.shot == ShotKind.Trident) candidates.AddSpecial(this, EnemyAction.RangedAttack(), s.throwWeight, "TridentThrow");
            else candidates.TryAddBasic(this, EnemyAction.RangedAttack(), "EnergyShot");
        }
    }
    private bool Alive() => enemy != null && !enemy.IsDead && enemy.isActiveAndEnabled;
    public IEnumerator Shoot(EnemyController e)
    {
        enemy = e;
        var p = e.Player;
        if (p == null || e.MovementGrid == null || !EnemyPerception.CanSeePlayer(e)) yield break;
        Vector3Int target = p.CurrentCell;
        int dist = EnemyController.GridDistance(e.CurrentCell, target);
        if (dist < 2 || dist > range || !e.HasClearShot(e.CurrentCell, target)) yield break;
        float chance = Mathf.Clamp(AbyssEnemyCombatStats.RangedAccuracy(e.GetComponent<UnitStats>(), accuracy) - SmokeScreen.EnemyRangedPenalty(e) - AthleticsOffBalance.ConsumePenalty(e), 0f, AbyssCombatMath.MaxAccuracy);
        bool hit = AbyssCombatMath.PassRoll(chance, Random.value);
        Vector3Int dir = target - e.CurrentCell;
        if (e.TryGetComponent(out UnitFacing facing)) facing.FaceDirection(dir);
        if (shot == ShotKind.Staff && e.TryGetComponent(out UnitAttackEffects effects))
            effects.PlayWeaponOverhead(WeaponFamily.Staff, dir);
        else if (shot == ShotKind.Trident)
            ShowTridentOverhead(e, dir);
        if (e.TryGetComponent(out UnitAttackMotion motion))
        {
            float prep = motion.PrepareRanged(dir);
            if (prep > 0) yield return new WaitForSeconds(prep);
            if (!Alive() || !UnitAttackMotion.CanRelease(p)) { if (motion != null) motion.Cancel(); yield break; }
            motion.PlayRanged(dir);
        }
        Vector3 from = e.MovementGrid.GetCellCenterWorld(e.CurrentCell);
        Vector3 to = e.MovementGrid.GetCellCenterWorld(target);
        from.z = e.transform.position.z; to.z = from.z;
        if (!hit) { Vector2 offset = Random.insideUnitCircle.normalized * .75f; to += new Vector3(offset.x, offset.y, 0f); }
        if (shot == ShotKind.Trident) yield return ThrowTrident(from, to);
        else if (projectile != null)
        {
            var obj = Instantiate(projectile, from, Quaternion.identity);
            if (obj.TryGetComponent(out SkillEffectView view)) yield return view.PlayAndWait(from, to, shot == ShotKind.Energy ? new Color(.35f, .95f, 1f) : Color.white);
            else Destroy(obj);
        }
        if (!Alive() || p == null) yield break;
        var stats = e.GetComponent<UnitStats>(); var playerStats = e.PlayerStats;
        if (stats != null && playerStats != null && !playerStats.IsDead)
        {
            if (hit && p.CurrentCell == target && e.HasClearShot(e.CurrentCell, target))
            {
                CombatResult resolved = CombatSystem.ResolveEnemyAttack(stats, playerStats, stats.Attack * damageScale,
                    magic: shot != ShotKind.Trident, accuracy: chance, accuracyAlreadyPassed: true,
                    canCrit: shot != ShotKind.Trident);
                int applied = playerStats.ApplyCombatResult(resolved);
                UnitImpactFeedback.Report(e, playerStats, resolved, applied, true);
            }
            else if (!hit) playerStats.ApplyCombatResult(new CombatResult { hit = false });
        }
        yield return new WaitForSeconds(.35f);
    }
    // Draw a small trident above the visible unit instead of borrowing the bow icon.
    private static void ShowTridentOverhead(EnemyController e, Vector3Int dir)
    {
        var body = e.GetComponentInChildren<SpriteRenderer>();
        if (body == null || !body.enabled || !Application.isPlaying) return;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return;
        var go = new GameObject("TridentOverhead");
        var mat = new Material(shader);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = mat;
        line.useWorldSpace = false;
        line.startWidth = line.endWidth = .045f;
        line.sortingLayerName = "Effects"; line.sortingOrder = 300;
        line.startColor = line.endColor = new Color(.95f, .82f, .48f, 1f);
        go.transform.position = new Vector3(body.bounds.center.x, body.bounds.max.y + .30f, e.transform.position.z);
        go.transform.rotation = Quaternion.Euler(0, 0, dir.x < 0 ? 135f : 45f);
        line.positionCount = 11;
        line.SetPositions(new Vector3[] { new Vector3(-.26f, 0, 0), new Vector3(.10f, 0, 0), new Vector3(.10f, .12f, 0), new Vector3(.27f, .12f, 0), new Vector3(.10f, .12f, 0), new Vector3(.10f, 0, 0), new Vector3(.27f, 0, 0), new Vector3(.10f, 0, 0), new Vector3(.10f, -.12f, 0), new Vector3(.27f, -.12f, 0), new Vector3(.10f, -.12f, 0) });
        Destroy(go, .32f);
        Destroy(mat, .32f);
    }

    // A visible thrown trident, using a short-lived line mesh rather than an arrow asset.
    private IEnumerator ThrowTrident(Vector3 from, Vector3 to)
    {
        var go = new GameObject("EnemyThrownTrident");
        var line = go.AddComponent<LineRenderer>();
        var shader = Shader.Find("Sprites/Default");
        Material mat = shader != null ? new Material(shader) : null;
        if (mat != null) line.material = mat;
        line.useWorldSpace = true; line.positionCount = 7; line.startWidth = line.endWidth = .055f;
        line.startColor = line.endColor = new Color(.88f, .80f, .56f); line.sortingLayerName = "Effects"; line.sortingOrder = 300;
        Vector3 direction = (to - from).normalized;
        Vector3 side = new Vector3(-direction.y, direction.x, 0);
        float duration = Mathf.Max(.08f, Vector3.Distance(from, to) / 10f);
        float elapsed = 0f;
        while (elapsed < duration && Alive())
        {
            elapsed += Time.deltaTime;
            Vector3 tip = Vector3.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            Vector3 fork = tip - direction * .16f;
            line.SetPosition(0, tip - direction * .65f); line.SetPosition(1, fork); line.SetPosition(2, fork + side * .12f);
            line.SetPosition(3, tip + side * .12f); line.SetPosition(4, fork + side * .12f); line.SetPosition(5, fork - side * .12f); line.SetPosition(6, tip - side * .12f);
            yield return null;
        }
        Destroy(go); if (mat != null) Destroy(mat);
    }
}
