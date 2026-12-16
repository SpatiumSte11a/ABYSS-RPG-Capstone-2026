using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// 별도 편집 장면에서 검사한다. 게임 재생, 씬 저장, 실제 플레이어 수정은 하지 않는다.
public static class StaffAttackChecks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;
    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Staff check failed: " + message);
    }
    private static void Set(UnityEngine.Object obj, string name, int value)
    {
        var data = new SerializedObject(obj);
        data.FindProperty(name).intValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Link(UnityEngine.Object obj, string name, UnityEngine.Object value)
    {
        var data = new SerializedObject(obj);
        data.FindProperty(name).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Abyss UI/Validate Staff Basic Attack (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode first.");
        checks = 0;
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Staff attack validation");
        root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var balance = ScriptableObject.CreateInstance<AttributeBalance>();
        var weapon = ScriptableObject.CreateInstance<EquipmentItemData>();
        var armor = ScriptableObject.CreateInstance<EquipmentItemData>();
        var tile = ScriptableObject.CreateInstance<Tile>();
        var randomState = UnityEngine.Random.state;
        try
        {
            balance.baseAccuracy = 100; balance.accuracy = 0;
            balance.baseDodge = 0; balance.baseCritChance = 0;
            var a = new GameObject("Attacker"); a.transform.SetParent(root.transform);
            var d = new GameObject("Defender"); d.transform.SetParent(root.transform);
            var aa = a.AddComponent<CharacterAttributes>(); var da = d.AddComponent<CharacterAttributes>();
            foreach (var attributes in new[] { aa, da })
            {
                Link(attributes, "balance", balance);
                foreach (string name in new[] { "strength", "agility", "vitality", "wisdom", "perception" }) Set(attributes, name, 10);
            }
            var ae = a.AddComponent<EquipmentManager>(); var de = d.AddComponent<EquipmentManager>();
            var attacker = a.AddComponent<UnitStats>(); var defender = d.AddComponent<UnitStats>();
            typeof(UnitStats).GetMethod("Awake", Private).Invoke(attacker, null);
            typeof(UnitStats).GetMethod("Awake", Private).Invoke(defender, null);
            weapon.slot = EquipmentSlot.Weapon; weapon.attackType = AttackType.Magic; weapon.baseDamage = 100; weapon.attackRange = 3;
            ae.Equip(weapon);
            armor.slot = EquipmentSlot.Body; armor.armor = 100; de.Equip(armor);
            Check(CombatSystem.ResolveAttack(attacker, defender).damage == 100, "magic ignores physical armor");
            Set(aa, "strength", 30);
            Check(CombatSystem.ResolveAttack(attacker, defender).damage == 100, "STR does not boost magic");
            Set(aa, "wisdom", 30);
            Check(CombatSystem.ResolveAttack(attacker, defender).damage == 135, "WIS boosts magic");
            Set(da, "vitality", 30);
            Check(CombatSystem.ResolveAttack(attacker, defender).damage == 115, "magic resistance reduces magic");
            weapon.attackType = AttackType.Melee;
            Check(CombatSystem.ResolveAttack(attacker, defender).damage == 70, "melee keeps STR and armor formula");
            weapon.attackType = AttackType.Ranged;
            Check(CombatSystem.ResolveAttack(attacker, defender).damage == 70, "ranged keeps physical formula");
            weapon.attackType = AttackType.Magic;
            balance.baseAccuracy = 0;
            Check(!CombatSystem.ResolveAttack(attacker, defender).hit, "magic can miss");
            balance.baseAccuracy = 100; balance.baseDodge = 100;
            Check(CombatSystem.ResolveAttack(attacker, defender).dodged, "magic can be dodged");
            balance.baseDodge = 0;

            var grid = root.AddComponent<Grid>();
            var f = new GameObject("Floor", typeof(Tilemap)); f.transform.SetParent(root.transform);
            var w = new GameObject("Walls", typeof(Tilemap)); w.transform.SetParent(root.transform);
            var walls = w.GetComponent<Tilemap>();
            var player = a.AddComponent<PlayerController>();
            player.Initialize(grid, null, walls, f.GetComponent<Tilemap>());
            player.PlaceAtCell(Vector3Int.zero);
            Check(player.GetAttackRange() == 3, "staff range three");
            Check(player.CanBasicAttackCell(new Vector3Int(3, 3)) && !player.CanBasicAttackCell(new Vector3Int(4, 0)), "square range three including diagonals");
            walls.SetTile(Vector3Int.right, tile);
            Check(!player.CanBasicAttackCell(new Vector3Int(2, 0)), "wall blocks magic basic attack");
            walls.SetTile(Vector3Int.right, null);
            Set(aa, "wisdom", 10); Set(da, "vitality", 10); weapon.baseDamage = 10;
            var enemy = d.AddComponent<EnemyController>();
            var facing = a.AddComponent<UnitFacing>(); Link(facing, "visual", a.AddComponent<SpriteRenderer>());
            var effects = a.AddComponent<UnitAttackEffects>();
            typeof(PlayerController).GetField("unitFacing", Private).SetValue(player, facing);
            typeof(PlayerController).GetField("attackEffects", Private).SetValue(player, effects);
            var attack = (IEnumerator)typeof(PlayerController).GetMethod("AttackEnemy", Private).Invoke(player, new object[] { enemy, Vector3Int.right });
            int hp = defender.CurrentHealth, mp = attacker.CurrentMana;
            Check(attack.MoveNext() && attack.Current is IEnumerator && defender.CurrentHealth == hp && player.IsActing, "damage waits for projectile coroutine");
            Check(attack.MoveNext() && attack.Current is WaitForSeconds && defender.CurrentHealth == hp - 10, "one damage application after arrival");
            Check(attacker.CurrentMana == mp, "basic attack consumes no MP");

            var staff = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/GameData/Equipment/Weapons/Staff_Bronze.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            var effect = new SerializedObject(prefab.GetComponent<UnitAttackEffects>()).FindProperty("magicAttackPrefab").objectReferenceValue as SkillEffectView;
            Check(staff.attackRange == 3 && staff.attackType == AttackType.Magic && effect != null, "staff and player references");
            var data = new SerializedObject(effect);
            Check(data.FindProperty("directedProjectile").boolValue && data.FindProperty("stopDistance").floatValue == 0, "basic projectile reaches target");
            Check(effect.transform.localScale.x < 1 && effect.GetComponent<MagicMissileTrail>() == null, "basic projectile simpler than skill");
            Debug.Log("STAFF_ATTACK_CHECKS_PASS: " + checks + " edit-mode checks. No Play Mode used.");
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(balance);
            UnityEngine.Object.DestroyImmediate(weapon);
            UnityEngine.Object.DestroyImmediate(armor);
            UnityEngine.Object.DestroyImmediate(tile);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
