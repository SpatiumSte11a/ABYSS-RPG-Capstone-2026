using System.Collections.Generic;
using Abyss;
using Abyss.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// 게임 효과음 재생기. 씬마다 GameSfx 프리팹을 하나 놓는다 (처음 것 하나만 남아서 씬을 옮겨도 소리가 끊기지 않는다).
//  - 다른 스크립트는 GameSfx.Play(SfxId.X) 한 줄로 소리를 낸다. 유닛이 내는 소리는 PlayFrom으로, 안개 속 적은 소리를 내지 않는다.
//  - 공격은 무기 종류(플레이어)나 CreatureSounds(몬스터)를, 맞는 소리는 맞은 쪽 재질(살·뼈·슬라임)을 따른다.
//  - 레벨 업·장비·스킬 배우기·발소리·골드·퀘스트·메뉴 버튼·HUD 창·전투 시작은 기존 이벤트를 여기서 듣고 낸다.
//  - 크기는 설정의 SOUND EFFECTS(GameSettings.SfxVolume)를 따르고, 마스터 볼륨은 AudioListener가 맡는다.
// 소리 파일·볼륨은 SfxLibrary, 몬스터별 소리는 CreatureSounds, 맵별 발소리는 MapCatalog의 Ground에서 바꾼다.
public sealed class GameSfx : MonoBehaviour
{
    [SerializeField] private SfxLibrary library;
    [Tooltip("발소리(돌바닥·풀밭·얼음·모래)를 바닥 타일과 맵에 따라 정하는 목록")]
    [SerializeField] private MapCatalog mapCatalog;
    [Tooltip("동시에 낼 수 있는 소리 수")]
    [SerializeField, Min(1)] private int voices = 16;
    [Tooltip("씬이 열린 직후 이 시간(초) 동안은 게임 소리를 내지 않는다 (불러오기로 장비·골드가 채워질 때 소리가 나지 않게)")]
    [SerializeField, Min(0f)] private float sceneStartQuiet = 0.6f;
    [Tooltip("같은 소리가 이 시간(초) 안에 또 오면 한 번만 낸다 (화염구 여러 발 등)")]
    [SerializeField, Min(0f)] private float repeatGap = 0.05f;

    private static GameSfx current;

    private AudioSource[] sources;
    private int nextSource;
    private readonly Dictionary<SfxId, float> lastPlayed = new Dictionary<SfxId, float>();
    private float quietUntil;
    private int lastGold;
    private float nextPlayerSearch;
    private bool wasInCombat;
    private SfxId footstep = SfxId.FootstepStone;

    // 지금 씬에서 이벤트를 듣고 있는 대상 (씬이 바뀌면 사라지므로 다시 찾는다)
    private PlayerController boundPlayer;
    private AbyssHUD boundHud;

    // ================================================================ 다른 스크립트가 부르는 곳

    public static void Play(SfxId id)
    {
        if (current != null) current.PlayNow(id, true);
    }

    // 메뉴·창처럼 씬이 열리자마자 눌러도 소리가 나야 하는 것
    public static void PlayUi(SfxId id)
    {
        if (current != null) current.PlayNow(id, false);
    }

    // 유닛이 내는 소리. 안개에 가려 보이지 않는 적의 소리는 내지 않는다 (소리로 위치가 들키지 않게)
    public static void PlayFrom(SfxId id, Component source)
    {
        if (CanHear(source)) Play(id);
    }

    // 플레이어의 무기 공격 (UnitAttackMotion.Play가 무기 종류와 함께 부른다)
    public static void WeaponAttack(Component attacker, WeaponFamily family)
    {
        SfxId id = family switch
        {
            WeaponFamily.Dagger => SfxId.SwingDagger,
            WeaponFamily.Spear => SfxId.SwingSpear,
            WeaponFamily.Bow => SfxId.BowRelease,
            WeaponFamily.Staff => SfxId.StaffCast,
            _ => SfxId.SwingSword
        };
        PlayFrom(id, attacker);
    }

    // 무기 기술을 쓰는 순간 (WeaponSkillController). 직업마다 다른 소리, 그 밖(Athletics 등)은 공용 소리
    public static void ClassSkill(SkillClass skillClass)
    {
        SfxId id = skillClass switch
        {
            SkillClass.Warrior => SfxId.WarriorSkill,
            SkillClass.Archer => SfxId.ArcherSkill,
            SkillClass.Rogue => SfxId.RogueSkill,
            SkillClass.Mage => SfxId.MageSkill,
            _ => SfxId.SkillCast
        };
        // 소리 파일이 아직 없으면 공용 소리로 대신한다
        if (current != null && (current.library == null || !current.library.TryGet(id, out _))) id = SfxId.SkillCast;
        Play(id);
    }

