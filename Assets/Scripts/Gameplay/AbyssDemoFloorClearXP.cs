using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Demo only. Award a completion bonus after the boss is dead AND no living
// enemies remain in the currently loaded dungeon scene. One bonus per visit.
// This uses the existing EnemyExperienceReward death callback, so nothing needs
// to be assigned in the scene Inspector.
public static class AbyssDemoFloorClearXP
{
    private const int GoblinFloorBonusXP = 900;
    private const int SkeletonFloorBonusXP = 1800;

    // Unity 6: Scene.handle is a SceneHandle, not an int.
    // Store the raw identity explicitly to avoid obsolete implicit conversions.
    private static ulong currentSceneHandle;
    private static bool hasTrackedScene;
    private static bool bossDefeated;
    private static bool bonusClaimed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        currentSceneHandle = 0;
        hasTrackedScene = false;
        bossDefeated = false;
        bonusClaimed = false;
    }

    public static void NotifyEnemyDied(GameObject defeated)
    {
        if (defeated == null)
            return;

        Scene scene = defeated.scene;
        bool goblinFloor = scene.name == "DungeonFloor01_Goblins";
        bool skeletonFloor = scene.name == "DungeonTest";
        if (!goblinFloor && !skeletonFloor)
            return;

        ulong sceneHandle = scene.handle.GetRawData();
        if (!hasTrackedScene || currentSceneHandle != sceneHandle)
        {
            hasTrackedScene = true;
            currentSceneHandle = sceneHandle;
            bossDefeated = false;
            bonusClaimed = false;
        }

        if (bonusClaimed)
            return;

        string bossPrefabName = goblinFloor ? "Gob5" : "Necromancer";
        if (defeated.name.StartsWith(bossPrefabName, StringComparison.Ordinal))
            bossDefeated = true;

        if (!bossDefeated)
            return;

        // Dead enemies may remain in AllEnemies until Unity destroys them
        // at the end of this frame. Count only the enemies still alive.
        foreach (EnemyController enemy in EnemyController.AllEnemies)
        {
            if (enemy != null && enemy.gameObject.scene.handle.GetRawData() == sceneHandle && !enemy.IsDead)
                return;
        }

        PlayerProgression progression = UnityEngine.Object.FindFirstObjectByType<PlayerProgression>();
        if (progression == null)
            return;
        PlayerPersistence persistence = progression.GetComponent<PlayerPersistence>();
        if (persistence != null && !persistence.IsRestored)
            return;

        bonusClaimed = true;
        int bonus = goblinFloor ? GoblinFloorBonusXP : SkeletonFloorBonusXP;
        progression.AddExperience(bonus);
        string message = "FLOOR CLEARED: +" + bonus + " XP";
        Debug.Log(message);
        GameSfx.Play(SfxId.FloorClear);
        Abyss.UI.AbyssHUD.Notify(message);
    }
}
