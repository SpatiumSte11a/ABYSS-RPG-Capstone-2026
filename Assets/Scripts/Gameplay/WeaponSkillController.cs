using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Abyss.UI;
using UnityEngine;

// 전사·궁수·도적 무기 스킬의 비용·재사용 대기·피해·연출을 처리한다.
// 대상 선택과 범위 표시는 SkillPreview / SkillRangeOverlay가 맡고, 칸 계산은 WeaponSkillArea를 공유한다.
public sealed class WeaponSkillController : MonoBehaviour
{
    [SerializeField] private AbyssHUD hud;
    [SerializeField] private GameObject inputBlocker;
    [Tooltip("비우면 시작할 때 한 번 찾는다")]
    [SerializeField] private FogOfWar fog;

    private readonly Dictionary<UISkillData, int> cooldowns = new();
    private TurnManager turns;
    private Coroutine casting;
    // Prepare가 정한 이동 경로(물러나기·기습). Cast가 한 번 쓰고 비운다
    private List<Vector3Int> plannedPath;

    public bool IsCasting { get; private set; }
    public int CooldownLeft(UISkillData skill) => skill != null ? cooldowns.GetValueOrDefault(skill) : 0;
    public void RefreshVisibility() { if(fog!=null && fog.isActiveAndEnabled)fog.RefreshForAction(); }
    public bool Visible(Vector3Int cell) => fog == null || !fog.isActiveAndEnabled || fog.IsCellVisible(cell);

    private void Start()
    {
        if (fog == null) fog = FindAnyObjectByType<FogOfWar>();
        turns = TurnManager.Instance;
        if (turns != null) turns.PlayerTurnEnded += TickCooldowns;
    }

    private void OnDestroy()
    {
        if (turns != null) turns.PlayerTurnEnded -= TickCooldowns;
    }

    // 창 전환·씬 전환으로 꺼지면 연출을 멈추고 입력 차단을 푼다. 이미 쓴 MP는 돌려주지 않는다.
    private void OnDisable()
    {
        if (!IsCasting) return; // 입력 차단 오브젝트는 SkillPreview와 같이 쓰므로 시전 중일 때만 끈다
        if (casting != null) StopCoroutine(casting);
        casting = null;
        FinishCast();
    }

    public static AttackType WeaponType(PlayerController player)
    {
        EquipmentManager equipment = player != null ? player.GetComponent<EquipmentManager>() : null;
        return equipment != null && equipment.Weapon != null ? equipment.Weapon.attackType : AttackType.Melee;
    }

    public static string WeaponRequirementText(WeaponRequirement requirement) =>
        requirement == WeaponRequirement.Melee ? "Melee weapon" :
        requirement == WeaponRequirement.Ranged ? "Ranged weapon (bow)" : "Any weapon";

    // 예전 공격 방식(근접/원거리) 검사. 실제 사용 조건은 클래스별 무기 종류까지 보는 SkillWeaponRules가 정한다.
    public static bool HasRequiredWeapon(UISkillData skill, PlayerController player)
    {
        WeaponRequirement requirement = skill.weaponSkill.requiredWeapon;
        AttackType type = WeaponType(player);
        return requirement == WeaponRequirement.Any ||
            (requirement == WeaponRequirement.Melee && type == AttackType.Melee) ||
            (requirement == WeaponRequirement.Ranged && type == AttackType.Ranged);
    }

    // 쓸 수 있으면 true. 쓸 수 없으면 화면에 보여줄 이유를 reason에 담는다.
    public bool CanUse(UISkillData skill, PlayerSkills owner, out string reason)
    {
        reason = null;
        if (skill == null || !skill.IsWeaponSkill) reason = "Skill is not configured.";
        else if (owner == null || !owner.IsLearned(skill)) reason = "Learn this skill first.";
        else if (owner.ReplacementFor(skill) is UISkillData replacement) reason = skill.displayName + " was replaced by " + replacement.displayName + ".";
        else if (SkillWeaponRules.UnavailableReason(skill, owner) is string weapon) reason = weapon;
        else if (IsCasting || !owner.CanAct) reason = "Wait until movement and the current turn finish.";
        else if (CooldownLeft(skill) > 0) reason = skill.displayName + " is on cooldown.";
        else if (owner.Stats.CurrentMana < owner.ManaCost(skill)) reason = "Not enough MP.";
        return reason == null;
    }

    public bool CanTargetCell(UISkillData skill, PlayerSkills owner, Vector3Int cell)
    {
        if (owner == null || skill == null || !WeaponSkillArea.CanSelect(skill, owner.Player, cell, Visible)) return false;
        // The pure path query is safe in the preview; TryPlan still validates at cast time.
        if (skill.weaponSkill.extra == WeaponSkillExtra.ShadowApproach)
            return SkillMovement.TryRoguePath(skill, owner.Player, cell, out _);
        return true;
    }

    public List<Vector3Int> AffectedCells(UISkillData skill, PlayerSkills owner, Vector3Int cell) =>
        WeaponSkillArea.AffectedCells(skill, owner != null ? owner.Player : null, cell, Visible);

