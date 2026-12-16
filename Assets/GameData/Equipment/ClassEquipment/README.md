# Class equipment

84 equipment assets: 4 classes x 3 slots (Helmet / Body / Boots) x 7 grades.
Each equipment asset has a matching ItemData under Assets/GameData/Items/ClassEquipment.

| Class | Primary | Secondary (design reference only) |
|---|---|---|
| Warrior | STR | VIT |
| Mage | WIS | PER |
| Archer | PER | AGI |
| Rogue | AGI | STR |

Only the primary attribute is granted by equipment. No secondary bonus or class restriction is implemented.

| Grade | Primary bonus per piece |
|---|---|
| Bronze | +1 |
| Silver | +2 |
| Gold | +3 |
| Emerald | +4 |
| Diamond | +5 |
| Adamantite | +6 |
| Arcanite | +7 |

Three matching pieces total +3 through +21. These are initial balance values, editable in each EquipmentItemData's Bonus Attribute / Attribute Bonus fields. No other combat bonuses were added to these new items.

Bonuses are summed in CharacterStatCalculator, displayed in StatsWindow and ItemTooltipText, and removed on unequip. Base CharacterAttributes and point allocation limit 30 remain unchanged; equipment can raise effective attributes above 30. UnitStats refreshes HP/MP on EquipmentChanged.

All 84 ItemData assets are appended to Player.prefab / InventoryActions / Equipment Items, allowing equipment to return to inventory on replacement/removal. Starting inventory grants 24 items: four classes' Helmet / Body / Boots at Bronze and Arcanite, one each, plus six HP/MP potion stacks (30 occupied slots). Previous ten test ItemData assets and eight unreferenced legacy EquipmentItemData assets were removed. Equipped spear and shield remain. Loot tables and automatic upgrading are unchanged. To supply items for testing, assign the desired ItemData to the existing InventoryTestItems component.

Icons: ClassEquipment.png (35 approved custom icons), OriginalClassEquipment.png (49 icons from the existing downloaded item pack), under Assets/Art/AbyssDungeon/UI/Icons. Both use native 32x32 slices, Point filtering, no mipmaps, no texture compression. Existing icon files and their GUIDs are preserved.
