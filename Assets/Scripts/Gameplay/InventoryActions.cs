using System;
using UnityEngine;

// 기존 체력·장비·턴 API에 아이템 행동을 연결한다.
public sealed class InventoryActions : MonoBehaviour
{
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private PlayerController player;
    [SerializeField] private UnitStats stats;
    [SerializeField] private EquipmentManager equipment;
    [SerializeField] private PlayerFoodRecovery foodRecovery;
    [Tooltip("교체한 장비를 가방으로 돌려줄 때 사용할 아이템 목록")]
    [SerializeField] private ItemData[] equipmentItems = Array.Empty<ItemData>();
    public event Action<string> Notice;
    // 능력치가 모자라서 장착하지 못했을 때 (장착하려던 칸, 그 장비). 가방 창이 그 칸 위에 빨간 경고를 띄운다
    public event Action<EquipmentSlot, EquipmentItemData> RequirementNotMet;
    // 체술 이동 중에는 아이템도 쓰지 않는다
    public bool CanAct => player != null && stats != null && !stats.IsDead &&
        !player.IsActing && !player.HasQueuedMovement && !AthleticsRuntime.IsMovingUnit(player) &&
        TurnManager.Instance != null && TurnManager.Instance.CanPlayerAct;

    // 전투가 아닐 때 걷는 중(마우스 경로·키보드 이동)이면 장비는 바로 바꿀 수 있다. 걸음이 턴을 넘기므로 따로 턴을 쓰지 않는다.
    // 전투 중이거나 체술 이동 중이면 지금처럼 멈춘 뒤에만 바꾼다
    // 장비 끼기·빼기·가방 정리를 지금 할 수 있는지 (멈춰 있는 내 턴, 또는 전투 밖에서 걷는 중)
    public bool CanEquip => CanAct || EquipWhileWalking;
    private bool EquipWhileWalking => player != null && stats != null && !stats.IsDead &&
        (player.IsActing || player.HasQueuedMovement) && !AthleticsRuntime.IsMovingUnit(player) &&
        TurnManager.Instance != null && !TurnManager.Instance.IsInCombat;

    public bool Use(ItemData item)
    {
        if (!CheckReady()) return false;
        int index = inventory.Find(item);
        if (item == null || !item.CanUse || index < 0) return Fail("Item is unavailable.");
        if (item.IsBook) return ReadBook(item, index);
        bool heals = item.healAmount > 0 && stats.CurrentHealth < stats.MaxHealth;
        bool restores = item.manaAmount > 0 && stats.CurrentMana < stats.MaxMana;
        bool recovers = item.RecoversOverTurns &&
            ((item.recoveryTotalHp > 0 && stats.CurrentHealth < stats.MaxHealth) ||
             (item.recoveryTotalMp > 0 && stats.CurrentMana < stats.MaxMana));
        if (!heals && !restores && !recovers && !item.IsBuffPotion) return Fail("HP / MP is already full.");
        if (recovers && foodRecovery == null) return Fail("Food recovery is not connected.");
        inventory.Remove(index, 1);
        // 음식(턴마다 회복)은 씹는 소리, 물약은 마시는 소리 + 회복
        GameSfx.Play(recovers ? SfxId.EatFood : SfxId.DrinkPotion);
        if (heals)
        {
            GameSfx.Play(SfxId.Heal);
            stats.Heal(ClassBalanceTalents.PotionRecovery(this, item, item.healAmount));
        }
        if (restores) stats.RestoreMana(ClassBalanceTalents.PotionRecovery(this, item, item.manaAmount));
        if (item.IsBuffPotion) PlayerTimedBuffStatus.ApplyPotion(stats, item);
        // 턴을 넘기기 전에 시작한다. 이번에 넘어가는 턴은 세지 않고, 첫 회복은 플레이어의 다음 행동 뒤에 온다
        if (recovers) foodRecovery.Begin(item);
        Finish(item.DisplayName + " used");
        return true;
    }

    // 책(소비): 능력치 +, Skill Point +, 스킬 초기화. 쓸 수 없으면(능력치 최대, 초기화할 스킬 없음) 소비하지 않는다. 성공하면 한 턴을 쓴다
    private bool ReadBook(ItemData item, int index)
    {
        CharacterAttributes attributes = GetComponent<CharacterAttributes>();
        PlayerProgression progression = GetComponent<PlayerProgression>();
        PlayerSkills skills = GetComponent<PlayerSkills>();
        if (item.raisesAttribute && attributes == null) return Fail("Attributes are not connected.");
        if (item.raisesAttribute && attributes.GetBookBonus(item.bookAttribute) >= CharacterAttributes.MaxBookBonus && item.bookSkillPoints <= 0 && !item.resetsSkills)
            return Fail("Book attribute bonus already at maximum (+30).");
        if (item.bookSkillPoints > 0 && progression == null) return Fail("Skill points are not connected.");
        if (item.resetsSkills && (skills == null || progression == null)) return Fail("Skills are not connected.");
        if (item.resetsSkills && !skills.HasResettableSkills) return Fail("No learned skills to reset.");

        inventory.Remove(index, 1);
        GameSfx.Play(SfxId.LevelUp);
        string result = item.DisplayName + " read";
        // 추가 능력치로만 더한다(장비 착용 조건에는 안 셈)
        if (item.raisesAttribute)
        {
            int before = attributes.GetBookBonus(item.bookAttribute);
            attributes.AddBookBonus(item.bookAttribute, item.bookAttributeAmount);
            result += ": " + item.bookAttribute + " +" + (attributes.GetBookBonus(item.bookAttribute) - before);
        }
        if (item.bookSkillPoints > 0)
        {
            progression.GrantSkillPoints(item.bookSkillPoints);
            result += (item.raisesAttribute ? ", " : ": ") + "Skill Point +" + item.bookSkillPoints;
        }
        if (item.resetsSkills)
            result += ": skills reset, Skill Point +" + skills.ResetLearnedSkills();
        Finish(result);
        return true;
    }