    // 실패하면 아무것도 쓰지 않는다. 성공하면 MP를 한 번 쓰고, 연출이 끝난 뒤 턴을 한 번 넘긴다.
    public bool TryCast(UISkillData skill, PlayerSkills owner, Vector3Int selected)
    {
        if (!Prepare(skill, owner, selected, out List<Vector3Int> cells)) return false;
        casting = StartCoroutine(Cast(skill, owner, selected, cells));
        return true;
    }

    // 검사하고 MP를 쓴 뒤 시전 상태로 바꾼다. 영향 칸은 이 순간의 결과로 고정한다.
    public bool Prepare(UISkillData skill, PlayerSkills owner, Vector3Int selected, out List<Vector3Int> cells)
    {
        cells = null;
        if (!CanUse(skill, owner, out string reason)) { AbyssHUD.Notify(reason); return false; }
        if (!CanTargetCell(skill, owner, selected)) return false;
        // 물러나기·기습은 갈 칸이 없으면 MP를 쓰기 전에 거절한다
        if (!SkillMovement.TryPlan(skill, owner.Player, selected, out List<Vector3Int> path, out string blocked))
        {
            AbyssHUD.Notify(blocked);
            return false;
        }
        cells = AffectedCells(skill, owner, selected);
        if (!ClassBalanceTalents.SpendSkillMana(owner, skill)) return false;
        plannedPath = path;
        // 시전이 확정되면 남은 자동 이동 경로를 지운다(스킬 이동 뒤에 이어 걷지 않게)
        owner.Player.CancelAutoMovement();
        IsCasting = true;
        if (inputBlocker != null)
        {
            inputBlocker.SetActive(true);
            inputBlocker.transform.SetAsLastSibling();
        }
        return true;
    }

    // 적마다 한 번만 고른다. 고른 순간의 칸 목록으로 연출과 피해를 함께 처리한다.
    public List<EnemyController> TargetsIn(List<Vector3Int> cells)
    {
        var targets = new List<EnemyController>();
        foreach (Vector3Int cell in cells)
        {
            EnemyController enemy = EnemyController.GetEnemyAtCell(cell);
            if (enemy == null || targets.Contains(enemy) || !IsAlive(enemy)) continue;
            if (fog != null && fog.isActiveAndEnabled && !enemy.IsVisibleToPlayer(fog)) continue;
            targets.Add(enemy);
        }
        return targets;
    }

    private static bool IsAlive(EnemyController enemy) =>
        enemy != null && enemy.TryGetComponent(out UnitStats stats) && !stats.IsDead;

    // 피해를 한 번 적용하고, 이번 타격으로 쓰러뜨렸을 때만 경험치를 한 번 준다.
    // hitIndex: 몇 번째 타격인지(0부터). 마지막 타격 배율(finisherMultiplier)에만 쓰인다.
    public static CombatResult ApplyHit(UISkillData skill, PlayerSkills owner, EnemyController enemy, int hitIndex = 0)
    {
        if (owner == null || owner.Stats == null || !IsAlive(enemy)) return null;
        UnitStats target = enemy.GetComponent<UnitStats>();
        // 스킬 직접 피해는 시전자 자신을 맞히지 않는다. 바닥에 남는 효과(잔불·화상 등)는 BattlefieldFire가 따로 처리하며 시전자도 맞는다.
        if (target == owner.Stats) return null;
        CombatResult result = WeaponSkillDamage.Resolve(skill, owner.Stats, target, hitIndex);
        // 빗나감/회피도 넘겨서 MISS/DODGE가 뜨게 한다
        int applied = target.ApplyCombatResult(result);
        WarriorLifestealStatus.OnDirectDamage(owner.Stats, target, applied);
        // 맞은 순간 연출(멈춤·밀림). 스킬은 자기 명중/도착 효과가 있으므로 공용 명중 효과는 띄우지 않는다
        UnitImpactFeedback.Report(owner, target, result, applied, false);
        if (result.hit && applied > 0)
        {
            var settings = skill.weaponSkill;
            if (settings.extra == WeaponSkillExtra.Assassinate) AssassinationCinematicVfx.Impact(owner, target);
            if (settings.impactHoldExtra > 0)
            {
                if (target.TryGetComponent(out UnitImpactFeedback targetFeedback)) targetFeedback.ExtendHitHold(settings.impactHoldExtra);
                if (owner.TryGetComponent(out UnitImpactFeedback sourceFeedback)) sourceFeedback.ExtendHitHold(settings.impactHoldExtra);
            }
            if (Application.isPlaying && settings.impactShakeDistance > 0 && settings.impactShakeDuration > 0)
                FindAnyObjectByType<CameraFollow>()?.Shake(settings.impactShakeDistance, settings.impactShakeDuration);
        }
        // Mana Drain: 실제 피해를 준 타격만 MP를 회복한다. 회복량은 WIS로 늘어난다(SkillRecovery, 최대 MP·회복 금지는 RestoreMana가 지킨다)
        if (result.hit && applied > 0 && skill.weaponSkill.manaRestoreOnHit > 0)
            owner.Stats.RestoreMana(ClassBalanceTalents.ManaDrainRecovery(skill, owner.gameObject));
        // 연계 기록과 방어 파괴(배운 패시브·스킬 데이터가 있을 때만)
        owner.TryGetComponent(out SkillCombatEffects effects);
        if (result.hit && effects != null) effects.RecordHit(skill, target);
        if (result.hit && !target.IsDead && skill.weaponSkill.interruptWindUp)
            EnemyTelegraph.Clear(enemy.Memory);
        // Poison Coating은 추가 효과보다 먼저 독을 묻힌다. 그래야 Venom Strike가 갱신된 독까지 터뜨리고 독이 남지 않는다
        if (result.hit && effects != null) effects.OnDirectHit(target);
        if (result.hit && !target.IsDead && skill.weaponSkill.stunTurns > 0)
            StunnedStatus.Apply(target, skill.weaponSkill.stunTurns);
        // 궁수·도적 추가 효과(속박·노출·처형·독 폭발). 독 폭발로 깎인 HP도 처치 판정에 더한다
        if (result.hit) applied += SkillHitEffects.Apply(skill, target);
        if (applied > 0 && target.IsDead && owner.Progression != null &&
            enemy.TryGetComponent(out EnemyExperienceReward reward))
            owner.Progression.AddExperience(reward.Experience);
        return result;
    }

