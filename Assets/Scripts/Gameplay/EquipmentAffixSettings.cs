using System;
using UnityEngine;

// 장비 랜덤 추가 능력치(EquipmentAffixes)의 개수와 범위, 대장장이 재설정 비용.
// 실행 중에 붙는 기능이라 Inspector 칸이 없어서 Resources/EquipmentAffixSettings 에셋에 둔다.
[CreateAssetMenu(menuName = "AbyssRPG/Items/Equipment Affix Settings", fileName = "EquipmentAffixSettings")]
public sealed class EquipmentAffixSettings : ScriptableObject
{
    public const string ResourcePath = "EquipmentAffixSettings";

    [Serializable]
    public sealed class AffixRange
    {
        public AffixKind kind;
        [Min(0)] public int min = 1;
        [Min(0)] public int max = 3;
    }

    [Tooltip("장비 하나에 붙는 추가 능력치 수 (서로 다른 종류)")]
    [Min(0)] public int affixCount = 2;

    [Tooltip("나올 수 있는 능력치와 범위. Attribute는 STR/AGI/VIT/WIS/PER 다섯 가지가 각각 후보가 된다. max를 0으로 하면 나오지 않는다")]
    public AffixRange[] ranges = Defaults;

    [Header("대장장이 재설정")]
    [Tooltip("재설정 비용 = 장비 가격 x 이 비율 (0.1 = 10%)")]
    [Range(0f, 1f)] public float rerollPriceRatio = 0.1f;
    [Tooltip("어느 상점에도 가격이 없는 장비의 기준 가격")]
    [Min(1)] public int fallbackPrice = 100;
    [Tooltip("재설정 최소 비용")]
    [Min(0)] public int minimumCost = 5;

    public static AffixRange[] Defaults => new[]
    {
        new AffixRange { kind = AffixKind.Attribute, min = 1, max = 3 },
        new AffixRange { kind = AffixKind.Accuracy, min = 2, max = 6 },
        new AffixRange { kind = AffixKind.CritChance, min = 1, max = 4 },
        new AffixRange { kind = AffixKind.Dodge, min = 1, max = 4 },
        new AffixRange { kind = AffixKind.Armor, min = 1, max = 4 },
        new AffixRange { kind = AffixKind.ArmorPenetration, min = 2, max = 6 },
        new AffixRange { kind = AffixKind.MagicPower, min = 3, max = 10 },
    };

    private static EquipmentAffixSettings current;
    private static bool looked;

    public static EquipmentAffixSettings Current
    {
        get
        {
            if (current == null && !looked)
            {
                looked = true;
                current = Resources.Load<EquipmentAffixSettings>(ResourcePath);
            }
            return current;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        current = null;
        looked = false;
    }
}
