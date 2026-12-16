using UnityEngine;

// Healing and accuracy are independent, refreshed rather than stacked.
public sealed class PlayerTimedBuffStatus : MonoBehaviour
{
    public int HealingTurns { get; private set; }
    public int PendingHealing { get; private set; }
    public int FocusTurns { get; private set; }
    public int AccuracyPercent { get; private set; }
    private bool freshHeal, freshFocus;
    private UnitStats owner;
    private TurnManager turns;
    private readonly int[] potionTurns = new int[6];
    private readonly int[] potionPercents = new int[6];
    private readonly bool[] freshPotions = new bool[6];

    public int PotionTurns(PotionBuff buff) => potionTurns[(int)buff];
    public static int PotionBonus(Component unit, PotionBuff buff) =>
        unit != null && unit.TryGetComponent(out PlayerTimedBuffStatus status) &&
        status.isActiveAndEnabled && status.owner != null && !status.owner.IsDead && status.PotionTurns(buff) > 0
            ? status.potionPercents[(int)buff] : 0;

    public static float PotionScale(Component unit, PotionBuff buff) => 1f + PotionBonus(unit, buff) / 100f;

    public static void ApplyPotion(UnitStats unit, ItemData item)
    {
        if (unit == null || unit.IsDead || item == null || !item.IsBuffPotion) return;
        var status = Get(unit);
        int index = (int)item.potionBuff;
        status.potionTurns[index] = item.potionBuffTurns;
        status.potionPercents[index] = item.potionBuffPercent;
        status.freshPotions[index] = true;
    }

    public static int AccuracyBonus(Component unit) => unit != null && unit.TryGetComponent(out PlayerTimedBuffStatus status) &&
        status.isActiveAndEnabled && status.owner != null && !status.owner.IsDead && status.FocusTurns > 0 ? status.AccuracyPercent : 0;

    private static PlayerTimedBuffStatus Get(UnitStats unit)
    {
        var status = unit.GetComponent<PlayerTimedBuffStatus>();
        if (status == null) status = unit.gameObject.AddComponent<PlayerTimedBuffStatus>();
        status.owner = unit;
        if (status.turns != TurnManager.Instance)
        {
            if (status.turns != null) status.turns.PlayerTurnEnded -= status.Tick;
            status.turns = TurnManager.Instance;
            if (status.turns != null) status.turns.PlayerTurnEnded += status.Tick;
        }
        return status;
    }

    public static void HealOverTime(UnitStats unit, int total, int duration)
    {
        if (unit == null || unit.IsDead || total <= 0 || duration <= 0) return;
        var status = Get(unit);
        status.PendingHealing = total; status.HealingTurns = duration; status.freshHeal = true;
    }

    public static void Focus(UnitStats unit, int percent, int duration)
    {
        if (unit == null || unit.IsDead || duration <= 0) return;
        var status = Get(unit);
        status.AccuracyPercent = Mathf.Clamp(percent, 0, 100); status.FocusTurns = duration; status.freshFocus = true;
    }

    public void Tick()
    {
        if (owner == null || owner.IsDead) { Clear(); return; }
        for (int i = 1; i < potionTurns.Length; i++)
        {
            if (freshPotions[i]) freshPotions[i] = false;
            else if (potionTurns[i] > 0 && --potionTurns[i] == 0) potionPercents[i] = 0;
        }
        if (freshHeal) freshHeal = false;
        else if (HealingTurns > 0)
        {
            int amount = Mathf.CeilToInt((float)PendingHealing / HealingTurns);
            PendingHealing -= amount; HealingTurns--;
            owner.Heal(amount);
        }
        if (freshFocus) freshFocus = false;
        else if (FocusTurns > 0 && --FocusTurns == 0) AccuracyPercent = 0;
    }

    private void Update() { if (owner == null || owner.IsDead) Clear(); }
    private void Clear()
    {
        PendingHealing = HealingTurns = FocusTurns = AccuracyPercent = 0;
        freshHeal = freshFocus = false;
        System.Array.Clear(potionTurns, 0, potionTurns.Length);
        System.Array.Clear(potionPercents, 0, potionPercents.Length);
        System.Array.Clear(freshPotions, 0, freshPotions.Length);
    }
    private void OnDisable()
    {
        if (turns != null) turns.PlayerTurnEnded -= Tick;
        turns = null; Clear();
    }
}