    // 화살비 발사체가 떨어지기 시작하는 위치(착지점 기준)
    public static readonly Vector3 SkyOffset = new Vector3(-0.6f, 2.5f, 0);

    // 한 번의 타격 예정. time은 이번 타격을 시작한 뒤 몇 초 후에 피해가 들어가는지
    public struct ScheduledHit
    {
        public float time;
        public EnemyController enemy;
    }

    public IEnumerator Cast(UISkillData skill, PlayerSkills owner, Vector3Int selected, List<Vector3Int> cells)
    {
        WeaponSkillSettings settings = skill.weaponSkill;
        PlayerController player = owner.Player;
        Grid grid = player.MovementGrid;
        List<EnemyController> targets = TargetsIn(cells);
        List<Vector3Int> path = plannedPath ?? new List<Vector3Int>();
        plannedPath = null;
        if (settings.IsRogueUtility && settings.extra != WeaponSkillExtra.ShadowApproach)
        {
            // 독 연막: 기존 연막(시야·명중 감소)에 독을 더한다. 턴당 피해 = Poison Damage(주 능력치 배율 적용), 독 턴 = Status Turns
            if (settings.extra == WeaponSkillExtra.Smoke)
                SmokeScreen.CreatePoisonArea(grid, selected, settings.smokeTurns, settings.smokeFrames, player.MovementFloor, player.MovementWalls, settings.smokeAccuracyPenalty,
                    WeaponSkillDamage.PoisonDamage(skill, owner.gameObject), settings.statusTurns, owner.Progression, settings.statusEffect);
            else
            {
                Vector3 before = player.transform.position;
                Spawn(settings.swingEffect, before)?.Play(before, before, settings.tint);
                if (settings.extra == WeaponSkillExtra.ShadowSwap)
                {
                    var other = EnemyController.GetEnemyAtCell(selected);
                    if (SkillMovement.Swap(player, other, skill.range))
                    {
                        if (settings.flourish != null && settings.flourish.swapTrail)
                        {
                            Color shadowTint = new Color(0.35f, 0.2f, 0.5f, 1f);
                            SkillFlourishVfx.SmokeTrail(before, player.transform.position, shadowTint);
                            SkillFlourishVfx.SmokeTrail(player.transform.position, other.transform.position, shadowTint, 5);
                        }
                        Spawn(settings.swingEffect, player.transform.position)?.Play(player.transform.position, player.transform.position, settings.tint);
                        Spawn(settings.swingEffect, other.transform.position)?.Play(other.transform.position, other.transform.position, settings.tint);
                        // 자리를 바꾼 적: Status Turns(기본 2)턴 동안 기절하고, 같은 동안 근처 적의 공격을 끄는 미끼가 된다(보스는 교대 자체가 안 됨)
                        int decoyTurns = settings.statusTurns > 0 ? settings.statusTurns : 2;
                        if (other.TryGetComponent(out UnitStats swappedStats)) StunnedStatus.Apply(swappedStats, decoyTurns);
                        ShadowDecoy.Apply(other, decoyTurns);
                    }
                }
                else
                {
                    Vector3Int origin = player.CurrentCell;
                    if (settings.flourish != null && settings.flourish.afterimageTrail)
                        SkillFlourishVfx.AfterimageTrail(owner, settings.flourish.color, 0.065f * Mathf.Max(1, path.Count) + 0.05f);
                    yield return player.SkillDashPath(path);
                    if (settings.extra == WeaponSkillExtra.EvasiveStep && player.CurrentCell != origin)
                        RogueEvasionStatus.Apply(owner.Stats, settings.dodgeBonusPercent, settings.statusTurns, settings.buffFrames);
                }
            }
            GameSfx.ClassSkill(skill.skillClass);
            yield return new WaitForSeconds(settings.recoveryDelay);
            CompleteAction(skill, owner, null);
            yield break;
        }
        if (settings.extra == WeaponSkillExtra.SmokeLeap)
        {
            Vector3Int origin = player.CurrentCell;
            yield return player.SkillLeap(selected);
            if (player.CurrentCell != origin)
                SmokeScreen.CreateArea(grid, origin, settings.smokeTurns, settings.smokeFrames, player.MovementFloor, player.MovementWalls, settings.smokeAccuracyPenalty);
            yield return new WaitForSeconds(settings.recoveryDelay);
            CompleteAction(skill, owner, null);
            yield break;
        }
        if (settings.extra == WeaponSkillExtra.Sniper)
        {
            if (targets.Count > 0)
            {
                var pending = owner.GetComponent<PendingSniperShot>();
                if (pending == null) pending = owner.gameObject.AddComponent<PendingSniperShot>();
                pending.Queue(this, skill, owner, targets[0]);
            }
            CompleteAction(skill, owner, null);
            yield break;
        }
        if (settings.extra == WeaponSkillExtra.ShadowApproach)
        {
            Vector3 origin = player.transform.position;
            Spawn(settings.movementEffect, origin)?.Play(origin, origin, settings.tint);
            yield return player.SkillDashPath(path);
            targets.RemoveAll(enemy => !IsAlive(enemy) || EnemyController.GridDistance(player.CurrentCell, enemy.CurrentCell) != 1 ||
                !player.HasFireLineOfSight(player.CurrentCell, enemy.CurrentCell));
            // A blocked/interrupted approach must never strike from the original distant tile.
            if (!OwnerAlive(owner) || targets.Count == 0)
            {
                CompleteAction(skill, owner, null);
                yield break;
            }
        }
        if (settings.extra == WeaponSkillExtra.Ambush || settings.warriorAction == WarriorSkillAction.ShieldCharge)
        {
            if (settings.warriorAction == WarriorSkillAction.ShieldCharge)
                yield return WarriorSkillVfx.ChargeApproach(settings, owner, path);
            else yield return WalkPath(owner, path);
            // 실제로 대상 옆에 도착했을 때만 공격한다
            targets.RemoveAll(enemy => !IsAlive(enemy) || EnemyController.GridDistance(player.CurrentCell, enemy.CurrentCell) != 1);
            if (settings.extra == WeaponSkillExtra.Ambush && targets.Count == 0 && OwnerAlive(owner)) AbyssHUD.Notify(skill.displayName + " could not reach the target.");
        }
        bool retreatingShot = settings.extra == WeaponSkillExtra.Retreat && skill.skillClass == SkillClass.Archer;
        if (retreatingShot) yield return WalkPath(owner, path);
        Vector3 casterPosition = owner.transform.position;
        Vector3 selectedPosition = grid.GetCellCenterWorld(selected);
        Vector3Int facing = selected - player.CurrentCell;
        if (facing == Vector3Int.zero && targets.Count > 0) facing = targets[0].CurrentCell - player.CurrentCell;
        if (owner.TryGetComponent(out UnitFacing unitFacing) && facing != Vector3Int.zero) unitFacing.FaceDirection(facing);
        SkillCombatEffects effects = owner.GetComponent<SkillCombatEffects>();
        if (effects != null) effects.BeginCast(skill);

        // 원거리 무기는 첫 발을 쏘기 전에 몸을 앞으로 기울인다. 이 스킬에서 새로 기다리는 시간은 여기뿐이다
        if (skill.skillClass == SkillClass.Archer && skill.skillId == "archer.marktarget")
            foreach (var target in targets) if (IsAlive(target)) ArcherAimVfx.Begin(owner, target, false, .65f + (settings.projectileEffect != null ? settings.projectileEffect.Duration(owner.transform.position, target.transform.position) : settings.ImpactDelay(0)));
        float prepare = UnitAttackMotion.PrepareFor(player, facing);
        GameSfx.ClassSkill(skill.skillClass);
        if (prepare > 0f) yield return new WaitForSeconds(prepare);

        // 급소 찌르기 등: 첫 타격 직전 칼끝이 번쩍인다 (조금만 기다린다)
        if (settings.flourish != null && settings.flourish.preStrikeGlint && targets.Exists(IsAlive))
        {
            Vector3 toward = targets.Find(IsAlive).transform.position - casterPosition;
            Vector3 tip = casterPosition + toward.normalized * 0.42f + Vector3.up * 0.32f;
            SkillFlourishVfx.Glint(tip, settings.flourish.color, 1.6f, 0.2f);
            yield return new WaitForSeconds(0.09f);
        }

        bool cancelled = false;
        // 연속 공격 연출(집중 연격 등). 켜 둔 스킬만, 튕기는 화살은 제외
        WeaponSkillSettings.ComboStyle combo = settings.combo != null && settings.combo.enabled && settings.hits > 1 &&
            settings.shape != WeaponSkillShape.Chain ? settings.combo : null;
        int comboHits = 0, comboDamage = 0;
        EnemyController comboTarget = null;
        // 튕기는 화살은 아래 연속 타격 반복 대신 구간마다 한 번씩 맞힌다
        bool chain = settings.shape == WeaponSkillShape.Chain;
        if (chain)
        {
            UnitAttackMotion.PlayFor(player, facing);
            yield return ChainShot(skill, owner, casterPosition, cells, grid);
            cancelled = !OwnerAlive(owner);
        }
        for (int hit = 0; !chain && hit < settings.hits && !cancelled; hit++)
        {
            if (!OwnerAlive(owner)) break;
            // An empty-target charge ends with movement, without a phantom shield hit.
            if (settings.warriorAction == WarriorSkillAction.ShieldCharge && targets.Count == 0) break;
            // 연속 타격 중 대상이 모두 쓰러지면 남은 타격(연출 포함)은 하지 않는다
            if (hit > 0 && targets.Count > 0 && !targets.Exists(IsAlive)) break;
            // 타격마다 몸 움직임을 한 번 시작한다. 빗나가도 같다. 방향이 없으면(자기 칸, 대상 없음) 바라보는 쪽으로 기울기만 한다
            UnitAttackMotion.PlayFor(player, facing);
            // 빨라지는 타격(마무리 전)에는 잔상을 남긴다
            if (combo != null && hit >= combo.afterimageFromHit && hit < settings.hits - 1)
                FlurryComboVfx.Afterimage(owner, combo.slashColor, combo.afterimageLife);
            if (hit == 0 && settings.targetWindupEffect != null)
                foreach (EnemyController target in targets)
                    if (IsAlive(target))
                    {
                        Vector3 shadowPoint = target.transform.position + (target.transform.position - casterPosition).normalized * .25f;
                        var shadow = Spawn(settings.targetWindupEffect, shadowPoint);
                        if (shadow != null && shadow.TryGetComponent(out RogueAssassinationVfx actor)) actor.Play(owner, target, settings.impactDelay);
                        else if (shadow != null) shadow.Play(shadowPoint, shadowPoint, settings.tint);
                    }
            if (settings.warriorAction != WarriorSkillAction.None)
                yield return WarriorSkillVfx.BeforeHit(settings, owner, cells, selected);
            SkillEffectView swingEffect = settings.warriorAction == WarriorSkillAction.None ? settings.SwingEffect(hit) : null;
            if (swingEffect != null)
            {
                if (settings.shape == WeaponSkillShape.Around && settings.swingOnceAround)
                {
                    // 회전 베기 그림 한 장을 내 위치에서 한 번 재생한다
                    var spin = Spawn(swingEffect, casterPosition);
                    if (spin != null) spin.Play(casterPosition, casterPosition, settings.tint);
                }
                else if (settings.shape == WeaponSkillShape.Around)
                {
                    // 주변 8칸 공격은 네 방향으로 동시에 휘둘러 회전 베기처럼 보이게 한다.
                    for (int quarter = 0; quarter < 4; quarter++)
                        PlaySwing(swingEffect, settings, casterPosition, WeaponSkillArea.Rotate(Vector3Int.right, quarter * 2), selectedPosition, false);
                }
                else if (skill.skillId == "warrior.quickslash")
                {
                    Vector3 direction = grid.transform.TransformVector((Vector3)facing).normalized;
                    var sweep = Spawn(swingEffect, casterPosition);
                    if (sweep != null)
                    {
                        var fit = sweep.GetComponent<QuickSlashSweepVfx>();
                        if (fit != null && fit.FitNatural(grid, direction, cells, out Vector3 point))
                            sweep.Play(point - direction, point, settings.tint);
                        else
                            sweep.Play(casterPosition - direction, casterPosition, settings.tint);
                    }
                }
                else PlaySwing(swingEffect, settings, casterPosition, facing, selectedPosition, hit % 2 == 1);
            }

            // 발사체가 각 대상 칸을 지나가는 시간에 맞춰 가까운 대상부터 한 번씩 피해를 준다.
            float end = settings.projectileEffect != null
                ? LaunchProjectiles(settings, casterPosition, selectedPosition, cells, grid)
                : settings.ImpactDelay(hit);
            float elapsed = 0;
            SkillEffectView impactEffect = settings.ImpactEffect(hit);
            foreach (ScheduledHit scheduled in HitSchedule(settings, casterPosition, selectedPosition, targets, grid, hit))
            {
                if (scheduled.time > elapsed)
                {
                    yield return new WaitForSeconds(scheduled.time - elapsed);
                    elapsed = scheduled.time;
                }
                if (!OwnerAlive(owner)) { cancelled = true; break; }
                if (!IsAlive(scheduled.enemy)) continue; // 이미 죽었거나 파괴된 대상은 건너뛴다
                Vector3 point = scheduled.enemy.transform.position;
                // 표식은 피해 없이 상태만 건다
                if (!settings.DealsDamage) SkillHitEffects.Mark(skill, scheduled.enemy);
                CombatResult result = settings.DealsDamage ? ApplyHit(skill, owner, scheduled.enemy, hit) : null;
                // 빗나가면 명중 효과를 띄우지 않는다
                if (impactEffect != null && result != null && result.hit)
                {
                    var impact = Spawn(impactEffect, point);
                    if (impact != null)
                    {
                        Vector3 impactPoint = settings.impactAtTargetNeck ? RogueAssassinationVfx.NeckPoint(scheduled.enemy) : settings.orientImpactToAttack ? point + Vector3.up * .28f : point;
                        Vector3 from = settings.orientImpactToAttack ? impactPoint - (point - casterPosition).normalized : impactPoint;
                        impact.Play(from, impactPoint, settings.tint);
                    }
                }
                // Mana Drain 등: 실제로 MP를 되찾는 타격이면 적에게서 푸른 알갱이가 날아와 스며든다
                if (result != null && result.hit && settings.manaRestoreOnHit > 0)
                    SkillFlourishVfx.Stream(point, owner.transform, new Color(0.45f, 0.7f, 1f, 0.95f));
                if (combo != null && result != null && result.hit)
                {
                    comboHits++;
                    comboDamage += Mathf.Max(0, result.damage);
                    comboTarget = scheduled.enemy;
                    FlurryComboVfx.PlayHit(combo, owner, casterPosition, point, hit, settings.hits, hit == settings.hits - 1);
                }
                if (result != null && result.hit && settings.warriorAction == WarriorSkillAction.ShieldCharge &&
                    !IsAlive(scheduled.enemy) && SkillMovement.IsFreeCell(player, selected) &&
                    Mathf.Abs(selected.x - player.CurrentCell.x) + Mathf.Abs(selected.y - player.CurrentCell.y) == 1)
                    yield return player.SkillCharge(new[] { selected });
                if (result != null && result.hit && settings.pushOnHit && IsAlive(scheduled.enemy))
                {
                    Vector3Int formerCell = scheduled.enemy.CurrentCell;
                    yield return scheduled.enemy.PushAway(player.CurrentCell);
                    if (settings.warriorAction == WarriorSkillAction.ShieldCharge && scheduled.enemy != null && scheduled.enemy.CurrentCell != formerCell)
                        yield return player.SkillCharge(new[] { formerCell });
                }
            }
            if (cancelled || !OwnerAlive(owner)) break;
            // 강타·처형: 첫 타격 때 고른 칸 바닥에 금이 간다(맞든 빗나가든)
            if (hit == 0 && settings.flourish != null && settings.flourish.groundCrack)
            {
                Vector3 swing = selectedPosition - casterPosition;
                float crackAngle = swing.sqrMagnitude > 0.0001f ? Mathf.Atan2(swing.y, swing.x) * Mathf.Rad2Deg : 0f;
                SkillFlourishVfx.Crack(selectedPosition + Vector3.down * 0.18f, crackAngle + 90f, 1.2f);
                SkillFlourishVfx.Crack(selectedPosition + Vector3.down * 0.18f, crackAngle + 20f, 0.8f);
            }
            // 직선 화살처럼 마지막 대상 뒤까지 날아가는 연출이 끝날 때까지 기다린다
            if (end > elapsed) yield return new WaitForSeconds(end - elapsed);
            // 다음 발의 준비 동작은 아래 간격 안에서 끝낸다(간격은 그대로). 대상이 모두 쓰러졌으면 다음 타격이 없으므로 기울지 않는다
            // 연속 공격 연출이 있으면 간격 표(점점 빨라지다 마무리 전 멈춤)를 쓴다
            float interval = combo != null ? combo.Interval(hit, settings.hitInterval) : settings.hitInterval;
            if (hit + 1 < settings.hits && (targets.Count == 0 || targets.Exists(IsAlive))) UnitAttackMotion.QueuePrepareFor(player, facing, interval);
            if (hit + 1 < settings.hits) yield return new WaitForSeconds(interval);
        }
        if (combo != null && combo.showTotal && comboHits > 1 && comboTarget != null && !cancelled)
            FlurryComboVfx.ShowTotal(comboTarget, comboHits, comboDamage, combo.slashColor);

        // 물러나기: 공격(명중 여부와 상관없이) 뒤 미리 정한 한 칸으로. 그사이 막혔으면 움직이지 않는다
        if (settings.extra == WeaponSkillExtra.Retreat && !retreatingShot && !cancelled)
            yield return WalkPath(owner, path);

        yield return new WaitForSeconds(settings.recoveryDelay);
        CompleteAction(skill, owner, effects);
    }