    // 몬스터 공격 (UnitAttackMotion.PlayMelee·PlayRanged). CreatureSounds가 없으면 칼·활 소리
    public static void CreatureAttack(Component attacker, bool ranged)
    {
        CreatureSounds sounds = SoundsOf(attacker);
        SfxId id = ranged
            ? Pick(sounds != null ? sounds.rangedAttack : SfxId.None, SfxId.BowRelease)
            : Pick(sounds != null ? sounds.meleeAttack : SfxId.None, SfxId.SwingSword);
        PlayFrom(id, attacker);
    }

    // UnitStats가 공격 결과를 적용할 때 부른다. 빗나감·막기·맞은 쪽 재질에 따른 타격, 치명타는 묵직한 소리를 겹친다
    public static void UnitHit(UnitStats unit, CombatResult result, int damage)
    {
        if (unit == null) return;

        if (result != null && !result.hit)
        {
            PlayFrom(SfxId.Miss, unit);
            return;
        }
        if (result != null && result.blocked)
        {
            PlayFrom(SfxId.Block, unit);
            if (damage <= 0) return;
        }
        if (damage <= 0) return;

        CreatureSounds sounds = SoundsOf(unit);
        SfxId hit = IsPlayer(unit) ? SfxId.PlayerHurt : Pick(sounds != null ? sounds.hit : SfxId.None, SfxId.HitFlesh);
        PlayFrom(hit, unit);
        if (result != null && result.critical)
            PlayFrom(SfxId.HitCritical, unit);
    }

    public static void UnitDied(UnitStats unit)
    {
        if (unit == null) return;
        CreatureSounds sounds = SoundsOf(unit);
        SfxId death = IsPlayer(unit) ? SfxId.PlayerDeath : Pick(sounds != null ? sounds.death : SfxId.None, SfxId.BodyFall);
        PlayFrom(death, unit);
    }

    // 적이 플레이어를 발견해 전투 '!'가 뜰 때 (EnemyAlertIcon)
    public static void CreatureAlert(Component enemy)
    {
        CreatureSounds sounds = SoundsOf(enemy);
        PlayFrom(Pick(sounds != null ? sounds.alert : SfxId.None, SfxId.CreatureAlert), enemy);
    }

    // ================================================================ 재생

    private void Awake()
    {
        if (current != null && current != this)
        {
            Destroy(gameObject);
            return;
        }

        current = this;
        DontDestroyOnLoad(gameObject);

        sources = new AudioSource[voices];
        for (int i = 0; i < voices; i++)
        {
            sources[i] = gameObject.AddComponent<AudioSource>();
            sources[i].playOnAwake = false;
            sources[i].spatialBlend = 0f;
        }

        quietUntil = Time.unscaledTime + sceneStartQuiet;
        lastGold = PlayerGold.Amount;
        footstep = FootstepFor(SceneManager.GetActiveScene().name);
    }

    private void OnEnable()
    {
        if (current != this) return;
        SceneManager.sceneLoaded += OnSceneLoaded;
        PlayerGold.Changed += OnGoldChanged;
        QuestLog.Notice += OnQuestNotice;
        MainMenuSelectable.Selected += OnMenuSelected;
        MainMenuSelectable.Pressed += OnMenuPressed;
    }

