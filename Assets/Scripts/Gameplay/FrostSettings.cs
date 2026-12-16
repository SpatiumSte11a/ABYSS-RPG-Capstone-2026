using UnityEngine;

[CreateAssetMenu(menuName = "AbyssRPG/Frost Settings")]
public sealed class FrostSettings : ScriptableObject
{
    [Min(0)] public int damage = 8;
    [Tooltip("직접 피해 = damage x (1 + WIS x 이 값%). WIS는 장비 보너스 포함. 0이면 damage 그대로")]
    [Min(0)] public float wisPercentPerPoint;
    // 예전 freezePercentPerPer(PER 1당 %)는 뜻이 달라서 옮기지 않는다. 저장된 값이 없으면 기본값 80을 쓴다.
    [Tooltip("맞은 적(시전자 제외)과 얼어붙은 바닥에 새로 들어선 유닛이 얼 확률(%). 능력치와 상관없는 고정값")]
    [Range(0, 100)] public float freezeChancePercent = 80;
    [Tooltip("얼면 모든 행동(이동·공격·스킬·아이템)을 못 하는 자기 턴 수. 다시 걸려도 더하지 않고 큰 값으로 맞춘다")]
    [Min(1)] public int freezeTurns = FrozenStatus.DefaultTurns;
    [Min(.1f)] public float castDuration = .5f;
    [Tooltip("범위 한 변의 칸 수. 2는 커서가 왼쪽 아래인 2x2, 3은 커서가 가운데인 3x3")]
    [Range(1, 5)] public int areaSize = FrostArea.DefaultSize;
    public SkillEffectView impactPrefab;
    public GroundFireView frozenPrefab;

    [Header("Frosted ground (optional)")]
    [Tooltip("범위 바닥을 얼려 두는 라운드 수. 그 위에 새로 들어선 유닛은 자기 턴이 시작될 때 위와 같은 확률·턴으로 한 번 얼 수 있다. 0이면 없음")]
    [Min(0)] public int groundRounds;
    public GroundFireView groundPrefab;

    public float FreezeChance => Mathf.Clamp(freezeChancePercent, 0f, 100f);

    // 0%는 절대 얼지 않고 100%는 반드시 언다(Random.value가 1을 줄 때도)
    public bool RollFreeze()
    {
        float chance = FreezeChance;
        if (chance <= 0f) return false;
        return chance >= 100f || Random.value * 100f < chance;
    }
}
