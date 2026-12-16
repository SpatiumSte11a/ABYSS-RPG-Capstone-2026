using UnityEngine;

// 버프가 켜져 있는 동안 발밑에 천천히 숨 쉬는 원을 깐다(SkillFlourishVfx.AuraRing). 상태는 읽기만 한다.
// 지금은 피의 갈망(WarriorLifestealStatus)만: 아드레날린·철벽은 원래 자기 그림(WarriorBuffStatus)이 있어서 겹치지 않게 뺐다.
// 플레이어에 실행 중에 붙는다(PlayerStatusIcons가 Ensure). 플레이어 프리팹은 바꾸지 않는다.
public sealed class BuffAuraView : MonoBehaviour
{
    private static readonly Color LifestealColor = new Color(0.9f, 0.15f, 0.2f, 0.85f);
    private SpriteRenderer ring;

    public static void Ensure(Component unit)
    {
        if (unit != null && !unit.TryGetComponent(out BuffAuraView _)) unit.gameObject.AddComponent<BuffAuraView>();
    }

    private void LateUpdate()
    {
        bool lifesteal = TryGetComponent(out WarriorLifestealStatus leech) && leech.isActiveAndEnabled && leech.TurnsLeft > 0 &&
                         TryGetComponent(out UnitStats stats) && !stats.IsDead;
        if (!lifesteal)
        {
            if (ring != null && ring.enabled) ring.enabled = false;
            return;
        }
        if (ring == null) ring = SkillFlourishVfx.AuraRing(transform, LifestealColor);
        if (ring == null) return;
        ring.enabled = true;
        // 심장 박동처럼 두 번 뛰고 쉰다
        float beat = Mathf.Repeat(Time.time, 1.1f);
        float pulse = Mathf.Exp(-beat * 9f) + 0.6f * Mathf.Exp(-Mathf.Max(0f, beat - 0.22f) * 9f) * (beat > 0.22f ? 1f : 0f);
        ring.transform.localScale = Vector3.one * (1f + pulse * 0.12f);
        ring.color = new Color(LifestealColor.r, LifestealColor.g, LifestealColor.b, LifestealColor.a * (0.45f + pulse * 0.55f));
    }

    private void OnDisable()
    {
        if (ring != null) ring.enabled = false;
    }
}
