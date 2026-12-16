using System.Collections;
using Abyss.UI;
using UnityEngine;

public sealed class PendingSniperShot : MonoBehaviour
{
    private PlayerSkills owner;
    private WeaponSkillController controller;
    private EnemyController target;
    private UISkillData skill;
    private Vector3Int origin;
    private TurnManager turns;
    private GameObject preparation;
    private ArcherAimVfx aiming;
    private UnitStats subscribedStats;
    public bool HasPending => skill!=null;
    public void Queue(WeaponSkillController source,UISkillData next,PlayerSkills caster,EnemyController enemy)
    {
        Cancel();aiming=ArcherAimVfx.Begin(caster,enemy,true);controller=source;skill=next;owner=caster;target=enemy;origin=caster.Player.CurrentCell;
        subscribedStats=caster.Stats;subscribedStats.Died+=Cancel;
        turns=TurnManager.Instance;if(turns!=null)turns.BeforePlayerTurn+=Resolve;
        if(Application.isPlaying && next.icon!=null)
        {
            var image=WarriorSkillVfx.Sprite(next.icon,transform.position+Vector3.up*.95f,.45f,"Sniper Preparation");
            preparation=image.gameObject;preparation.transform.SetParent(transform,true);
        }
    }
    // A frozen archer cannot fire the prepared shot; the shot is cancelled like moving away.
    public bool CanRelease => HasPending && owner!=null && owner.Stats!=null && !owner.Stats.IsDead && !FrozenStatus.IsFrozenUnit(owner.Stats) &&
        owner.Player!=null && owner.Player.CurrentCell==origin && target!=null &&
        target.TryGetComponent(out UnitStats stats) && !stats.IsDead &&
        SkillWeaponRules.UnavailableReason(skill,owner)==null &&
        CombatSystem.IsInAttackRange(origin,target.CurrentCell,WeaponSkillArea.Range(skill,owner.Player)) &&
        owner.Player.HasFireLineOfSight(origin,target.CurrentCell) && controller!=null && controller.Visible(target.CurrentCell);
    private void Update(){if(HasPending && (owner==null || owner.Player==null || owner.Player.CurrentCell!=origin))Cancel();}
    public IEnumerator Resolve()
    {
        if(controller!=null)controller.RefreshVisibility();
        if(!CanRelease){Cancel();yield break;}
        var savedSkill=skill;var savedOwner=owner;var savedTarget=target;var savedController=controller;
        // Transfer the existing darkness and reticle to the arrow; do not blink on release.
        var preparedAim = aiming; aiming = null;
        Cancel();
        try { yield return savedController.ReleaseSniper(savedSkill,savedOwner,savedTarget,preparedAim); }
        finally { if (preparedAim != null) preparedAim.Finish(); }
    }
    public void Cancel()
    {
        if(turns!=null)turns.BeforePlayerTurn-=Resolve;turns=null;
        if(subscribedStats!=null)subscribedStats.Died-=Cancel;subscribedStats=null;
        skill=null;target=null;owner=null;controller=null;
        if(preparation!=null)Destroy(preparation);preparation=null;
        if(aiming!=null)aiming.Cancel();aiming=null;
    }
    private void OnDisable()=>Cancel();
    private void OnDestroy()=>Cancel();
}
