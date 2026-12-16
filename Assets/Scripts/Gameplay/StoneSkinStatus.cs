using UnityEngine;

// 돌 피부 상태 (4층 보스방 리자드 우두머리). StoneSkinRule이 Apply로 붙인다.
//  - 굳는 순간: 체력 회복, 이펙트·소리·알림, 부하 소환 요청(Started 이벤트 → 보스방 DesertBossArena가 소환)
//  - 굳어 있는 동안: 몸 전체가 하얀 돌로 덮이고(단색 덮개 그림), 머리 위에 방패 아이콘이 떠서 단단한 상태임을 알린다.
//    받는 피해는 줄거나(100%면 무적, UnitStats.ApplyDamage → Reduce) 자기 턴마다 체력이 조금 찬다
//  - 자기 턴이 turns번 시작되면(또는 죽으면) 풀리고 덮개와 아이콘이 사라진다
// 몸 그림(SpriteRenderer)의 색·머티리얼은 바꾸지 않고, 그 위에 덮개 그림을 하나 더 그린다.
public sealed class StoneSkinStatus : MonoBehaviour
{
    private UnitStats stats;
    private SpriteRenderer body;
    private SpriteRenderer overlay;
    private SpriteRenderer icon;
    private StoneSkinSettings settings;
    private float reduction;
    private int turnsLeft;
    private bool subscribed;

    public bool Active => turnsLeft > 0;
    // 남은 자기 턴 수 (HUD 상태 아이콘이 읽기만 한다)
    public int TurnsLeft => turnsLeft;

    // 굳는 순간 (굳은 유닛, 불러올 부하 수). 보스방이 듣고 부하를 소환한다
    public static event System.Action<EnemyController, int> Started;

    public static bool IsActive(Component unit) =>
        unit != null && unit.TryGetComponent(out StoneSkinStatus status) && status.Active;

    public static void Apply(EnemyController enemy, StoneSkinSettings settings)
    {
        if (enemy == null || settings == null || !enemy.TryGetComponent(out UnitStats unit) || unit.IsDead)
            return;

        if (!enemy.TryGetComponent(out StoneSkinStatus status))
            status = enemy.gameObject.AddComponent<StoneSkinStatus>();
        status.Begin(unit, settings);
    }

    // UnitStats가 피해를 줄 때 부른다. 굳어 있으면 줄인 피해(최소 1)를 돌려주고, 무적(100%)이면 0을 돌려준다
    public static float ReduceResolved(UnitStats unit, float damage)
    {
        if (damage <= 0f || unit == null || !unit.TryGetComponent(out StoneSkinStatus status) || !status.Active)
            return damage;
        if (status.reduction >= 1f)
        {
            int healed = Mathf.RoundToInt(damage * .5f);
            if (healed > 0 && unit.CurrentHealth < unit.MaxHealth) unit.Heal(healed);
            return 0f;
        }
        return damage * (1f - status.reduction);
    }

    public static int Reduce(UnitStats unit, int damage)
    {
        if (damage <= 0 || unit == null || !unit.TryGetComponent(out StoneSkinStatus status) || !status.Active)
            return damage;
        if (status.reduction >= 1f)
        {
            // Stone Skin converts half of the damage reaching this protection into HP.
            int healed = Mathf.RoundToInt(damage * .5f);
            if (healed > 0 && unit.CurrentHealth < unit.MaxHealth) unit.Heal(healed);
            return 0;
        }
        return Mathf.Max(1, Mathf.RoundToInt(damage * (1f - status.reduction)));
    }

    private void Begin(UnitStats unit, StoneSkinSettings newSettings)
    {
        stats = unit;
        settings = newSettings;
        if (body == null) body = GetComponentInChildren<SpriteRenderer>();
        reduction = Mathf.Clamp01(settings.DamageReductionPercent / 100f);
        turnsLeft = settings.Turns;

        int heal = Mathf.RoundToInt(stats.MaxHealth * settings.HealPercent / 100f);
        if (heal > 0) stats.Heal(heal);

        ShowLook(true);
        EnemyController.SpawnEffect(settings.CastEffect, transform.position);
        GameSfx.PlayFrom(SfxId.BuffUp, this);
        Abyss.UI.AbyssHUD.Notify("The Lizard Chief turns to stone and can't be hurt! It calls for help!");
        Started?.Invoke(GetComponent<EnemyController>(), settings.SummonCount);

        if (!subscribed && TurnManager.Instance != null)
        {
            TurnManager.Instance.UnitTurnStarted += OnUnitTurnStarted;
            stats.Died += OnDied;
            subscribed = true;
        }
    }

    // 자기 턴이 시작될 때마다 체력을 조금 채우고 1턴 줄인다
    private void OnUnitTurnStarted(UnitStats unit, Vector3Int cell)
    {
        if (unit != stats || turnsLeft <= 0 || stats.IsDead)
            return;
        int heal = Mathf.RoundToInt(stats.MaxHealth * settings.HealPerTurnPercent / 100f);
        if (heal > 0 && stats.CurrentHealth < stats.MaxHealth) stats.Heal(heal);
        turnsLeft--;
        if (turnsLeft == 0)
        {
            ShowLook(false);
            Abyss.UI.AbyssHUD.Notify("The Lizard Chief's stone skin crumbles.");
        }
    }

    // 굳은 채로 죽으면 시체에 덮개가 남지 않게 지운다
    private void OnDied()
    {
        turnsLeft = 0;
        ShowLook(false);
    }

    private void ShowLook(bool on)
    {
        if (on)
        {
            if (overlay == null && body != null && settings.OverlayMaterial != null)
                overlay = MakeChild("StoneOverlay", body.transform, settings.OverlayMaterial, body.sortingOrder + 1);
            if (icon == null && settings.HeadIcon != null)
            {
                icon = MakeChild("StoneIcon", transform, null, 200);
                icon.sprite = settings.HeadIcon;
                icon.transform.localScale = Vector3.one * settings.HeadIconScale;
            }
        }
        if (overlay != null) overlay.gameObject.SetActive(on);
        if (icon != null) icon.gameObject.SetActive(on);
    }

    private SpriteRenderer MakeChild(string childName, Transform parent, Material material, int order)
    {
        var child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        SpriteRenderer renderer = child.AddComponent<SpriteRenderer>();
        if (material != null) renderer.sharedMaterial = material;
        renderer.sortingLayerID = body != null ? body.sortingLayerID : 0;
        renderer.sortingOrder = order;
        return renderer;
    }

    // 덮개는 몸 그림(애니메이션 프레임·좌우 방향)을 매 프레임 따라 하고, 하얗게 숨 쉬듯 깜빡인다. 아이콘은 위아래로 살짝 흔들린다
    private void LateUpdate()
    {
        if (!Active)
            return;

        float pulse = (Mathf.Sin(Time.time * 5f) + 1f) * 0.5f;
        if (overlay != null && body != null)
        {
            overlay.sprite = body.sprite;
            overlay.flipX = body.flipX;
            overlay.flipY = body.flipY;
            Color color = settings.OverlayColor;
            color.a = Mathf.Lerp(settings.OverlayMinAlpha, settings.OverlayColor.a, pulse);
            overlay.color = color;
        }
        if (icon != null)
            icon.transform.localPosition = Vector3.up * (settings.HeadIconHeight + pulse * 0.08f);
    }

    private void OnDestroy()
    {
        if (subscribed && TurnManager.Instance != null)
            TurnManager.Instance.UnitTurnStarted -= OnUnitTurnStarted;
        if (subscribed && stats != null)
            stats.Died -= OnDied;
    }
}
