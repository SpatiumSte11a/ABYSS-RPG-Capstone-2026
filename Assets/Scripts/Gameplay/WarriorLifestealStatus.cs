using Abyss.UI;
using UnityEngine;

// Explicit direct-hit reports only. Ground fire, burns, poison and traps never call this status.
public sealed class WarriorLifestealStatus : MonoBehaviour
{
    public int TurnsLeft { get; private set; }
    public int Percent { get; private set; }
    private UnitStats owner;
    private TurnManager turns;
    private bool fresh;
    private float fraction;
    private Sprite[] frames;
    private SpriteRenderer visual;
    private float elapsed;

    public static void Apply(PlayerSkills player, UISkillData skill)
    {
        if(player==null||player.Stats==null||player.Stats.IsDead||skill==null)return;
        var status=player.GetComponent<WarriorLifestealStatus>();
        if(status==null)status=player.gameObject.AddComponent<WarriorLifestealStatus>();
        // Percent is scaled by WIS once, when the buff is applied (SkillRecovery).
        status.owner=player.Stats;status.Percent=Mathf.Clamp(SkillRecovery.Scale(skill.weaponSkill.lifestealPercent,player.gameObject),0,35);
        status.TurnsLeft=Mathf.Max(1,skill.weaponSkill.buffTurns);status.fresh=true;status.fraction=0;
        status.frames=skill.weaponSkill.buffFrames;status.elapsed=0;status.Subscribe();status.RefreshVisual();
    }
    // 'applied' is the HP actually removed, after armor, blocks and the remaining-HP cap.
    public static int OnDirectDamage(UnitStats attacker,UnitStats target,int applied)
    {
        if(applied<=0||attacker==null||target==null||attacker==target||attacker.IsDead||
            !attacker.TryGetComponent<PlayerController>(out _)||!target.TryGetComponent<EnemyController>(out _)||
            !attacker.TryGetComponent(out WarriorLifestealStatus status)||!status.isActiveAndEnabled||status.TurnsLeft<=0)return 0;
        status.fraction+=applied*status.Percent/100f;
        int heal=Mathf.FloorToInt(status.fraction+.00001f);status.fraction-=heal;
        // Never bank healing while already full; only sub-HP rounding remainder carries between hits.
        if(heal<=0)return 0;
        int before=attacker.CurrentHealth;attacker.Heal(heal);return attacker.CurrentHealth-before;
    }
    private void Subscribe()
    {
        if(turns==TurnManager.Instance)return;
        if(turns!=null)turns.PlayerTurnEnded-=Tick;
        turns=TurnManager.Instance;if(turns!=null)turns.PlayerTurnEnded+=Tick;
    }
    public void Tick()
    {
        if(fresh){fresh=false;return;}
        if(TurnsLeft>0&&--TurnsLeft==0){Percent=0;fraction=0;RefreshVisual();}
    }
    private void Update()
    {
        if(owner==null||owner.IsDead){TurnsLeft=0;Percent=0;fraction=0;}
        RefreshVisual();elapsed+=Time.deltaTime;
        if(visual!=null)visual.sprite=frames[Mathf.FloorToInt(elapsed*8)%frames.Length];
    }
    private void RefreshVisual()
    {
        bool active=isActiveAndEnabled&&owner!=null&&!owner.IsDead&&TurnsLeft>0&&frames!=null&&frames.Length>0;
        if(!active){if(visual!=null)Destroy(visual.gameObject);visual=null;return;}
        if(!Application.isPlaying||visual!=null)return;
        var go=new GameObject("Bloodthirst Status");go.transform.SetParent(transform,false);go.transform.localPosition=new Vector3(.32f,.85f,0);
        visual=go.AddComponent<SpriteRenderer>();visual.sprite=frames[0];visual.sortingLayerName="Effects";visual.sortingOrder=210;visual.color=new Color(.7f,.35f,.4f,.8f);
    }
    private void OnDisable()
    {
        if(turns!=null)turns.PlayerTurnEnded-=Tick;turns=null;TurnsLeft=Percent=0;fraction=0;
        if(visual!=null)Destroy(visual.gameObject);visual=null;
    }
}