    private void CompleteAction(UISkillData skill, PlayerSkills owner, SkillCombatEffects effects)
    {
        casting = null;
        FinishCast();
        if (OwnerAlive(owner) && TurnManager.Instance != null)
        {
            if (effects != null) effects.FinishCast(skill);
            TurnManager.Instance.EndPlayerTurn();
            if (skill.cooldownTurns > 0) cooldowns[skill] = owner.CooldownTurns(skill);
            RefreshCooldown(skill);
        }
    }

    // The queued shot has already paid MP, cooldown and the preparation turn.
    public IEnumerator ReleaseSniper(UISkillData skill, PlayerSkills owner, EnemyController target, ArcherAimVfx preparedAim = null)
    {
        if (!OwnerAlive(owner) || !IsAlive(target)) { if (preparedAim != null) preparedAim.Cancel(); yield break; }
        var aim=preparedAim != null ? preparedAim : ArcherAimVfx.Begin(owner,target,true);
        bool landed=false;
        try
        {
        Vector3 from=owner.transform.position, to=target.transform.position;
        var effects=owner.GetComponent<SkillCombatEffects>();
        if(effects!=null)effects.BeginCast(skill);
        UnitAttackMotion.PlaySniperFor(owner.Player,to-from);
        if (aim != null) aim.Release(to-from);
        var projectile=skill.weaponSkill.projectileEffect;
        if(projectile!=null && Application.isPlaying)
        {
            var flight=Spawn(projectile,from);
            if(flight!=null)yield return flight.PlayAndWait(from,to,skill.weaponSkill.tint);
        }
        if(OwnerAlive(owner) && IsAlive(target) && owner.Player.HasFireLineOfSight(owner.Player.CurrentCell,target.CurrentCell))
        {
            CombatResult result=ApplyHit(skill,owner,target);
            if(result!=null && result.hit && Application.isPlaying)
            {
                landed=true;if(aim!=null)aim.Impact();
                if(skill.weaponSkill.impactEffect!=null)Spawn(skill.weaponSkill.impactEffect,to)?.Play(to,to,skill.weaponSkill.tint);
                var camera=FindAnyObjectByType<CameraFollow>();if(camera!=null)camera.Shake(.045f,.1f);
            }
        }
        if(effects!=null)effects.FinishCast(skill);
        }
        finally { if(aim!=null && !landed)aim.Finish(); }
    }

