using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Regular enemies inside lose aggro. Enemy ranged accuracy penalties only apply to regular enemies outside.
public sealed class SmokeScreen : MonoBehaviour
{
    private static readonly List<SmokeScreen> screens = new();
    public static int Version { get; private set; }
    public Grid Grid { get; private set; }
    public Vector3Int Cell { get; private set; }
    public int TurnsLeft { get; private set; }
    public float AccuracyPenalty { get; private set; } = 30f;
    // 독 연막(도적 Smoke). 0이면 독 없음(연막 도약 등 일반 연막)
    public int PoisonDamage { get; private set; }
    public int PoisonTurns { get; private set; }
    private PlayerProgression poisonSource;
    private GameObject poisonEffect;
    private TurnManager poisonTurnManager;
    // 독 연막은 독안개처럼 아주 살짝 보라빛 (일반 연막은 흰색 그대로). 투명도는 일반 연막과 같다
    private static readonly Color PoisonTint = new Color(0.9f, 0.82f, 1f, 0.72f);
    private TurnManager turns;
    private Sprite[] frames;
    private SpriteRenderer visual;
    private float elapsed;

    // A 3x3 patch centered on the departure cell, clipped by walls and opaque props.
    public static List<SmokeScreen> CreateArea(Grid grid, Vector3Int center, int duration, Sprite[] art, Tilemap floor, Tilemap walls, float accuracyPenalty = 30f)
    {
        var result = new List<SmokeScreen>(9);
        if (grid == null || floor == null || walls == null) return result;
        for (int y=-1; y<=1; y++) for (int x=-1; x<=1; x++)
        {
            Vector3Int cell=center+new Vector3Int(x,y,0);
            if (!floor.HasTile(cell) || DungeonCellRules.BlocksVision(cell,walls)) continue;
            if (x!=0 && y!=0 && DungeonCellRules.BlocksVision(center+new Vector3Int(x,0,0),walls) &&
                DungeonCellRules.BlocksVision(center+new Vector3Int(0,y,0),walls)) continue;
            result.Add(Create(grid,cell,duration,art,accuracyPenalty));
        }
        return result;
    }

    // 일반 연막과 같지만, 안에 있는 적에게 독(SkillPoisonStatus)을 묻힌다.
    // 펼치는 순간 안에 있는 적, 그리고 연막이 남아 있는 동안 연막 안에서 자기 턴을 시작하는 적이 중독된다(남은 턴은 새로 맞춤, 중첩 없음).
    // 보스도 독 연막의 중독은 받는다.
    public static List<SmokeScreen> CreatePoisonArea(Grid grid, Vector3Int center, int duration, Sprite[] art, Tilemap floor, Tilemap walls,
        float accuracyPenalty, int poisonDamage, int poisonTurnCount, PlayerProgression source, GameObject tickEffect)
    {
        List<SmokeScreen> result = CreateArea(grid, center, duration, art, floor, walls, accuracyPenalty);
        if (poisonDamage <= 0 || poisonTurnCount <= 0) return result;
        foreach (SmokeScreen smoke in result) smoke.AddPoison(poisonDamage, poisonTurnCount, source, tickEffect);
        return result;
    }

    private void AddPoison(int damage, int turnCount, PlayerProgression source, GameObject tickEffect)
    {
        PoisonDamage = Mathf.Max(PoisonDamage, damage);
        PoisonTurns = Mathf.Max(PoisonTurns, turnCount);
        poisonSource = source;
        if (tickEffect != null) poisonEffect = tickEffect;
        if (visual != null) visual.color = PoisonTint;
        if (poisonTurnManager == null && TurnManager.Instance != null)
        {
            poisonTurnManager = TurnManager.Instance;
            // Poison refresh is scheduled before UnitTurnStarted by TurnManager.
        }
        PoisonEnemyAt(Cell);
    }

    public static void RefreshPoisonBeforeTurn(UnitStats unit, Vector3Int cell)
    {
        if (unit == null || unit.IsDead || !unit.TryGetComponent(out EnemyController enemy)) return;
        SmokeScreen chosen = null;
        foreach (var smoke in screens)
            if (smoke != null && smoke.TurnsLeft > 0 && smoke.PoisonDamage > 0 && smoke.Cell == cell && smoke.Grid == enemy.MovementGrid &&
                (chosen == null || smoke.PoisonDamage > chosen.PoisonDamage)) chosen = smoke;
        if (chosen != null)
            SkillPoisonStatus.Apply(unit, chosen.PoisonDamage, chosen.PoisonTurns + 1, chosen.poisonSource, chosen.poisonEffect);
    }

    private void PoisonEnemyAt(Vector3Int cell)
    {
        if (PoisonDamage <= 0 || PoisonTurns <= 0) return;
        EnemyController enemy = EnemyController.GetEnemyAtCell(cell);
        if (enemy == null || enemy.IsDead || !enemy.TryGetComponent(out UnitStats stats)) return;
        SkillPoisonStatus.Apply(stats, PoisonDamage, PoisonTurns, poisonSource, poisonEffect);
    }

