using UnityEngine;

// 돌 피부 (4층 보스방 리자드 우두머리). StoneSkinRule이 읽고, StoneSkinStatus가 효과를 준다.
// 플레이어가 가까우면 주기적으로 몸이 하얀 돌처럼 굳어, 몇 턴 동안 무적이 되고 매 턴 체력이 조금씩 찬다.
// 굳는 순간 부하 리자드를 불러와서, 플레이어는 그동안 부하부터 처리하게 된다.
public class StoneSkinSettings : MonoBehaviour
{
    [Tooltip("조건이 맞을 때 돌 피부를 쓸 확률 (보스 분노면 배율)")]
    [SerializeField, Range(0f, 1f)] private float chance = 0.6f;

    [Tooltip("플레이어가 이 거리(칸) 안에 있을 때만 쓴다")]
    [SerializeField, Min(1)] private int triggerDistance = 4;

    [Tooltip("굳어 있는 자기 턴 수")]
    [SerializeField, Min(1)] private int turns = 4;

    [Tooltip("돌 피부가 풀린 뒤 다시 쓰기까지의 턴 수")]
    [SerializeField, Min(0)] private int cooldownTurns = 6;

    [Tooltip("굳어 있는 동안 받는 피해를 이만큼(%) 줄인다. 100이면 무적 (맞으면 BLOCK만 뜬다)")]
    [SerializeField, Range(0f, 100f)] private float damageReductionPercent = 100f;

    [Tooltip("굳는 순간 최대 체력의 이만큼(%)을 회복한다")]
    [SerializeField, Range(0f, 100f)] private float healPercent = 5f;

    [Tooltip("굳어 있는 동안 자기 턴마다 최대 체력의 이만큼(%)을 회복한다")]
    [SerializeField, Range(0f, 100f)] private float healPerTurnPercent = 5f;

    [Tooltip("굳는 순간 불러오는 리자드 수 (보스방 DesertBossArena가 우두머리 근처에 소환한다)")]
    [SerializeField, Min(0)] private int summonCount = 3;

    [Tooltip("굳는 순간 재생할 이펙트 (비우면 재생하지 않는다)")]
    [SerializeField] private GameObject castEffect;

    [Header("굳은 모습")]
    [Tooltip("몸 위에 덮을 단색 머티리얼 (그림의 모양만 쓰고 색은 Overlay Color로 칠한다. 예: GUI/Text Shader). 비우면 덮지 않는다")]
    [SerializeField] private Material overlayMaterial;
    [Tooltip("몸 위에 덮는 색. 알파가 클수록 더 하얗게 보인다 (깜빡이며 Overlay Min Alpha까지 옅어진다)")]
    [SerializeField] private Color overlayColor = new Color(0.97f, 0.97f, 0.94f, 0.85f);
    [SerializeField, Range(0f, 1f)] private float overlayMinAlpha = 0.6f;
    [Tooltip("굳어 있는 동안 머리 위에 띄울 아이콘 (예: Buff_Debuff_Icons/Def_0). 비우면 띄우지 않는다")]
    [SerializeField] private Sprite headIcon;
    [Tooltip("아이콘 높이 (유닛 발밑 기준, 월드 단위)")]
    [SerializeField] private float headIconHeight = 1.6f;
    [Tooltip("아이콘 크기 배율 (1 = 그림 원래 크기)")]
    [SerializeField, Min(0.1f)] private float headIconScale = 2.5f;

    public float Chance => chance;
    public int TriggerDistance => triggerDistance;
    public int Turns => turns;
    public int CooldownTurns => cooldownTurns;
    public float DamageReductionPercent => damageReductionPercent;
    public float HealPercent => healPercent;
    public float HealPerTurnPercent => healPerTurnPercent;
    public int SummonCount => summonCount;
    public GameObject CastEffect => castEffect;
    public Material OverlayMaterial => overlayMaterial;
    public Color OverlayColor => overlayColor;
    public float OverlayMinAlpha => overlayMinAlpha;
    public Sprite HeadIcon => headIcon;
    public float HeadIconHeight => headIconHeight;
    public float HeadIconScale => headIconScale;
}
