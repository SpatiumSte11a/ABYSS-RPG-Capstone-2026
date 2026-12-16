using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class ArcherBranchChecks
{
    private static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private static void Finish(IEnumerator action){while(action.MoveNext())if(action.Current is IEnumerator child)Finish(child);}
    private static UISkillData Load(string name)=>AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Archer/"+name+".asset");
    private static void Link(UnityEngine.Object target,string field,UnityEngine.Object value){var data=new SerializedObject(target);data.FindProperty(field).objectReferenceValue=value;data.ApplyModifiedPropertiesWithoutUndo();}
    public static void Run()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play Mode first.");
        int count=0;void Check(bool condition,string why){count++;if(!condition)throw new Exception("Archer branch: "+why);}
        var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("Archer branch checks");root.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        var tile=ScriptableObject.CreateInstance<Tile>();var bow=ScriptableObject.CreateInstance<EquipmentItemData>();
        var priorEnemies=EnemyController.AllEnemies.ToArray();var random=UnityEngine.Random.state;
        SmokeScreen smoke=null;
        try
        {
            EnemyController.AllEnemies.Clear();var grid=root.AddComponent<Grid>();
            Tilemap Map(string name){var child=new GameObject(name);child.transform.SetParent(root.transform);return child.AddComponent<Tilemap>();}
            var floor=Map("Floor");var walls=Map("Walls");var fogMap=Map("Fog");
            for(int x=-8;x<=8;x++)for(int y=-8;y<=8;y++){floor.SetTile(new Vector3Int(x,y),tile);fogMap.SetTile(new Vector3Int(x,y),tile);}
            var go=new GameObject("Player");go.transform.SetParent(root.transform);var stats=go.AddComponent<UnitStats>();typeof(UnitStats).GetMethod("Awake",Hidden).Invoke(stats,null);
            var player=go.AddComponent<PlayerController>();player.Initialize(grid,null,walls,floor);player.PlaceAtCell(Vector3Int.zero);
            var owner=go.AddComponent<PlayerSkills>();Link(owner,"player",player);Link(owner,"stats",stats);
            var equipment=go.AddComponent<EquipmentManager>();bow.slot=EquipmentSlot.Weapon;bow.attackType=AttackType.Ranged;bow.weaponFamily=WeaponFamily.Bow;bow.baseDamage=1;bow.attackRange=4;equipment.Equip(bow);
            var targetObject=new GameObject("Target");targetObject.transform.SetParent(root.transform);var defender=targetObject.AddComponent<UnitStats>();typeof(UnitStats).GetMethod("Awake",Hidden).Invoke(defender,null);
            var enemy=targetObject.AddComponent<EnemyController>();enemy.Initialize(grid,walls,floor,player);enemy.PlaceAtCell(Vector3Int.right*3);EnemyController.AllEnemies.Add(enemy);
            var controller=root.AddComponent<WeaponSkillController>();
            var precision=Load("MarkTarget");var sniper=Load("RepellingShot");var leap=Load("Multishot");
            Check(precision.displayName=="Precision Shot" && precision.weaponSkill.accuracyBonus==15,"precision has its own accuracy bonus");
            UnityEngine.Random.InitState(918);
            int plain=0, precise=0;
            for(int i=0;i<200;i++)
            {
                UnityEngine.Random.InitState(i);var normal=CombatSystem.ResolveAttack(stats,defender,1,0);
                UnityEngine.Random.InitState(i);var boosted=CombatSystem.ResolveAttack(stats,defender,1,precision.weaponSkill.accuracyBonus);
                if(normal.hit||normal.dodged)plain++;
                if(boosted.hit||boosted.dodged)precise++;
                Check(!(normal.hit||normal.dodged)||boosted.hit||boosted.dodged,"precision cannot turn a successful accuracy roll into a miss");
            }
            Check(precise>plain&&precise<200,"15-point precision improves accuracy without guaranteed hits");
            Check(sniper.weaponSkill.extra==WeaponSkillExtra.Sniper && sniper.power>precision.power,"sniper is the strongest single prepared shot");
            Check(Load("PinningShot").weaponSkill.extra==WeaponSkillExtra.Root && Load("PinningShot").weaponSkill.statusTurns==1,"binding arrow blocks movement for one turn");
            Check(Load("ScatterShot").weaponSkill.projectileFromSky && Load("ScatterShot").areaRadius==1,"arrow rain retains area projectiles");
            Check(Load("StormVolley").weaponSkill.shape==WeaponSkillShape.Chain && Load("StormVolley").weaponSkill.chainTargets==4,"ricochet has four unique targets at most");
            Check(!leap.weaponSkill.DealsDamage && leap.weaponSkill.moveSteps==3 && leap.weaponSkill.smokeTurns==2,"smoke leap is utility, three tiles and two turns");
            Check(SkillMovement.CanSmokeLeap(player,new Vector3Int(2,2),3),"diagonal leap to a free landing tile");
            Check(!SkillMovement.CanSmokeLeap(player,Vector3Int.right*4,3) && !SkillMovement.CanSmokeLeap(player,Vector3Int.zero,3),"leap rejects too far and own tile");
            Check(!SkillMovement.CanSmokeLeap(player,enemy.CurrentCell,3),"leap rejects an occupied destination");
            walls.SetTile(new Vector3Int(0,1),tile);Check(!SkillMovement.CanSmokeLeap(player,new Vector3Int(0,3),3),"leap cannot pass through a wall");walls.ClearAllTiles();
            Finish(player.SkillLeap(new Vector3Int(2,2)));Check(player.CurrentCell==new Vector3Int(2,2) && player.transform.position==grid.GetCellCenterWorld(player.CurrentCell) && !player.IsActing,"leap lands with no residual vertical offset");player.PlaceAtCell(Vector3Int.zero);
            smoke=SmokeScreen.Create(grid,Vector3Int.right,2,leap.weaponSkill.smokeFrames);
            Check(GridVision.HasLineOfSight(Vector3Int.zero,Vector3Int.right*3,walls) && GridVision.HasLineOfSight(Vector3Int.right*3,Vector3Int.zero,walls),"crossing smoke does not block sight");
            Check(player.CanBasicAttackCell(enemy.CurrentCell) && enemy.HasClearShot(enemy.CurrentCell,player.CurrentCell),"both outside may shoot across smoke");
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==0 && SmokeScreen.EnemyRangedPenalty(enemy)==0,"both outside receive no smoke penalty");
            Check(player.IsWalkableCell(Vector3Int.right),"smoke does not block walking");
            var chanceMethod=typeof(EnemyController).GetMethod("GetRangedHitChance",Hidden);
            float baseline=(float)chanceMethod.Invoke(enemy,new object[]{3});
            player.PlaceAtCell(Vector3Int.right);enemy.SetAlertState(EnemyAlertState.Hostile);EnemyPerception.BeginTurn(enemy);
            Check(enemy.IsHostile && EnemyPerception.CanSeePlayer(enemy),"outside enemy keeps aggro and sight of the player inside");
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==30 && SmokeScreen.EnemyRangedPenalty(enemy)==30,"player inside reduces outgoing attacks and incoming ranged accuracy");
            Check((float)chanceMethod.Invoke(enemy,new object[]{3})==Mathf.Max(0,baseline-30),"enemy ranged hit chance subtracts smoke penalty");
            var visible=new System.Collections.Generic.HashSet<Vector3Int>();FogVisibilityShadowcast.Compute(player.CurrentCell,6,walls,fogMap,visible);Check(visible.Contains(enemy.CurrentCell),"player in smoke can see outside targets");
            int missed=0,hit=0;UnityEngine.Random.InitState(918);
            for(int i=0;i<100;i++){var result=WeaponSkillDamage.Resolve(precision,stats,defender);if(result.hit)hit++;else if(!result.dodged)missed++;}
            Check(missed>0 && hit>0,"smoke reduces hit rate instead of forbidding the attack");
            enemy.Memory.HasLastKnownPlayerCell=true;enemy.Memory.LastKnownPlayerCell=player.CurrentCell;enemy.PlaceAtCell(Vector3Int.right);
            Check(!enemy.IsHostile && !enemy.Memory.HasLastKnownPlayerCell && !EnemyPerception.CanSeePlayer(enemy),"enemy entering smoke loses aggro and target memory even beside player");
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==0 && SmokeScreen.EnemyRangedPenalty(enemy)==0,"both inside: no boundary accuracy penalty");
            Check(SmokeScreen.PlayerSpellHits(owner,defender),"both inside: ordinary spell hit behavior remains");
            player.PlaceAtCell(Vector3Int.zero);
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==0 && !enemy.IsHostile,"only enemy inside: enemy loses aggro, outside player has no penalty");
            Check(!EnemyPerception.CanSeePlayer(enemy),"inside enemy cannot see the outside player");
            enemy.SetAlertState(EnemyAlertState.Hostile);Check(!enemy.IsHostile,"alerts cannot restore aggro while enemy remains inside smoke");
            EnemyPerception.UpdateDetection(enemy);Check(enemy.AlertState==EnemyAlertState.Unaware,"detection does not reacquire while blind");
            enemy.PlaceAtCell(Vector3Int.right*3);player.PlaceAtCell(Vector3Int.zero);
            smoke.Tick();Check(smoke.TurnsLeft==1 && SmokeScreen.Contains(Vector3Int.right,walls),"smoke survives the first round");smoke.Tick();smoke=null;
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==0,"expiry leaves no stale accuracy penalty");
            var area=SmokeScreen.CreateArea(grid,Vector3Int.zero,2,leap.weaponSkill.smokeFrames,floor,walls);
            Check(area.Count==9,"open floor creates exactly nine smoke cells");
            Check(area.All(p=>SmokeScreen.Contains(p.Cell,walls)) && SmokeScreen.Contains(new Vector3Int(-1,-1),walls) && SmokeScreen.Contains(new Vector3Int(1,1),walls),"all nine cells apply smoke membership");
            Check(!SmokeScreen.Contains(new Vector3Int(2,0),walls),"area stays within three by three");
            player.PlaceAtCell(new Vector3Int(-3,1));enemy.PlaceAtCell(new Vector3Int(3,1));
            Check(player.HasFireLineOfSight(player.CurrentCell,enemy.CurrentCell) && SmokeScreen.PlayerAttackPenalty(stats,defender)==0 && SmokeScreen.EnemyRangedPenalty(enemy)==0,"neither actor inside: crossing the full area has no penalty");
            player.PlaceAtCell(Vector3Int.zero);
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==30,"player inside any area tile gets one nonstacking penalty");
            var strengthened=SmokeScreen.Create(grid,Vector3Int.zero,2,leap.weaponSkill.smokeFrames,100);
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==100,"penalty is configurable and overlapping smoke does not add percentages");
            Check(!SmokeScreen.PlayerSpellHits(owner,defender),"player spells also honor the inside penalty");
            int hp=stats.CurrentHealth;Check(enemy.ExecuteSpellHit(1)==0 && stats.CurrentHealth==hp,"enemy ranged spells can miss the inside player without damage");
            var spell=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Burn.asset");
            var damageMethod=typeof(FireballController).GetMethod("DirectDamage",BindingFlags.Static|BindingFlags.NonPublic);
            Check((int)damageMethod.Invoke(null,new object[]{spell,owner,null,defender})==0,"fireball direct damage observes smoke miss");
            enemy.PlaceAtCell(Vector3Int.right);Check(!enemy.IsHostile,"enemy and player both inside still releases enemy aggro");
            Check(SmokeScreen.PlayerAttackPenalty(stats,defender)==0,"inside target is exempt even when the caster's smoke penalty is 100 percent");
            Check((int)damageMethod.Invoke(null,new object[]{spell,owner,null,defender})>0,"spell damage is not incorrectly suppressed when both are inside");
            int ordinaryMisses=0;
            for(int i=0;i<25;i++){var result=WeaponSkillDamage.Resolve(precision,stats,defender);if(!result.hit && !result.dodged)ordinaryMisses++;}
            Check(ordinaryMisses==0,"normal accuracy rolls also exempt the both-inside case");
            enemy.PlaceAtCell(new Vector3Int(3,1));player.PlaceAtCell(new Vector3Int(-3,1));
            Check(SmokeScreen.PlayerSpellHits(owner,defender) && SmokeScreen.EnemySpellHits(enemy),"outside actors retain normal guaranteed spell hit behavior");
            enemy.ConfigureAsBoss();
            player.PlaceAtCell(Vector3Int.zero);
            enemy.SetAlertState(EnemyAlertState.Hostile);
            Check(SmokeScreen.EnemyRangedPenalty(enemy)==0 && SmokeScreen.EnemySpellHits(enemy),
                "boss ranged attacks ignore smoke even when the player is inside");
            enemy.PlaceAtCell(Vector3Int.right);
            EnemyPerception.BeginTurn(enemy);
            Check(enemy.IsHostile && enemy.Memory.HasLastKnownPlayerCell && EnemyPerception.CanSeePlayer(enemy),
                "boss keeps aggro, target memory and sight inside smoke");
            var poisonArea = SmokeScreen.CreatePoisonArea(grid, Vector3Int.right, 2,
                leap.weaponSkill.smokeFrames, floor, walls, 100f, 5, 2, null, null);
            Check(enemy.IsHostile && SkillPoisonStatus.IsPoisoned(defender),
                "poison smoke applies poison to the boss without clearing aggro");
            foreach (var patch in poisonArea.Except(area)) { patch.Tick(); patch.Tick(); }
            foreach(var patch in area)patch.Tick();Check(area.All(p=>p.TurnsLeft==1),"all area tiles share two rounds");
            foreach(var patch in area)patch.Tick();Check(!SmokeScreen.Contains(Vector3Int.zero,walls),"whole area expires");
            player.PlaceAtCell(Vector3Int.zero);enemy.PlaceAtCell(Vector3Int.right*3);
            walls.SetTile(Vector3Int.right,tile);walls.SetTile(Vector3Int.up,tile);
            area=SmokeScreen.CreateArea(grid,Vector3Int.zero,2,leap.weaponSkill.smokeFrames,floor,walls);
            Check(area.Count==6 && !SmokeScreen.Contains(new Vector3Int(1,1),walls),"walls and closed diagonal corners clip smoke");
            foreach(var patch in area){patch.Tick();patch.Tick();}walls.ClearAllTiles();
            var queued=go.AddComponent<PendingSniperShot>();queued.Queue(controller,sniper,owner,enemy);
            Check(queued.HasPending && queued.CanRelease,"prepared sniper has a valid queued target");
            player.PlaceAtCell(Vector3Int.up);Check(!queued.CanRelease,"movement cancels release even if target is still in range");Finish(queued.Resolve());Check(!queued.HasPending,"moved sniper is removed without firing");player.PlaceAtCell(Vector3Int.zero);
            queued.Queue(controller,sniper,owner,enemy);walls.SetTile(Vector3Int.right,tile);Check(!queued.CanRelease,"newly blocked shot cannot release");Finish(queued.Resolve());walls.ClearAllTiles();
            queued.Queue(controller,sniper,owner,enemy);int mana=stats.CurrentMana;Finish(queued.Resolve());Check(!queued.HasPending && stats.CurrentMana==mana,"automatic release consumes no second MP payment");
            queued.Queue(controller,sniper,owner,enemy);equipment.Unequip(EquipmentSlot.Weapon);Check(!queued.CanRelease,"swapping away from a bow cancels sniper release");queued.Cancel();
            Check(Load("FocusedShot").replaces==Load("Shoot") && Load("DoubleShot").replaces==Load("Shoot"),"base variants preserved");
            Check(!Load("KeenEye").IsActive && !Load("CriticalAim").IsActive && Load("Focus").effect==SkillEffect.Focus,"central skills preserved");
            Debug.Log("ARCHER_BRANCH_CHECKS_PASS: "+count+" assertions.");
        }
        finally
        {
            if(smoke!=null){smoke.Tick();if(smoke!=null)smoke.Tick();}
            EnemyController.AllEnemies.Clear();EnemyController.AllEnemies.AddRange(priorEnemies);UnityEngine.Random.state=random;
            UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(tile);UnityEngine.Object.DestroyImmediate(bow);EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
