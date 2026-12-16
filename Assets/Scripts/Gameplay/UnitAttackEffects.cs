using UnityEngine;

public class UnitAttackEffects : MonoBehaviour
{
    [SerializeField] private GameObject swordAttackPrefab;
    [SerializeField] private GameObject axeOverheadPrefab;
    [SerializeField] private GameObject spearOverheadPrefab;
    [SerializeField] private GameObject bluntOverheadPrefab;
    [SerializeField] private SkillEffectView magicAttackPrefab;
    [SerializeField] private bool enemyMagicShot;
    public bool EnemyMagicShot => enemyMagicShot && magicAttackPrefab != null;
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private float heightOffset = 0.25f;

    [Header("Bow Basic Attack (비우면 활도 검 효과를 쓴다)")]
    [Tooltip("활 기본 공격 화살 (Effects/Skills/Weapon/ArcherBasicArrow)")]
    [SerializeField] private BowShotView bowArrowPrefab;

    [Tooltip("활 기본 공격이 실제로 맞았을 때 한 번 뜨는 작은 효과 (Effects/Skills/Weapon/ArcherBasicImpact)")]
    [SerializeField] private SkillEffectView bowImpactPrefab;

    [Tooltip("치명타일 때 명중 효과 색 (그림 색에 곱한다)")]
    [SerializeField] private Color bowCriticalTint = new Color(1f, 0.88f, 0.66f);

    [Tooltip("막혔을 때 명중 효과 색 (그림 색에 곱한다)")]
    [SerializeField] private Color bowBlockTint = new Color(0.76f, 0.82f, 1f);

    [Header("Basic Weapon Overhead (머리 위 무기 연출. 비우면 검 효과를 쓴다)")]
    [Tooltip("활 (Effects/BowAttackEffect)")]
    [SerializeField] private GameObject bowOverheadPrefab;

    [Tooltip("쌍단검 (Effects/DaggersAttackEffect)")]
    [SerializeField] private GameObject daggerOverheadPrefab;

    [Tooltip("지팡이/마법 무기 (Effects/Interactions/MagicEffect). 날아가는 마법 탄(magicAttackPrefab)과 별개")]
    [SerializeField] private GameObject staffOverheadPrefab;

    [Header("Body Motion (플레이어 기본 공격용. 비우면 몸이 움직이지 않는다)")]
    [Tooltip("공격할 때 몸 그림을 움직이는 같은 오브젝트의 UnitAttackMotion")]
    [SerializeField] private UnitAttackMotion attackMotion;

    private UnitFacing unitFacing;
    private FogOfWar fog;
    private bool fogSearched;

    // 화살과 명중 효과가 둘 다 연결돼 있을 때만 활 연출을 쓴다
    public bool HasBowShot => bowArrowPrefab != null && bowImpactPrefab != null;

    // 몸 그림의 중심. 그림이 없거나 꺼져 있으면(안개) 유닛 위치를 쓴다
    public Vector3 BodyCenter
    {
        get
        {
            if (visual == null || !visual.enabled)
                return transform.position;

            Vector3 center = visual.bounds.center;
            center.z = transform.position.z;
            return center;
        }
    }

    private void Awake()
    {
        unitFacing = GetComponent<UnitFacing>();
    }

    public System.Collections.IEnumerator PlayMagicAttack(Vector3 target)
    {
        if (magicAttackPrefab == null) yield break;
        var effect = Instantiate(magicAttackPrefab, transform.position, Quaternion.identity);
        yield return effect.PlayAndWait(transform.position, target, Color.white);
    }

    // 화살이 일정한 속도(화살 프리팹의 flightSpeed)로 목표 몸 중심으로 날아간다. 기다리기와 판정은 부르는 쪽이 그대로 한다.
    // 날아가는 시간(초)을 돌려준다. 화살이 안 보일 때(안개)도 같은 시간이다. impactPoint는 명중 효과를 띄울 위치(목표 몸 중심)
    // from은 몸을 기울이기 전의 BodyCenter. 기울인 몸의 중심을 쓰면 화살 경로와 날아가는 시간이 달라진다
    public float PlayBowAttack(Component target, Vector3 from, out Vector3 impactPoint)
    {
        impactPoint = transform.position;
        if (target == null || bowArrowPrefab == null)
            return 0f;

        Vector3 targetCenter = target.transform.position;
        UnitAttackEffects targetEffects = target.GetComponent<UnitAttackEffects>();
        if (targetEffects != null)
            targetCenter = targetEffects.BodyCenter;

        impactPoint = targetCenter;

        // 편집 모드 검사에서는 만들지 않고, 안개 속 적에게는 화살을 보여주지 않는다
        if (Application.isPlaying && IsShownToPlayer(target))
        {
            BowShotView arrow = Instantiate(bowArrowPrefab, from, Quaternion.identity);
            arrow.Launch(from, targetCenter);
        }

        return bowArrowPrefab.Duration(from, targetCenter);
    }

    // Empty ground and breakable props use the same arrow speed as a normal shot.
    // Enemy-only flight timing; player bow attacks retain their original speed.
    public float PlayEnemyBowAttackAt(Vector3 target, Vector3 from)
    {
        if (bowArrowPrefab == null || !Application.isPlaying || visual == null || !visual.enabled) return 0f;
        return Instantiate(bowArrowPrefab, from, Quaternion.identity).LaunchEnemy(from, target);
    }

    public float PlayBowAttackAt(Vector3 target, Vector3 from)
    {
        if (bowArrowPrefab == null) return 0f;
        if (Application.isPlaying && visual != null && visual.enabled)
            Instantiate(bowArrowPrefab, from, Quaternion.identity).Launch(from, target);
        return bowArrowPrefab.Duration(from, target);
    }

