using Abyss.UI;
using UnityEngine;

// Player-action durations. The casting action itself does not consume a turn of the buff.
public sealed class WarriorBuffStatus : MonoBehaviour
{
    public int AdrenalineTurns { get; private set; }
    public int AdrenalineHealthPercent { get; private set; }
    public int RecoveryBlockedTurns { get; private set; }
    private bool freshRecoveryBlock;
    public int IronWallTurns { get; private set; }
    public int DamageReductionPercent { get; private set; }
    private bool freshAdrenaline, freshWall;
    private UnitStats stats;
    private TurnManager turns;
    private SpriteRenderer wallVisual;
    private SpriteRenderer adrenalineVisual;
    private Sprite[] adrenalineFrames;
    private float adrenalineTime;
    public bool HasAdrenalineVisual => adrenalineVisual != null;


    public static bool BlocksRecovery(Component unit) => unit != null && unit.TryGetComponent(out WarriorBuffStatus s) && s.isActiveAndEnabled && s.RecoveryBlockedTurns > 0;
    public static bool FreeMana(Component unit) => unit != null && unit.TryGetComponent(out WarriorBuffStatus s) && s.AdrenalineTurns > 0;
    public static bool HoldsInPlace(Component unit) => unit != null && unit.TryGetComponent(out WarriorBuffStatus s) && s.IronWallTurns > 0;
    public static int ReduceDamage(Component unit, int damage) =>
        HoldsInPlace(unit) ? Mathf.Max(1, Mathf.RoundToInt(damage * (1 - unit.GetComponent<WarriorBuffStatus>().DamageReductionPercent / 100f))) : damage;

    public static void Apply(PlayerSkills owner, UISkillData skill)
    {
        if (owner == null || owner.Stats == null || owner.Stats.IsDead) return;
        if (!owner.TryGetComponent(out WarriorBuffStatus status)) status = owner.gameObject.AddComponent<WarriorBuffStatus>();
        status.stats = owner.Stats;
        status.Subscribe();
        WeaponSkillSettings settings = skill.weaponSkill;
        if (skill.effect == SkillEffect.Adrenaline)
        {
            status.AdrenalineTurns = Mathf.Max(status.AdrenalineTurns, settings.buffTurns);
            status.freshAdrenaline = true;
            status.AdrenalineHealthPercent = settings.healthBonusPercent;
            status.adrenalineFrames = settings.buffFrames;
            status.adrenalineTime = 0;
            status.RefreshAdrenalineVisual();
            status.stats.SetTemporaryHealthBonusPercent(settings.healthBonusPercent);
        }
        else if (skill.effect == SkillEffect.IronWall)
        {
            status.IronWallTurns = Mathf.Max(status.IronWallTurns, settings.buffTurns);
            status.DamageReductionPercent = settings.damageReductionPercent;
            status.freshWall = true;
            owner.Player.CancelAutoMovement();
            if (status.wallVisual == null && settings.warriorShield != null)
            {
                status.wallVisual = WarriorSkillVfx.Sprite(settings.warriorShield, owner.transform.position + Vector3.up * .45f, .85f, "Iron Wall Shield");
                status.wallVisual.transform.SetParent(owner.transform, true);
                status.wallVisual.color = new Color(.75f, .84f, 1f, .7f);
            }
        }
    }
    private void Update()
    {
        RefreshAdrenalineVisual();
        if (adrenalineVisual != null)
        {
            adrenalineTime += Time.deltaTime;
            adrenalineVisual.sprite = adrenalineFrames[Mathf.FloorToInt(adrenalineTime * 10f) % adrenalineFrames.Length];
        }
    }
    public void RefreshAdrenalineVisual()
    {
        bool active = isActiveAndEnabled && stats != null && !stats.IsDead && AdrenalineTurns > 0 && adrenalineFrames != null && adrenalineFrames.Length > 0;
        if (!active)
        {
            if (adrenalineVisual != null) Destroy(adrenalineVisual.gameObject);
            adrenalineVisual = null;
            return;
        }
        if (!Application.isPlaying || adrenalineVisual != null) return;
        var go = new GameObject("Adrenaline HP Up");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * .85f;
        adrenalineVisual = go.AddComponent<SpriteRenderer>();
        adrenalineVisual.sprite = adrenalineFrames[0];
        adrenalineVisual.sortingLayerName = "Effects"; adrenalineVisual.sortingOrder = 210;
        adrenalineVisual.color = new Color(.8f,.56f,.5f,.85f);
    }
    private void Subscribe()
    {
        if (turns == TurnManager.Instance) return;
        if (turns != null) { turns.PlayerTurnEnded -= CountDown; turns.BeforePlayerTurn -= BeginPlayerTurn; }
        turns = TurnManager.Instance;
        if (turns != null) { turns.PlayerTurnEnded += CountDown; turns.BeforePlayerTurn += BeginPlayerTurn; }
    }
    private void CountDown()
    {
        if (freshAdrenaline) freshAdrenaline = false;
        else if (AdrenalineTurns > 0 && --AdrenalineTurns == 0)
        {
            RecoveryBlockedTurns = 3;
            freshRecoveryBlock = true;
            stats.SetTemporaryHealthBonusPercent(0);
            AdrenalineHealthPercent = 0;
            RefreshAdrenalineVisual();
        }
        if (freshWall) freshWall = false;
        else if (IronWallTurns > 0 && --IronWallTurns == 0)
        {
            DamageReductionPercent = 0;
            if (wallVisual != null) Destroy(wallVisual.gameObject);
        }
    }
    private System.Collections.IEnumerator BeginPlayerTurn()
    {
        if (freshRecoveryBlock) freshRecoveryBlock = false;
        else if (RecoveryBlockedTurns > 0) RecoveryBlockedTurns--;
        yield break;
    }
    private void OnDisable()
    {
        if (turns != null) { turns.PlayerTurnEnded -= CountDown; turns.BeforePlayerTurn -= BeginPlayerTurn; }
        turns = null;
        if (stats != null && AdrenalineTurns > 0) stats.SetTemporaryHealthBonusPercent(0);
        AdrenalineTurns = IronWallTurns = RecoveryBlockedTurns = 0;
        freshRecoveryBlock = false;
        AdrenalineHealthPercent = 0;
        if (adrenalineVisual != null) Destroy(adrenalineVisual.gameObject);
        adrenalineVisual = null;
        if (wallVisual != null) Destroy(wallVisual.gameObject);
    }
}