    public static SmokeScreen Create(Grid grid, Vector3Int cell, int duration, Sprite[] art, float accuracyPenalty = 30f)
    {
        foreach (var old in screens)
            if (old != null && old.Grid == grid && old.Cell == cell)
            { old.TurnsLeft = Mathf.Max(old.TurnsLeft,duration); old.AccuracyPenalty=Mathf.Max(old.AccuracyPenalty,Mathf.Clamp(accuracyPenalty,0,100)); return old; }
        var go = new GameObject("Smoke Screen");
        go.transform.SetParent(grid.transform,false);go.transform.position=grid.GetCellCenterWorld(cell);
        var smoke = go.AddComponent<SmokeScreen>();
        smoke.Grid=grid;smoke.Cell=cell;smoke.TurnsLeft=Mathf.Max(1,duration);smoke.frames=art;
        smoke.AccuracyPenalty=Mathf.Clamp(accuracyPenalty,0,100);
        screens.Add(smoke);Version++;
        foreach(var enemy in EnemyController.AllEnemies) EnemyPerception.ReleaseSmokeAggro(enemy);
        smoke.elapsed=((cell.x*13 ^ cell.y*7)&7)*.125f;
        smoke.turns=TurnManager.Instance;
        if(smoke.turns!=null)smoke.turns.RoundCompleted+=smoke.Tick;
        if(Application.isPlaying && art!=null && art.Length>0)
        {
            smoke.visual=go.AddComponent<SpriteRenderer>();smoke.visual.sprite=art[0];
            smoke.visual.sortingLayerName="Effects";smoke.visual.sortingOrder=90;
            smoke.visual.color=new Color(1,1,1,.72f);go.transform.localScale=Vector3.one*.65f;
        }
        return smoke;
    }
    public static bool Contains(Vector3Int cell,Tilemap walls)
    {
        if(walls==null || screens.Count==0)return false;
        var grid=walls.GetComponentInParent<Grid>(true);
        foreach(var smoke in screens)
            if(smoke!=null && smoke.TurnsLeft>0 && smoke.Grid==grid && smoke.Cell==cell)return true;
        return false;
    }
    public static float PenaltyAt(Vector3Int cell, Tilemap walls)
    {
        if(walls==null)return 0;
        float penalty=0;var grid=walls.GetComponentInParent<Grid>(true);
        foreach(var smoke in screens)
            if(smoke!=null && smoke.TurnsLeft>0 && smoke.Grid==grid && smoke.Cell==cell)
                penalty=Mathf.Max(penalty,smoke.AccuracyPenalty);
        return penalty;
    }
    public static float PlayerAttackPenalty(UnitStats attacker, UnitStats target)
    {
        if(attacker==null || target==null || !attacker.TryGetComponent(out PlayerController player) ||
            !target.TryGetComponent(out EnemyController enemy))return 0;
        var walls=player.MovementWalls;
        if(walls==null || enemy.Walls==null ||
            walls.GetComponentInParent<Grid>(true)!=enemy.Walls.GetComponentInParent<Grid>(true))return 0;
        // Both inside is a different state from shooting out through the boundary.
        if(Contains(enemy.CurrentCell,walls))return 0;
        return PenaltyAt(player.CurrentCell,walls);
    }
    public static float EnemyRangedPenalty(EnemyController attacker)
    {
        if (attacker == null || attacker.IsBoss || attacker.Player == null || Contains(attacker.CurrentCell, attacker.Walls)) return 0;
        return PenaltyAt(attacker.Player.CurrentCell,attacker.Walls);
    }
    // Spells that normally auto-hit only roll this additional miss from an inside caster toward an outside enemy.
    public static bool PlayerSpellHits(PlayerSkills owner, UnitStats target)
    {
        float penalty=owner!=null?PlayerAttackPenalty(owner.Stats,target):0;
        if(penalty<=0 || Random.Range(0f,100f)>=penalty)return true;
        if(target!=null)target.ApplyCombatResult(new CombatResult());
        return false;
    }
    public static bool EnemySpellHits(EnemyController owner)
    {
        float penalty=EnemyRangedPenalty(owner);
        if(penalty<=0 || Random.Range(0f,100f)>=penalty)return true;
        if(owner.PlayerStats!=null)owner.PlayerStats.ApplyCombatResult(new CombatResult());
        return false;
    }
    public void Tick()
    {
        if(TurnsLeft<=0)return;
        if(--TurnsLeft==0)
        {
            Release();
            if(Application.isPlaying)Destroy(gameObject);else DestroyImmediate(gameObject);
        }
    }
    private void Update()
    {
        if(visual==null || frames==null || frames.Length==0)return;
        elapsed+=Time.deltaTime;visual.sprite=frames[Mathf.FloorToInt(elapsed*8)%frames.Length];
    }
    private void Release()
    {
        if(screens.Remove(this))Version++;
        if(turns!=null)turns.RoundCompleted-=Tick;
        turns=null;
        // Poison refresh has no per-tile event subscription.
        poisonTurnManager=null;
    }
    private void OnDisable()=>Release();
    private void OnDestroy()=>Release();
}