    // 튕기는 화살(Chain). 시전 때 고정한 칸 순서대로 직전 대상 → 다음 대상으로 한 구간씩 날고, 도착할 때마다 그 적에게 한 번만 맞힌다.
    // 그사이 쓰러진 대상은 맞히지 않고 지나간다(새 대상을 찾지 않는다). 발사체가 없으면 구간마다 impactDelay
    private static IEnumerator ChainShot(UISkillData skill, PlayerSkills owner, Vector3 caster, List<Vector3Int> cells, Grid grid)
    {
        WeaponSkillSettings settings = skill.weaponSkill;
        List<EnemyController> enemies = cells.Select(cell => EnemyController.GetEnemyAtCell(cell)).ToList();
        SkillEffectView impactEffect = settings.ImpactEffect(0);
        Vector3 from = caster;
        for (int i = 0; i < cells.Count; i++)
        {
            Vector3 to = grid.GetCellCenterWorld(cells[i]);
            float time = settings.ImpactDelay(0);
            if (settings.projectileEffect != null)
            {
                time = settings.projectileEffect.Duration(from, to);
                var projectile = Spawn(settings.projectileEffect, from);
                if (projectile != null) projectile.Play(from, to, settings.tint);
            }
            if (time > 0) yield return new WaitForSeconds(time);
            if (!OwnerAlive(owner)) yield break;
            from = to;
            EnemyController enemy = enemies[i];
            if (!IsAlive(enemy)) continue;
            if (!settings.DealsDamage) SkillHitEffects.Mark(skill, enemy);
            CombatResult result = settings.DealsDamage ? ApplyHit(skill, owner, enemy) : null;
            if (impactEffect != null && result != null && result.hit)
            {
                var impact = Spawn(impactEffect, to);
                if (impact != null) impact.Play(to, to, settings.tint);
            }
        }
    }

