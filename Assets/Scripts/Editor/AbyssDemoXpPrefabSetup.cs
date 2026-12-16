#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// One-time editor action. It updates only EnemyExperienceReward.experience
// on the 15 EXISTING enemy prefabs, preserving the rest of each prefab.
// After successful application this installer can be removed.
public static class AbyssDemoXpPrefabSetup
{
    private readonly struct EnemyXp
    {
        public readonly string Path;
        public readonly int XP;

        public EnemyXp(string subPath, int xp)
        {
            Path = "Assets/Prefabs/Enemies/" + subPath + ".prefab";
            XP = xp;
        }
    }

    private static readonly EnemyXp[] Rewards =
    {
        new EnemyXp("Slimes/SlimeSmall", 15),
        new EnemyXp("Slimes/SlimeMedium", 20),
        new EnemyXp("Slimes/SlimeHat", 25),
        new EnemyXp("Slimes/SlimeSword", 30),
        new EnemyXp("Slimes/SlimeBoss", 150),

        new EnemyXp("Goblins/Gob1", 35),
        new EnemyXp("Goblins/Gob2", 40),
        new EnemyXp("Goblins/Gob3", 55),
        new EnemyXp("Goblins/Gob4", 65),
        new EnemyXp("Goblins/Gob5", 250),

        new EnemyXp("Skeletons/SkeletonSword", 85),
        new EnemyXp("Skeletons/SkeletonArcher", 100),
        new EnemyXp("Skeletons/SkeletonDual", 125),
        new EnemyXp("Skeletons/SkeletonGeneral", 150),
        new EnemyXp("Skeletons/Necromancer", 600)
    };

    [MenuItem("Tools/ABYSS/Balance/Apply Demo Enemy XP Rewards")]
    private static void ApplyRewards()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ABYSS XP", "Exit Play Mode first.", "OK");
            return;
        }

        // Validate every expected prefab before modifying any prefab.
        foreach (EnemyXp entry in Rewards)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.Path);
            if (prefab == null || prefab.GetComponent<EnemyExperienceReward>() == null)
            {
                EditorUtility.DisplayDialog("ABYSS XP: Not applied",
                    "Missing prefab or EnemyExperienceReward:\n" + entry.Path +
                    "\nNothing was modified.", "OK");
                return;
            }
        }

        if (!EditorUtility.DisplayDialog("Apply ABYSS demo XP?",
            "Set the XP values on 15 existing enemy prefabs.\n" +
            "Only EnemyExperienceReward.experience will change.\n\n" +
            "Review the resulting diffs in version control before committing.",
            "Apply", "Cancel"))
            return;

        int updated = 0;
        try
        {
            foreach (EnemyXp entry in Rewards)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(entry.Path);
                try
                {
                    EnemyExperienceReward reward = root.GetComponent<EnemyExperienceReward>();
                    SerializedObject serializedReward = new SerializedObject(reward);
                    SerializedProperty xp = serializedReward.FindProperty("experience");
                    if (xp == null)
                        throw new InvalidOperationException("XP field missing in " + entry.Path);

                    xp.intValue = entry.XP;
                    serializedReward.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, entry.Path);
                    updated++;
                    Debug.Log("ABYSS Demo XP: " + entry.Path + " => " + entry.XP + " XP");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("ABYSS XP", "Updated " + updated + " enemy prefabs.", "OK");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("ABYSS XP setup stopped",
                "Updated " + updated + " prefabs before an error.\n" +
                "Check the Console and your version control diff.", "OK");
        }
    }
}
#endif