    private void OnDisable()
    {
        if (current != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        PlayerGold.Changed -= OnGoldChanged;
        QuestLog.Notice -= OnQuestNotice;
        MainMenuSelectable.Selected -= OnMenuSelected;
        MainMenuSelectable.Pressed -= OnMenuPressed;
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    private void PlayNow(SfxId id, bool respectQuiet)
    {
        float now = Time.unscaledTime;
        if (id == SfxId.None || (respectQuiet && now < quietUntil)) return;
        if (library == null || !library.TryGet(id, out SfxLibrary.Entry entry)) return;
        if (lastPlayed.TryGetValue(id, out float last) && now - last < repeatGap) return;
        lastPlayed[id] = now;

        AudioSource source = sources[nextSource];
        nextSource = (nextSource + 1) % sources.Length;

        source.clip = entry.clips[Random.Range(0, entry.clips.Length)];
        source.volume = entry.volume * Mathf.Clamp01(GameSettings.SfxVolume);
        source.pitch = 1f + Random.Range(-entry.pitchJitter, entry.pitchJitter);
        source.Play();
    }

    // ================================================================ 씬마다 플레이어·HUD·전투 상태 듣기

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        quietUntil = Time.unscaledTime + sceneStartQuiet;
        wasInCombat = false;
        nextPlayerSearch = 0f;
        footstep = FootstepFor(scene.name);
    }

    private void Update()
    {
        if (boundPlayer == null && Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + 0.5f;
            BindPlayer(FindAnyObjectByType<PlayerController>());
        }

        if (boundHud != AbyssHUD.Active)
            BindHud(AbyssHUD.Active);

        TurnManager turns = TurnManager.Instance;
        bool inCombat = turns != null && turns.CurrentMode == GameMode.Combat;
        if (inCombat && !wasInCombat) Play(SfxId.CombatStart);
        wasInCombat = inCombat;
    }

    private void BindPlayer(PlayerController player)
    {
        if (player == null) return;
        boundPlayer = player;

        if (player.TryGetComponent(out PlayerProgression progression)) progression.LevelChanged += _ => Play(SfxId.LevelUp);
        if (player.TryGetComponent(out EquipmentManager equipment)) equipment.EquipmentChanged += () => Play(SfxId.Equip);
        if (player.TryGetComponent(out PlayerSkills skills)) skills.LearnedChanged += () => Play(SfxId.SkillLearn);
        UnitHop hop = player.GetComponentInChildren<UnitHop>();
        if (hop != null) hop.Landed += () => Play(FootstepUnder(player));
    }

    private void BindHud(AbyssHUD hud)
    {
        if (boundHud != null) boundHud.windowVisibilityChanged.RemoveListener(OnWindowVisibility);
        boundHud = hud;
        if (boundHud != null) boundHud.windowVisibilityChanged.AddListener(OnWindowVisibility);
    }

    private void OnWindowVisibility(bool open)
    {
        PlayUi(open ? SfxId.WindowOpen : SfxId.WindowClose);
    }

    // 골드가 늘면 동전, 줄면 구매 소리 (불러오기로 채워지는 순간은 조용한 시간이라 나지 않는다)
    private void OnGoldChanged()
    {
        int gold = PlayerGold.Amount;
        if (gold > lastGold) Play(SfxId.Coin);
        else if (gold < lastGold) Play(SfxId.Purchase);
        lastGold = gold;
    }

    private void OnQuestNotice(string message)
    {
        if (message.StartsWith("New quest")) Play(SfxId.QuestAccept);
        else if (message.StartsWith("Quest complete")) Play(SfxId.QuestComplete);
        else Play(SfxId.QuestProgress);
    }

    private void OnMenuSelected(MainMenuSelectable selectable)
    {
        PlayUi(SfxId.UiMove);
    }

    private void OnMenuPressed(MainMenuSelectable selectable)
    {
        string name = selectable.name.ToUpperInvariant();
        bool back = name == "BACK" || name == "CANCEL" || name == "NO" || name == "CONTINUE";
        PlayUi(back ? SfxId.UiBack : SfxId.UiConfirm);
    }

    // ================================================================ 도우미

    // 씬의 기본 발소리 (타일로 정할 수 없을 때 쓴다)
    private SfxId FootstepFor(string sceneName)
    {
        MapCatalog.Ground ground = mapCatalog != null ? mapCatalog.GetGround(sceneName) : MapCatalog.Ground.Stone;
        return FootstepOf(ground);
    }

    // 플레이어가 막 착지한 칸의 바닥 타일로 발소리를 고른다 (초록 = 풀, 보라 = 돌, 파랑 = 얼음, 주황 = 모래)
    private SfxId FootstepUnder(PlayerController player)
    {
        Tilemap floor = player != null ? player.MovementFloor : null;
        if (mapCatalog == null || floor == null) return footstep;

        Vector3Int cell = floor.WorldToCell(player.transform.position);
        return mapCatalog.TryGetTileGround(floor.GetSprite(cell), out MapCatalog.Ground ground) ? FootstepOf(ground) : footstep;
    }

    public static SfxId FootstepOf(MapCatalog.Ground ground) => ground switch
    {
        MapCatalog.Ground.Grass => SfxId.FootstepGrass,
        MapCatalog.Ground.Ice => SfxId.FootstepIce,
        MapCatalog.Ground.Sand => SfxId.FootstepSand,
        _ => SfxId.FootstepStone
    };

    private static SfxId Pick(SfxId chosen, SfxId fallback) => chosen != SfxId.None ? chosen : fallback;

    private static CreatureSounds SoundsOf(Component unit)
    {
        UnitSounds sounds = unit != null ? unit.GetComponentInParent<UnitSounds>() : null;
        return sounds != null ? sounds.Sounds : null;
    }

    private static bool IsPlayer(Component unit) => unit.GetComponentInParent<PlayerController>() != null;

    private static bool CanHear(Component source)
    {
        if (source == null) return false;
        EnemyController enemy = source.GetComponentInParent<EnemyController>();
        return enemy == null || enemy.IsRevealed;
    }
}