    // 미리 정한 경로를 한 칸씩 걷는다. 막히거나 시전자가 쓰러지면 멈춘다. 턴은 넘기지 않는다
    private static IEnumerator WalkPath(PlayerSkills owner, List<Vector3Int> path)
    {
        foreach (Vector3Int step in path)
        {
            if (!OwnerAlive(owner)) yield break;
            yield return owner.Player.SkillStep(step);
            if (owner.Player.CurrentCell != step) yield break;
        }
    }

    // 발사체가 날아갈 착지점. 화살비=각 칸, 직선=마지막 칸, 부채꼴=줄기마다 마지막 칸(origin: 시전자 칸), 그 외=고른 칸
    public static List<Vector3> ProjectileLandings(WeaponSkillSettings settings, Vector3 selected, List<Vector3Int> cells, Grid grid,
        Vector3Int? origin = null)
    {
        var landings = new List<Vector3>();
        if (settings.projectileFromSky)
            foreach (Vector3Int cell in cells) landings.Add(grid.GetCellCenterWorld(cell));
        else if (settings.shape == WeaponSkillShape.Line && cells.Count > 0)
            landings.Add(grid.GetCellCenterWorld(cells[cells.Count - 1]));
        else if (settings.shape == WeaponSkillShape.Fan && origin.HasValue)
            foreach (Vector3Int cell in RayEnds(cells, origin.Value)) landings.Add(grid.GetCellCenterWorld(cell));
        else
            landings.Add(selected);
        return landings;
    }

