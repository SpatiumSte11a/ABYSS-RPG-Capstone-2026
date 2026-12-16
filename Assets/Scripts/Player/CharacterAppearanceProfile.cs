using UnityEngine;

// 출신 클래스(기사·궁수·마법사·도적) 하나의 겉모습. 무기를 바꿔도 갑옷·옷은 그대로이고 무기 자세만 바뀐다.
// 각 칸에는 같은 외형의 8프레임 대기 클립을 넣는다. 등급(브론즈 등)은 보지 않고 무기 종류만 본다.
[CreateAssetMenu(
    fileName = "NewCharacterAppearance",
    menuName = "AbyssRPG/Character Appearance Profile"
)]
public class CharacterAppearanceProfile : ScriptableObject
{
    [Header("Weapon Poses (같은 외형)")]
    [SerializeField] private AnimationClip sword;
    [SerializeField] private AnimationClip bow;
    [SerializeField] private AnimationClip staff;
    [SerializeField] private AnimationClip dagger;

    [Tooltip("무기 없음, 창, 분류하지 않은 무기일 때 쓰는 맨손 자세. 다른 무기 그림으로 대신하지 않는다")]
    [SerializeField] private AnimationClip unarmed;

    [Header("Death Frames (위 자세와 같은 무기)")]
    [SerializeField] private UnitDeathSequence deathSword;
    [SerializeField] private UnitDeathSequence deathBow;
    [SerializeField] private UnitDeathSequence deathStaff;
    [SerializeField] private UnitDeathSequence deathDagger;

    [Tooltip("무기 없음, 창, 분류하지 않은 무기일 때. 대기 클립과 같은 기준으로 맨손을 쓴다")]
    [SerializeField] private UnitDeathSequence deathUnarmed;

    [System.Serializable]
    public sealed class WeaponPoseOverride
    {
        public string name;
        public EquipmentItemData[] weapons = System.Array.Empty<EquipmentItemData>();
        public AnimationClip clip;
    }

    [Header("Additional weapon appearances (visual only)")]
    [SerializeField] private WeaponPoseOverride[] weaponPoses = System.Array.Empty<WeaponPoseOverride>();

    public string GetWeaponPoseName(EquipmentItemData weapon)
    {
        if (weapon == null) return null;
        foreach (WeaponPoseOverride pose in weaponPoses)
        {
            if (pose == null || pose.weapons == null) continue;
            foreach (EquipmentItemData item in pose.weapons)
                if (item == weapon) return pose.name;
        }
        return null;
    }

    // Match explicit item references without changing combat families or skill requirements.
    public AnimationClip GetWeaponClip(EquipmentItemData weapon)
    {
        if (weapon != null)
        {
            foreach (WeaponPoseOverride pose in weaponPoses)
            {
                if (pose == null || pose.clip == null || pose.weapons == null) continue;
                foreach (EquipmentItemData item in pose.weapons)
                    if (item == weapon) return pose.clip;
            }
        }
        return GetClip(weapon != null ? weapon.weaponFamily : WeaponFamily.Unspecified);
    }

    // 주무기 종류에 맞는 대기 클립. 그 칸이 비어 있거나 그림이 없는 무기(창·미분류)면 맨손 클립
    public AnimationClip GetClip(WeaponFamily family)
    {
        AnimationClip clip = family switch
        {
            WeaponFamily.Sword => sword,
            WeaponFamily.Bow => bow,
            WeaponFamily.Staff => staff,
            WeaponFamily.Dagger => dagger,
            _ => null
        };

        return clip != null ? clip : unarmed;
    }

    // 주무기 종류에 맞는 사망 프레임. 고르는 기준은 GetClip과 같다
    public UnitDeathSequence GetDeathSequence(WeaponFamily family)
    {
        UnitDeathSequence death = family switch
        {
            WeaponFamily.Sword => deathSword,
            WeaponFamily.Bow => deathBow,
            WeaponFamily.Staff => deathStaff,
            WeaponFamily.Dagger => deathDagger,
            _ => null
        };

        return death != null ? death : deathUnarmed;
    }
}
