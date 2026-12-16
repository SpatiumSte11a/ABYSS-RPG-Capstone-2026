using UnityEngine;

// Refreshes, never stacks. The casting action does not spend a duration turn.
public sealed class RogueEvasionStatus : MonoBehaviour
{
    public int TurnsLeft { get; private set; }
    public int DodgePercent { get; private set; }
    private bool fresh;
    private TurnManager turns;
    private UnitStats owner;
    private Sprite[] frames;
    private SpriteRenderer visual;
    private float elapsed;

    public static int Bonus(Component unit) => unit != null && unit.TryGetComponent(out RogueEvasionStatus status) &&
        status.isActiveAndEnabled && status.TurnsLeft > 0 && status.owner != null && !status.owner.IsDead ? status.DodgePercent : 0;

    public static void Apply(UnitStats unit, int percent, int duration, Sprite[] sprites = null)
    {
        if (unit == null || unit.IsDead || duration <= 0) return;
        var status=unit.GetComponent<RogueEvasionStatus>();
        if(status==null)status=unit.gameObject.AddComponent<RogueEvasionStatus>();
        status.owner=unit;status.DodgePercent=Mathf.Clamp(percent,0,100);
        status.TurnsLeft=duration;status.fresh=true;status.frames=sprites;status.elapsed=0;
        status.Subscribe();status.RefreshVisual();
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
        if(TurnsLeft>0 && --TurnsLeft==0){DodgePercent=0;RefreshVisual();}
    }
    private void Update()
    {
        if(owner==null||owner.IsDead){TurnsLeft=0;DodgePercent=0;}
        RefreshVisual();elapsed+=Time.deltaTime;
        if(visual!=null)visual.sprite=frames[Mathf.FloorToInt(elapsed*8)%frames.Length];
    }
    private void RefreshVisual()
    {
        bool active=isActiveAndEnabled&&TurnsLeft>0&&owner!=null&&!owner.IsDead&&frames!=null&&frames.Length>0;
        if(!active){if(visual!=null)Destroy(visual.gameObject);visual=null;return;}
        if(!Application.isPlaying||visual!=null)return;
        var go=new GameObject("Evasive Step Status");go.transform.SetParent(transform,false);go.transform.localPosition=Vector3.up*.9f;
        visual=go.AddComponent<SpriteRenderer>();visual.sprite=frames[0];visual.sortingLayerName="Effects";visual.sortingOrder=210;
        visual.color=new Color(.65f,.75f,.85f,.8f);
    }
    private void OnDisable()
    {
        if(turns!=null)turns.PlayerTurnEnded-=Tick;turns=null;TurnsLeft=DodgePercent=0;
        if(visual!=null)Destroy(visual.gameObject);visual=null;
    }
}