    // 부채꼴 칸을 시전자 기준 방향(줄기)으로 나눠 줄기마다 가장 먼 칸. 화살이 영향 칸 끝까지 날아간다
    public static List<Vector3Int> RayEnds(List<Vector3Int> cells, Vector3Int origin)
    {
        var ends = new Dictionary<Vector3Int, Vector3Int>();
        foreach (Vector3Int cell in cells)
        {
            Vector3Int direction = WeaponSkillArea.Direction(origin, cell);
            if (!ends.TryGetValue(direction, out Vector3Int far) ||
                EnemyController.GridDistance(origin, cell) > EnemyController.GridDistance(origin, far))
                ends[direction] = cell;
        }
        return new List<Vector3Int>(ends.Values);
    }

    // 대상마다 피해 시각. 연출 발사체와 같은 출발점·경로·속도로 계산하고, 가까운(먼저 닿는) 대상부터 정렬한다.
    // hitIndex: 몇 번째 타격인지. 근접 마지막 타격은 finisherImpactDelay를 쓸 수 있다.
    public static List<ScheduledHit> HitSchedule(WeaponSkillSettings settings, Vector3 caster, Vector3 selected, List<EnemyController> targets, Grid grid, int hitIndex = 0)
    {
        var schedule = new List<ScheduledHit>();
        foreach (EnemyController enemy in targets)
        {
            if (enemy == null) continue;
            Vector3 point = grid.GetCellCenterWorld(enemy.CurrentCell);
            float time = settings.ImpactDelay(hitIndex);
            if (settings.projectileEffect != null)
            {
                Vector3 from = settings.projectileFromSky ? point + SkyOffset : caster;
                // 단일 대상은 고른 칸으로 쏘므로 그 칸 기준. 직선은 같은 직선 위라 지나가는 시각과 같다.
                Vector3 to = settings.shape == WeaponSkillShape.Single ? selected : point;
                time = settings.projectileEffect.Duration(from, to);
            }
            schedule.Add(new ScheduledHit { time = time, enemy = enemy });
        }
        // 같은 시각이면 원래 순서를 유지한다(안정 정렬)
        return schedule.Select((entry, index) => (entry, index))
            .OrderBy(pair => pair.entry.time).ThenBy(pair => pair.index)
            .Select(pair => pair.entry).ToList();
    }