    public bool Equip(int index, EquipmentSlot? target = null)
    {
        bool walking = EquipWhileWalking;
        if (!walking && !CheckReady()) return false;
        if (inventory == null) return false;
        if (equipment == null || !inventory.CanExchangeEquipment(index)) return Fail("Cannot equip this item.");
        ItemData item = inventory.Slots[index].Item;
        EquipmentItemData next = item.equipment;
        if (next == null) return Fail("Equipment data is missing.");
        EquipmentSlot slot = target ?? equipment.PreferredSlot(next);
        if (!EquipmentManager.Fits(next, slot)) return Fail("This item does not fit this equipment slot.");
        if (!equipment.MeetsRequirements(next))
        {
            if (next.UsesLevelOrBaseRequirement)
            {
                RequirementNotMet?.Invoke(slot, next);
                return Fail(next.LevelOrBaseRequirementText() + ".");
            }
            CharacterAttributes attributes = GetComponent<CharacterAttributes>();
            string required = "Requires base " + next.requiredAttribute + " " + next.requiredBaseAttribute;
            if (next.requiredSecondaryBaseAttribute > 0)
                required += " and " + next.requiredSecondaryAttribute + " " + next.requiredSecondaryBaseAttribute;
            if (attributes != null)
            {
                required += " (current " + next.requiredAttribute + " " + attributes.GetAttribute(next.requiredAttribute);
                if (next.requiredSecondaryBaseAttribute > 0)
                    required += ", " + next.requiredSecondaryAttribute + " " + attributes.GetAttribute(next.requiredSecondaryAttribute);
                required += ")";
            }
            RequirementNotMet?.Invoke(slot, next);
            return Fail(required + ".");
        }
        EquipmentItemData old = equipment.GetItem(slot);
        EquipmentRolls nextRolls = inventory.Slots[index].Rolls;
        EquipmentRolls oldRolls = equipment.GetRolls(slot);
        // 같은 장비라도 추가 능력치가 다르면 바꿔 낄 수 있다
        if (old == next && ReferenceEquals(oldRolls, nextRolls)) return Fail("Already equipped.");
        ItemData previous = FindEquipmentItem(old);
        if (old != null && previous == null) return Fail("Previous equipment needs an inventory item entry.");
        if (!equipment.Equip(next, slot, nextRolls)) return false;
        inventory.ExchangeEquipment(index, previous, oldRolls);
        Finish(item.DisplayName + " equipped", !walking);
        return true;
    }

    public ItemData FindEquipmentItem(EquipmentItemData item) => item == null ? null : Array.Find(equipmentItems,
        entry => entry != null && entry.category == ItemCategory.Equipment && entry.equipment == item);

    public bool Unequip(EquipmentSlot slot)
    {
        bool walking = EquipWhileWalking;
        if ((!walking && !CheckReady()) || inventory == null || equipment == null) return false;
        EquipmentItemData equipped = equipment.GetItem(slot);
        if (equipped == null) return false;
        ItemData item = FindEquipmentItem(equipped);
        if (item == null) return Fail("Equipment needs an inventory item entry.");
        // 추가 능력치를 그대로 지닌 채 가방으로 돌아간다
        if (inventory.Add(item, equipment.GetRolls(slot)) != 0) return Fail("Inventory is full.");
        equipment.Unequip(slot);
        Finish(item.DisplayName + " unequipped", !walking);
        return true;
    }

    // R: 주무기와 보조 칸의 예비 무기를 바꾼다. 가방은 건드리지 않고, 다른 장비 행동처럼 한 턴을 쓴다.
    public bool SwapWeapons()
    {
        bool walking = EquipWhileWalking;
        if ((!walking && !CheckReady()) || inventory == null || equipment == null) return false;
        if (!equipment.SwapWeapons()) return Fail("Reserve weapon does not meet the equipment requirements, or is missing.");
        Finish(equipment.Weapon.itemName + " equipped", !walking);
        return true;
    }

    // 선택한 칸의 묶음만 제거한다. 장착 중인 장비와 다른 칸은 건드리지 않는다.
    public bool Discard(int index)
    {
        if (!CheckReady()) return false;
        if (index < 0 || index >= inventory.Slots.Count) return false;
        ItemStack stack = inventory.Slots[index];
        if (stack == null) return false;
        if (stack.Item.category == ItemCategory.Quest) return Fail("Quest items cannot be discarded.");
        string name = stack.Item.DisplayName;
        int removed = inventory.Remove(index, stack.Count);
        if (removed == 0) return false;
        GameSfx.Play(SfxId.UiBack);
        Finish(name + " x" + removed + " discarded");
        return true;
    }

    private bool CheckReady() => inventory != null && (CanAct || Fail("Wait until movement and the current turn finish."));
    private bool Fail(string message) { GameSfx.PlayUi(SfxId.Error); Notice?.Invoke(message); return false; }
    private void Finish(string message, bool endTurn = true)
    {
        Notice?.Invoke(message);
        if (endTurn) TurnManager.Instance.EndPlayerTurn();
    }
}
