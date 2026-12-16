using UnityEngine;

public enum FireSpellMode { Missiles, Wall, Meteor }

[CreateAssetMenu(menuName = "AbyssRPG/Fireball Settings")]
public sealed class FireballSettings : ScriptableObject
{
    public FireSpellMode mode;
    [Min(1)] public int wallHalfLength = 1;
    [Min(1)] public float meteorHeight = 5;
    [Tooltip("운석 공중 마법진. 비우면 기존 낙하 연출을 쓴다")]
    public MeteorPortalView meteorPortalPrefab;
    [Min(0)] public float meteorHorizontalOffset;
    [Tooltip("운석 비행 시간(초). 0이면 발사체 Speed로 계산한다")]
    [Min(0)] public float meteorFallDuration;
    [Range(1, 10)] public int missileCount = 5;
    [Tooltip("미사일 한 발이 지정한 중앙 칸에 떨어질 고정 확률(%). 나머지는 주변 유효 칸에 분산한다. 정확도·PER·장비·집중의 영향을 받지 않는다")]
    [Range(0f, 100f)] public float centerHitChancePercent = 60f;
    [Min(0)] public int impactDamage = 12;
    [Tooltip("직격 피해 = impactDamage x (1 + WIS x 이 값%). WIS는 장비 보너스 포함. 잔불·화상에는 곱하지 않는다. 0이면 impactDamage 그대로")]
    [Min(0)] public float wisPercentPerPoint;
    [Min(0)] public int groundDamage = 4;
    [Min(0)] public int burnDamage = 3;
    [Min(1)] public int groundRounds = 3;
    [Min(1)] public int burnTurns = 3;
    public FireballMissileView missilePrefab;
    public GroundFireView groundPrefab;
    [Tooltip("화상이 남아 있는 동안 유닛 머리 위에 띄울 불꽃 (Effects/Skills/BurnStatus). 몸이나 발밑에는 붙이지 않는다")]
    public GroundFireView burnPrefab;
    [Tooltip("머리 위 화상 불꽃의 높이 (유닛 루트 기준 월드 단위, 1픽셀 = 0.03125)")]
    public float burnHeight = 1f;
    public SkillEffectView impactPrefab;

    [Header("Meteor impact feedback")]
    [Tooltip("운석 착지 시 화면 흔들림의 최대 거리. 0이면 흔들지 않는다") ]
    [Min(0)] public float cameraShakeDistance;
    [Tooltip("운석 착지 후 화면이 흔들리는 시간(초)")]
    [Min(0)] public float cameraShakeDuration;
}
