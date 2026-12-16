using UnityEngine;

// 몬스터 한 종류가 내는 소리 묶음 (GameData/Sounds/Skeleton 등).
// 몬스터 프리팹의 UnitSounds 컴포넌트에 연결한다. 비워 둔 칸(None)은 GameSfx의 기본 소리를 쓴다.
[CreateAssetMenu(menuName = "AbyssRPG/Creature Sounds", fileName = "CreatureSounds")]
public sealed class CreatureSounds : ScriptableObject
{
    [Tooltip("근접 공격을 휘두를 때")]
    public SfxId meleeAttack = SfxId.SwingSword;
    [Tooltip("활·마법 같은 원거리 공격을 쏠 때")]
    public SfxId rangedAttack = SfxId.BowRelease;
    [Tooltip("맞았을 때 (몸의 재질: 살·뼈·슬라임)")]
    public SfxId hit = SfxId.HitFlesh;
    [Tooltip("플레이어를 발견해 전투 '!'가 뜰 때")]
    public SfxId alert = SfxId.CreatureAlert;
    [Tooltip("쓰러질 때")]
    public SfxId death = SfxId.BodyFall;
}
