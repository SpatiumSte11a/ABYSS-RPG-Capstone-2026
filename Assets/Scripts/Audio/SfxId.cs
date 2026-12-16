// 게임 효과음 종류. 소리 파일과 볼륨은 SfxLibrary(GameData/SfxLibrary)에서 정한다.
// 몬스터마다 어떤 종류를 쓸지는 CreatureSounds(GameData/Sounds)에서 정한다.
// 새 종류는 맨 뒤에 추가한다 (중간에 넣으면 에셋에 저장된 번호가 밀린다).
public enum SfxId
{
    None,

    // 무기 공격 (플레이어는 무기 종류, 몬스터는 CreatureSounds를 따른다)
    SwingSword,
    SwingDagger,
    SwingSpear,
    SwingHeavy,
    BowRelease,
    StaffCast,

    // 맞는 소리 (맞은 쪽 재질)
    HitFlesh,
    HitBone,
    HitSlime,
    HitCritical,
    Block,
    Miss,

    // 플레이어
    PlayerHurt,
    PlayerDeath,
    Heal,

    // 몬스터
    SkeletonAttack,
    SkeletonAlert,
    SkeletonDeath,
    SlimeAttack,
    SlimeAlert,
    SlimeDeath,
    GoblinAlert,
    GoblinDeath,
    NecromancerDeath,
    BodyFall,
    CreatureAlert,

    // 스킬
    FireballCast,
    FireballImpact,
    FrostCast,
    SkillCast,

    // 적의 특수 행동
    Telegraph,
    Charge,
    Summon,
    LifeDrain,
    PoisonCloud,

    // 함정
    TrapSpike,
    TrapFire,
    TrapPoison,
    TrapAlarm,

    // 상호작용·세계
    BoxHit,
    BoxBreak,
    ChestOpen,
    ItemPickup,
    Coin,
    Purchase,
    FootstepGrass,
    FootstepStone,
    Portal,
    CombatStart,
    GameOver,

    // 성장·아이템
    LevelUp,
    QuestAccept,
    QuestProgress,
    QuestComplete,
    Equip,
    SkillLearn,
    DrinkPotion,
    EatFood,

    // UI
    UiMove,
    UiConfirm,
    UiBack,
    WindowOpen,
    WindowClose,
    Error,

    // 몬스터 종류별 공격 (CreatureSounds에서 고른다)
    GoblinAttack,
    BoneBowShot,
    GeneralSlam,
    NecromancerCast,
    SlimeBossSlam,

    // 직업별 무기 기술 시전 (WeaponSkillController → GameSfx.ClassSkill)
    WarriorSkill,
    ArcherSkill,
    RogueSkill,
    MageSkill,

    // 소리가 없던 게임 동작
    BuffUp,      // 자기 강화 스킬 (아드레날린·철벽·회피·집중 등)
    Debuff,      // 상태이상이 걸림 (기절·속박·방어 약화·독)
    Dash,        // 도약·질주 이동
    StatUp,      // 능력치 적용
    GameSaved,   // 저장 완료
    FloorClear,  // 층의 적을 모두 처치
    Victory,     // 최종 승리 화면

    // 지형 타일별 발소리 (FootstepGrass·FootstepStone과 함께 MapCatalog의 Ground가 고른다)
    FootstepIce,
    FootstepSand,

    // 골렘(돌)·리자드·드래곤 전용 소리 (GameData/Sounds/Golem·Lizard·Dragon에서 고른다)
    GolemAttack,
    HitStone,     // 돌 몸이 맞는 소리
    GolemAlert,
    GolemDeath,
    LizardAttack,
    LizardAlert,
    LizardDeath,
    DragonAttack,
    DragonRoar,   // 드래곤이 플레이어를 발견할 때 포효
    DragonDeath
}
