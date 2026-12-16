using System;
using UnityEngine;

// 플레이어 겉모습 = 출신 외형(Profile) + 주무기 자세.
// 무기 칸이 바뀌면 같은 Profile 안에서 무기에 맞는 대기 클립만 고른다. 무기나 스킬 클래스로 Profile을 바꾸지 않는다.
// 기존 Animator를 그대로 쓰고, 이 플레이어 전용 AnimatorOverrideController로 Base Clip 자리만 바꿔 끼운다.
// 그림 위치(UnitHop·UnitImpactFeedback), 좌우 반전, 정렬, 색은 건드리지 않는다.
// 이 컴포넌트를 끄면 Animator를 원래 컨트롤러로 되돌린다.
public class PlayerAppearance : MonoBehaviour
{
    [Tooltip("출신 외형 (Data/CharacterAppearance). 나중에 캐릭터 생성 화면이 SetAppearance로 넘겨준다")]
    [SerializeField] private CharacterAppearanceProfile profile;

    [Tooltip("주무기 칸을 읽을 EquipmentManager (같은 Player 오브젝트)")]
    [SerializeField] private EquipmentManager equipment;

    [Tooltip("그림을 움직이는 Animator (자식 'Visual')")]
    [SerializeField] private Animator animator;

    [Tooltip("Animator 원래 컨트롤러 안의 대기 클립 (Knight). 이 자리에 외형 클립을 끼워 넣는다")]
    [SerializeField] private AnimationClip baseClip;

    private RuntimeAnimatorController originalController;
    private AnimatorOverrideController overrideController;
    private AnimationClip currentClip;
    private SpriteRenderer visual;

    public CharacterAppearanceProfile Profile => profile;

    // Visual이 지금 그리는 그림 (외형 + 무기 자세 + 애니메이션 프레임). UI가 읽기만 한다
    public Sprite CurrentSprite
    {
        get
        {
            if (visual == null && animator != null)
                visual = animator.GetComponent<SpriteRenderer>();

            return visual != null ? visual.sprite : null;
        }
    }

    // 지금 출신 외형과 주무기에 맞는 사망 프레임. UnitDeathMotion이 쓰러지는 순간 읽는다
    public UnitDeathSequence CurrentDeathSequence =>
        profile != null && equipment != null ? profile.GetDeathSequence(CurrentFamily) : null;

    private WeaponFamily CurrentFamily
    {
        get
        {
            EquipmentItemData weapon = equipment.Weapon;
            return weapon != null ? weapon.weaponFamily : WeaponFamily.Unspecified;
        }
    }

    // 나중에 캐릭터 생성(클래스 선택) 화면이 고른 외형을 넘겨준다. null이면 Animator 원래 그림
    public void SetAppearance(CharacterAppearanceProfile newProfile)
    {
        profile = newProfile;

        // 꺼져 있으면 다시 켤 때 맞춘다
        if (isActiveAndEnabled)
            Refresh();
    }

    private bool HasReferences => equipment != null && animator != null && baseClip != null;

    private void Awake()
    {
        if (!HasReferences)
        {
            Debug.LogWarning($"{name}: PlayerAppearance의 Equipment, Animator, Base Clip을 연결해 주세요.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (equipment != null)
            equipment.EquipmentChanged += Refresh;

        // 생성 직후(Animator가 처음 계산하기 전) 바로 맞춰서 원래 기사 그림이 한 프레임 남지 않게 한다
        Refresh();
    }

    private void Start()
    {
        // 다른 컴포넌트의 Awake가 끝난 뒤 한 번 더 확인한다. 바뀐 게 없으면 아무것도 하지 않는다
        Refresh();
    }

    private void OnDisable()
    {
        if (equipment != null)
            equipment.EquipmentChanged -= Refresh;
        UseOriginalController();
    }

    private void OnDestroy()
    {
        if (overrideController != null)
            Destroy(overrideController);
    }

    private void Refresh()
    {
        // 편집 모드에서는 Animator와 프리팹/씬을 건드리지 않는다
        if (!Application.isPlaying || !HasReferences)
            return;

        AnimationClip clip = profile != null ? profile.GetWeaponClip(equipment.Weapon) : null;

        if (clip == null)
        {
            UseOriginalController();
            return;
        }

        if (!UseOverrideController() || clip == currentClip)
            return;

        overrideController[baseClip] = clip;
        currentClip = clip;

        // 지금 상태를 바로 다시 계산해서, 이전 클립 그림이 한 프레임 남지 않게 한다
        if (animator.isActiveAndEnabled)
            animator.Update(0f);
    }

    private bool UseOverrideController()
    {
        if (overrideController == null)
        {
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            if (controller == null || Array.IndexOf(controller.animationClips, baseClip) < 0)
            {
                Debug.LogWarning($"{name}: Animator 컨트롤러에 Base Clip이 없어 외형을 바꾸지 않습니다.", this);
                enabled = false;
                return false;
            }

            originalController = controller;
            overrideController = new AnimatorOverrideController(controller);
            overrideController.name = controller.name + " (PlayerAppearance)";
        }

        if (animator.runtimeAnimatorController != overrideController)
        {
            animator.runtimeAnimatorController = overrideController;
            currentClip = null;
        }

        return true;
    }

    private void UseOriginalController()
    {
        if (animator != null && overrideController != null && animator.runtimeAnimatorController == overrideController)
            animator.runtimeAnimatorController = originalController;

        currentClip = null;
    }
}