    // 판정과 피해 적용이 끝난 직후 한 번 부른다. 빗나감/회피/판정 없는 0 피해는 띄우지 않는다
    public void PlayBowImpact(Component target, Vector3 point, CombatResult result, int applied)
    {
        // 편집 모드 검사에서 열린 씬에 효과 오브젝트가 생기지 않게 한다
        if (bowImpactPrefab == null || !Application.isPlaying)
            return;

        if (!ShouldPlayBowImpact(result, applied) || !IsShownToPlayer(target))
            return;

        Color tint = result.critical ? bowCriticalTint : result.blocked ? bowBlockTint : Color.white;

        // 목표가 쓰러져 사라져도 효과는 끝까지 보이도록 자식으로 붙이지 않는다
        SkillEffectView impact = Instantiate(bowImpactPrefab, point, Quaternion.identity);
        impact.Play(point, point, tint);
    }

    public static bool ShouldPlayBowImpact(CombatResult result, int applied) =>
        result != null && result.hit && !result.dodged && (applied > 0 || result.blocked);

    // 안개 속 적에게는 띄우지 않는다(위치가 드러나지 않게). F8 전체 공개 중에는 UnitDamageText처럼 보여준다
    private bool IsShownToPlayer(Component target)
    {
        if (target == null)
            return false;

        // 그림이 꺼져 있으면(안개) 보여주지 않는다. UnitImpactFeedback과 같은 기준
        UnitAttackEffects targetEffects = target.GetComponent<UnitAttackEffects>();
        if (targetEffects != null && targetEffects.visual != null && !targetEffects.visual.enabled)
            return false;

        EnemyController enemy = target.GetComponent<EnemyController>();
        if (enemy == null)
            return true;

        if (!fogSearched)
        {
            fog = FindAnyObjectByType<FogOfWar>();
            fogSearched = true;
        }

        bool revealAll = fog != null && fog.isActiveAndEnabled && fog.DebugRevealAll;
        return revealAll || enemy.IsVisibleToPlayer(fog);
    }

    public void PlaySwordAttack(Vector3Int direction)
    {
        PlayOverhead(swordAttackPrefab, direction);
    }

    public void PlayEnemyMeleeAttack(Vector3Int direction)
    {
        PlayOverhead(spearOverheadPrefab != null ? spearOverheadPrefab : swordAttackPrefab, direction);
    }

    // 표시만 재생한다. 몬스터의 준비 시간·반동·발사체·피해 판정은 기존 공격 코드가 처리한다.
    public void PlayWeaponOverhead(WeaponFamily family, Vector3Int direction)
    {
        if (!Application.isPlaying || visual == null || !visual.enabled) return;
        GameObject prefab = family switch
        {
            WeaponFamily.Bow => bowOverheadPrefab,
            WeaponFamily.Dagger => daggerOverheadPrefab,
            WeaponFamily.Staff => staffOverheadPrefab,
            WeaponFamily.Spear => spearOverheadPrefab,
            _ => null
        };
        if (TryGetComponent(out PlayerAppearance appearance) && appearance.Profile != null &&
            TryGetComponent(out EquipmentManager equipment))
        {
            prefab = appearance.Profile.GetWeaponPoseName(equipment.Weapon) switch
            {
                "Axe" => axeOverheadPrefab,
                "Blunt" => bluntOverheadPrefab,
                "Spear" => spearOverheadPrefab,
                _ => prefab
            };
        }
        PlayOverhead(prefab != null ? prefab : swordAttackPrefab, direction);
    }

    // 플레이어 기본 공격 시작에 한 번 부른다. 장착 무기 종류에 맞는 그림만 머리 위에 띄우고, 화살/마법 탄/판정은 건드리지 않는다
    // 원거리 무기는 몸을 앞으로 기울이기 시작하고, 쏘기 전에 기다릴 시간(초)을 돌려준다. 근접 무기는 0이다
    public float PlayBasicWeaponAttack(WeaponFamily family, Vector3Int direction)
    {
        // 편집 모드 검사에서는 만들지 않고, 몸 그림이 꺼져 있으면(안 보이는 유닛) 띄우지 않는다
        if (!Application.isPlaying || visual == null || !visual.enabled)
            return 0f;

        PlayWeaponOverhead(family, direction);

        return attackMotion != null ? attackMotion.Prepare(family, direction) : 0f;
    }

    // 실제로 쏘거나 휘두르는 순간 한 번 부른다. 원거리는 뒤로 젖히고 근접은 앞으로 숙인다
    public void ReleaseBasicWeaponAttack(WeaponFamily family, Vector3Int direction)
    {
        if (!Application.isPlaying || visual == null || !visual.enabled)
            return;

        if (attackMotion != null)
            attackMotion.Play(family, direction);
    }

    // 머리 위에 한 번 재생되는 무기 그림을 만든다. 없애기는 프리팹의 AttackEffect가 한다
    private void PlayOverhead(GameObject prefab, Vector3Int direction)
    {
        if (prefab == null || visual == null)
            return;

        Vector3 spawnPosition = new Vector3(
            visual.bounds.center.x,
            visual.bounds.max.y + heightOffset,
            transform.position.z
        );

        GameObject effect = Instantiate(
            prefab,
            spawnPosition,
            Quaternion.identity
        );

        SpriteRenderer effectRenderer =
            effect.GetComponent<SpriteRenderer>();

        if (effectRenderer == null)
            return;

        if (direction.x < 0)
        {
            effectRenderer.flipX = true;
        }
        else if (direction.x > 0)
        {
            effectRenderer.flipX = false;
        }
        else if (unitFacing != null)
        {
            effectRenderer.flipX = !unitFacing.IsFacingRight;
        }
    }
}
