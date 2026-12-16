# Skill trees

Data assets in each class folder drive the K skill window, hotbar, tooltips and combat. Change balance values in the asset Inspector; some filenames keep their original names so existing GUID references remain valid.

Each class has 14 nodes. The two root variants are mutually exclusive and replace the starting attack. Unlocks use the listed prerequisites and invested tree points; each ultimate requires its own branch. Learned active skills can be dragged to the hotbar. Required weapons are checked again on use. Skills and cooldowns are included in the save catalog.

- Warrior: direct attacks, knockback, interruption and guard.
- Mage: arcane projectiles, fire ground, delayed meteor and frost ground.
- Archer: piercing/fan shots, mark, root, retreat and focus. Keen Eye adds bow accuracy; Long Draw adds one tile to bow basic attacks and targeted skills.
- Rogue: exposed armor, approach/retreat, interruption, poison coating and poison execution. Light Foot adds dodge; Vital Sense adds critical chance. These passives require a dagger in the main hand.

Archer and Rogue each have 12 active nodes (including the two exclusive variants) and 2 weapon passives. Their direct damage scales only with PER and AGI respectively. Poison refreshes instead of stacking; Venom Strike consumes the remaining poison. Root blocks movement/charge, not attacks. Movement skills reuse GridPathfinder and recheck each step.

Preview and hit areas share WeaponSkillArea. Damage, costs and turns are executed by WeaponSkillController / PlayerSkills. Temporary combat statuses do not survive scene changes. Projectile speeds are configured in the existing effect prefabs.

Editor validation: SkillTreeChecks, ArcherRogueSkillChecks and WeaponSkillChecks. These run in Edit Mode without saving the open scene. ArcherRogueSkillSetup is a one-time asset/HUD installer, not runtime UI construction; it must not be used as a balance reset tool.
