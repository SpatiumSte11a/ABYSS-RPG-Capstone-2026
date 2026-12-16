using System;
using UnityEngine;

// Apply the class selected in the main menu (PlayerClassSession) to the new player once:
// starting level, base attributes, starting weapon and appearance.
// Without a selected class (e.g., when opening a dungeon scene directly), keep the test prefab values.
// Do not run this in Start. PlayerPersistence calls ApplySelectedClass only for new games,
// never when restoring a save, scene transition, or retry snapshot.
public class PlayerClassSetup : MonoBehaviour
{
    [Tooltip("CharacterAttributes on this Player")]
    [SerializeField] private CharacterAttributes attributes;

    [Tooltip("EquipmentManager on this Player")]
    [SerializeField] private EquipmentManager equipment;

    [Tooltip("PlayerAppearance on this Player")]
    [SerializeField] private PlayerAppearance appearance;

    [Tooltip("PlayerProgression on this Player; automatically found if left empty")]
    [SerializeField] private PlayerProgression progression;

    public PlayerClassDefinition Definition { get; private set; }

    // Remember the class from a save/scene transition.
    // Attributes, appearance and equipment are restored by their own components.
    public void RestoreDefinition(PlayerClassDefinition definition)
    {
        Definition = definition;
    }

    // New-game initialization, called only by PlayerPersistence when this component is enabled.
    public void ApplySelectedClass()
    {
        if (!isActiveAndEnabled)
            return;

        PlayerClassDefinition chosen = PlayerClassSession.Selected;
        if (chosen == null)
            return;

        if (!chosen.IsComplete)
        {
            Debug.LogWarning($"{name}: class '{chosen.name}' has no valid appearance or starting weapon.", this);
            return;
        }

        if (attributes == null) attributes = GetComponent<CharacterAttributes>();
        if (equipment == null) equipment = GetComponent<EquipmentManager>();
        if (appearance == null) appearance = GetComponent<PlayerAppearance>();
        if (progression == null) progression = GetComponent<PlayerProgression>();

        Definition = chosen;

        // Reset the level-30 / 100-skill-points test progression on new games only.
        if (progression != null)
            progression.ResetForNewGame();
        else
            Debug.LogWarning($"{name}: PlayerProgression is missing.", this);

        // Apply base attributes before equipping the starting weapon.
        // Grant one unspent attribute point only to a newly created class-selected player.
        // UnitStats automatically updates current HP/MP when maximum values change.
        if (attributes != null)
        {
            attributes.SetStartingAttributes(chosen.strength, chosen.agility,
                chosen.vitality, chosen.wisdom, chosen.perception);
            attributes.GrantAttributePoints(1);
        }
        else
            Debug.LogWarning($"{name}: CharacterAttributes is missing.", this);

        // Replace all equipment on the test Player, including its off-hand item.
        // The starting weapon is equipped, NOT placed into the inventory.
        if (equipment != null)
        {
            foreach (EquipmentSlot slot in (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot)))
            {
                if (equipment.GetItem(slot) != null)
                    equipment.Unequip(slot);
            }

            if (!equipment.Equip(chosen.StartingEquipment))
                Debug.LogWarning($"{name}: could not equip '{chosen.StartingEquipment.name}'.", this);
        }
        else
            Debug.LogWarning($"{name}: EquipmentManager is missing.", this);

        // Appearance follows the selected class and updates its weapon pose.
        if (appearance != null)
            appearance.SetAppearance(chosen.appearance);
        else
            Debug.LogWarning($"{name}: PlayerAppearance is missing.", this);
    }
}