    // 발사체를 띄우고 가장 늦게 도착하는 시간을 돌려준다. 발사체가 먼저 파괴되어도 이 시간만 기다린다.
    private static float LaunchProjectiles(WeaponSkillSettings settings, Vector3 caster, Vector3 selected, List<Vector3Int> cells, Grid grid)
    {
        float longest = 0;
        foreach (Vector3 to in ProjectileLandings(settings, selected, cells, grid, grid.WorldToCell(caster)))
        {
            Vector3 from = settings.projectileFromSky ? to + SkyOffset : caster;
            longest = Mathf.Max(longest, settings.projectileEffect.Duration(from, to));
            var projectile = Spawn(settings.projectileEffect, from);
            if (projectile != null) projectile.Play(from, to, settings.tint);
        }
        return longest;
    }

    // 연출 오브젝트는 게임 실행 중에만 만든다. 편집 모드 검사에서 열린 장면에 효과가 남지 않게 한다.
    private static SkillEffectView Spawn(SkillEffectView prefab, Vector3 at) =>
        Application.isPlaying ? Instantiate(prefab, at, Quaternion.identity) : null;

    // mirrored: 두 번째 타격은 위아래를 뒤집어 반대 방향으로 휘두른 것처럼 보이게 한다.
    private static void PlaySwing(SkillEffectView effect, WeaponSkillSettings settings, Vector3 caster, Vector3Int facing, Vector3 selected, bool mirrored)
    {
        Vector3 direction = ((Vector3)facing).normalized;
        Vector3 at = settings.swingAtTarget ? selected : caster + direction * (effect != null && effect.HasDirectionalSwing ? 0f : settings.swingOffset);
        var swing = Spawn(effect, at);
        if (swing == null) return;
        if (mirrored && !swing.KeepsOverheadArc && !swing.HasDirectionalSwing)
        {
            Vector3 scale = swing.transform.localScale;
            scale.y = -scale.y;
            swing.transform.localScale = scale;
        }
        // 정렬용 방향은 플레이어 → 재생 위치. 대상 칸에서 재생해도 플레이어 쪽에서 휘두른다.
        swing.Play(at - direction, at, settings.tint);
    }

    private static bool OwnerAlive(PlayerSkills owner) => owner != null && owner.Stats != null && !owner.Stats.IsDead;

    private void FinishCast()
    {
        IsCasting = false;
        if (inputBlocker != null) inputBlocker.SetActive(false);
    }

    // 저장·씬 이동 데이터의 남은 대기 턴을 넣는다 (SkillPreview.RestoreCooldown이 부른다)
    public void RestoreCooldown(UISkillData skill, int turns)
    {
        if (skill == null) return;
        if (turns > 0) cooldowns[skill] = turns;
        else cooldowns.Remove(skill);
        RefreshCooldown(skill);
    }

    private void TickCooldowns()
    {
        if (cooldowns.Count == 0) return;
        foreach (UISkillData skill in new List<UISkillData>(cooldowns.Keys))
        {
            if (cooldowns[skill] <= 1) cooldowns.Remove(skill);
            else cooldowns[skill]--;
            RefreshCooldown(skill);
        }
    }

    private void RefreshCooldown(UISkillData skill)
    {
        if (hud != null) hud.SetSkillCooldown(skill.skillId, CooldownLeft(skill), ClassBalanceTalents.ActivePlayer()?.GetComponent<PlayerSkills>() is PlayerSkills owner ? owner.CooldownTurns(skill) : skill.cooldownTurns);
    }
}
