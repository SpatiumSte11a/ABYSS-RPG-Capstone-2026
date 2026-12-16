using System;
using System.Collections;
using System.Collections.Generic;
using Abyss;
using Abyss.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 사운드 확인용 씬(SoundTest)의 개발자 패널. 실제 게임에서는 쓰지 않는다.
//  - 직업 버튼: 지금 플레이어를 그 직업으로 바꾸고 레벨 30, 능력치를 크게 올린 뒤 그 직업 스킬을 모두 배워 단축바에 올린다.
//    가방에는 무기 종류마다 하나씩 넣어 두어 무기별 공격 소리를 바꿔 들을 수 있다.
//  - 몬스터 버튼: 몬스터 프리팹을 종류마다 하나씩 플레이어 주변에 체력 1로 만든다 (공격 소리·맞는 소리·죽는 소리 확인).
//  - 음악 버튼: 맵 음악을 바로 바꿔 듣는다. 효과음 버튼: 효과음 하나를 바로 낸다.
// 패널 모양은 씬의 SoundTest/Canvas에서 고친다. 버튼과 목록은 메뉴 AbyssRPG > Build Sound Test Scene이 채운다.
// F6으로 패널을 숨기거나 다시 보인다.
public sealed class SoundTestDirector : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private GameObject panel;
    [SerializeField] private GraphicRaycaster raycaster;
    [SerializeField] private Text statusText;

    [Header("Strong player")]
    [SerializeField] private PlayerClassDefinition[] classes = Array.Empty<PlayerClassDefinition>();
    [SerializeField] private Button[] classButtons = Array.Empty<Button>();
    [Tooltip("모든 기본 능력치를 이 값으로 맞춘다 (게임 최대값 30)")]
    [SerializeField, Range(10, 30)] private int attributeValue = 30;
    [Tooltip("켜면 매 프레임 HP·MP를 가득 채운다 (몬스터에 둘러싸여도 죽지 않고 스킬을 계속 쓸 수 있다)")]
    [SerializeField] private bool keepPlayerAlive = true;
    [Tooltip("가방에 넣어 줄 무기 (종류마다 하나)")]
    [SerializeField] private ItemData[] testWeapons = Array.Empty<ItemData>();

    [Header("Monsters (HP 1)")]
    [SerializeField] private EnemyController[] monsters = Array.Empty<EnemyController>();
    [SerializeField] private Button spawnButton;
    [SerializeField] private Button clearButton;
    [Tooltip("플레이어에서 이 칸 수 안의 빈 바닥에 몬스터를 놓는다")]
    [SerializeField, Min(2)] private int spawnRadius = 6;

    [Header("Music")]
    [SerializeField] private AudioClip[] music = Array.Empty<AudioClip>();
    [SerializeField] private Button[] musicButtons = Array.Empty<Button>();
    [SerializeField] private Button stopMusicButton;

    [Header("Sound effects (button name = SfxId)")]
    [SerializeField] private Button[] sfxButtons = Array.Empty<Button>();

    private readonly List<EnemyController> spawned = new List<EnemyController>();

    private void Awake()
    {
        for (int i = 0; i < classButtons.Length; i++)
        {
            int index = i;
            if (classButtons[i] != null) classButtons[i].onClick.AddListener(() => SelectClass(index));
        }
        for (int i = 0; i < musicButtons.Length; i++)
        {
            int index = i;
            if (musicButtons[i] != null) musicButtons[i].onClick.AddListener(() => PlayMusic(index));
        }
        foreach (Button button in sfxButtons)
        {
            if (button == null || !Enum.TryParse(button.name, out SfxId id)) continue;
            button.onClick.AddListener(() => GameSfx.PlayUi(id));
        }
        if (spawnButton != null) spawnButton.onClick.AddListener(SpawnMonsters);
        if (clearButton != null) clearButton.onClick.AddListener(ClearMonsters);
        if (stopMusicButton != null) stopMusicButton.onClick.AddListener(() => BackgroundMusic.Preview(null));
    }

    // 패널을 눌러도 땅 클릭(이동·공격)으로 새지 않게 HUD에 알린다
    private void OnEnable() => AbyssHUD.AddPointerBlocker(raycaster);

    private void OnDisable() => AbyssHUD.RemovePointerBlocker(raycaster);

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame && panel != null)
            panel.SetActive(!panel.activeSelf);

        PlayerController player = entitySpawner != null ? entitySpawner.CurrentPlayer : null;
        if (keepPlayerAlive && player != null && player.TryGetComponent(out UnitStats stats) && !stats.IsDead &&
            (stats.CurrentHealth < stats.MaxHealth || stats.CurrentMana < stats.MaxMana))
            stats.RestoreResources(stats.MaxHealth, stats.MaxMana);
    }

    // ---------------------------------------------------------------- 강한 플레이어

    public void SelectClass(int index)
    {
        PlayerController player = entitySpawner != null ? entitySpawner.CurrentPlayer : null;
        if (player == null || index < 0 || index >= classes.Length || classes[index] == null)
        {
            Status("Player is not ready yet.");
            return;
        }

        // 새 게임과 같은 방법으로 직업을 입힌다 (능력치·시작 무기·외형). 그 뒤 레벨과 능력치를 크게 올린다
        PlayerClassSession.Select(classes[index]);
        if (player.TryGetComponent(out PlayerClassSetup setup)) setup.ApplySelectedClass();

        PlayerSkills skills = player.GetComponent<PlayerSkills>();
        if (skills != null) skills.Restore(Array.Empty<UISkillData>(), Array.Empty<SkillCooldown>());
        if (player.TryGetComponent(out PlayerProgression progression))
            progression.Restore(PlayerProgression.MaxLevel, 0, 300);
        if (player.TryGetComponent(out CharacterAttributes attributes))
            attributes.SetStartingAttributes(attributeValue, attributeValue, attributeValue, attributeValue, attributeValue);
        if (player.TryGetComponent(out UnitStats stats))
            stats.RestoreResources(int.MaxValue, int.MaxValue);

        int learned = skills != null ? LearnAll(skills, ToSkillClass(classes[index])) : 0;
        GiveWeapons(player);
        Status($"{classes[index].displayName}: Lv {PlayerProgression.MaxLevel}, {learned} skills learned.\nOpen the Bag (I) to swap weapons.");
    }

    // 이 직업의 스킬을 배울 수 있는 만큼 모두 배운다 (선행 스킬 때문에 여러 번 돈다). 액티브는 단축바 1~9에 올린다
    private static int LearnAll(PlayerSkills skills, SkillClass skillClass)
    {
        AbyssHUD hud = AbyssHUD.Active;
        if (hud == null) return 0;

        var tree = new List<UISkillData>();
        foreach (SkillNodeView node in hud.GetComponentsInChildren<SkillNodeView>(true))
            if (node.Skill != null && node.Skill.skillClass == skillClass && !tree.Contains(node.Skill)) tree.Add(node.Skill);

        bool learnedAny = true;
        while (learnedAny)
        {
            learnedAny = false;
            foreach (UISkillData skill in tree)
                if (skills.CanLearn(skill, out _) && skills.TryLearn(skill)) learnedAny = true;
        }

        int slot = 0;
        for (int i = 0; i < hud.slots.Length; i++) hud.AssignSkill(i, null);
        foreach (UISkillData skill in skills.Learned)
        {
            if (slot >= hud.slots.Length) break;
            if (skill.IsActive && hud.AssignSkill(slot, skill)) slot++;
        }
        return skills.Learned.Count;
    }

    private void GiveWeapons(PlayerController player)
    {
        if (!player.TryGetComponent(out PlayerInventory inventory)) return;
        foreach (ItemData weapon in testWeapons)
        {
            if (weapon == null) continue;
            bool owned = false;
            foreach (ItemStack stack in inventory.Slots)
                if (stack != null && stack.Item == weapon) owned = true;
            if (!owned) inventory.Add(weapon, 1);
        }
    }

    private static SkillClass ToSkillClass(PlayerClassDefinition definition)
    {
        string id = (definition.name + " " + definition.displayName).ToLowerInvariant();
        if (id.Contains("archer")) return SkillClass.Archer;
        if (id.Contains("mage")) return SkillClass.Mage;
        if (id.Contains("rogue")) return SkillClass.Rogue;
        return SkillClass.Warrior;
    }

    // ---------------------------------------------------------------- 몬스터

    public void SpawnMonsters()
    {
        PlayerController player = entitySpawner != null ? entitySpawner.CurrentPlayer : null;
        if (player == null)
        {
            Status("Player is not ready yet.");
            return;
        }

        ClearMonsters();
        List<Vector3Int> cells = FreeCellsAround(player);
        int count = Mathf.Min(cells.Count, monsters.Length);
        for (int i = 0; i < count; i++)
        {
            if (monsters[i] == null) continue;
            EnemyController enemy = entitySpawner.SpawnEnemy(monsters[i], cells[i]);
            if (enemy != null) spawned.Add(enemy);
        }
        StartCoroutine(SetHealthToOne());
        Status($"Spawned {spawned.Count} monsters with 1 HP." + (count < monsters.Length ? $" ({monsters.Length - count} did not fit)" : "") +
               "\nPress F8 if the fog hides them.");
    }

    // 몬스터가 자기 체력을 채운 다음 프레임에 1로 내린다
    private IEnumerator SetHealthToOne()
    {
        yield return null;
        foreach (EnemyController enemy in spawned)
            if (enemy != null && enemy.TryGetComponent(out UnitStats stats) && !stats.IsDead)
                stats.RestoreResources(1, stats.CurrentMana);
    }

    public void ClearMonsters()
    {
        foreach (EnemyController enemy in spawned)
            if (enemy != null) Destroy(enemy.gameObject);
        spawned.Clear();
    }

    // 플레이어에서 가까운 순서로, 바로 옆 칸은 빼고 벽이 아닌 빈 바닥 칸
    private List<Vector3Int> FreeCellsAround(PlayerController player)
    {
        var cells = new List<Vector3Int>();
        Vector3Int center = player.CurrentCell;
        for (int dy = -spawnRadius; dy <= spawnRadius; dy++)
        for (int dx = -spawnRadius; dx <= spawnRadius; dx++)
        {
            Vector3Int cell = center + new Vector3Int(dx, dy, 0);
            int distance = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
            if (distance < 2 || !player.IsFloorTile(cell) || player.IsWallTile(cell)) continue;
            cells.Add(cell);
        }
        cells.Sort((a, b) => (a - center).sqrMagnitude.CompareTo((b - center).sqrMagnitude));
        // 몬스터끼리 붙지 않게 한 칸씩 건너뛴다
        var spaced = new List<Vector3Int>();
        foreach (Vector3Int cell in cells)
        {
            bool near = false;
            foreach (Vector3Int taken in spaced)
                if (Mathf.Max(Mathf.Abs(cell.x - taken.x), Mathf.Abs(cell.y - taken.y)) < 2) near = true;
            if (!near) spaced.Add(cell);
        }
        return spaced;
    }

    // ---------------------------------------------------------------- 음악·상태

    public void PlayMusic(int index)
    {
        if (index < 0 || index >= music.Length) return;
        BackgroundMusic.Preview(music[index]);
        Status("Music: " + (music[index] != null ? music[index].name : "none"));
    }

    private void Status(string message)
    {
        if (statusText != null) statusText.text = message;
        AbyssHUD.Notify(message.Split('\n')[0]);
    }
}
