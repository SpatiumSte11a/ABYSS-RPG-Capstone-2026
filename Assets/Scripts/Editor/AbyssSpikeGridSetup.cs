using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only installation and diagnostics for the one-shot, prefab-free trap grid.
// Kept under the existing script filename to preserve its .meta/GUID.
public static class AbyssSpikeGridSetup
{
    private const string ComponentPath = "Assets/Scripts/Gameplay/AbyssSpikeTrapGrid.cs";
    private const string SheetPath = "Assets/Art/AbyssDungeon/Traps/ABYSS_Traps_AutoSliced_32px.png";
    private const string IndividualRoot = "Assets/Art/AbyssDungeon/Traps/Frames/";
    private const string GasOverlayPath = "Assets/Art/AbyssDungeon/Traps/PoisonGasCloud_32px.png";

    private static readonly string[][] FrameNames =
    {
        new[] { "Spike_0_Idle", "Spike_1_Reveal", "Spike_2_Active", "Spike_3_Recover" },
        new[] { "Fire_0_Idle", "Fire_1_Reveal", "Fire_2_Active", "Fire_3_Recover" },
        new[] { "Poison_0_Idle", "Poison_1_Reveal", "Poison_2_Active", "Poison_3_Recover" },
        new[] { "Signal_0_Idle", "Signal_1_Reveal", "Signal_2_Active", "Signal_3_Recover" }
    };
    private static readonly string[] Folders = { "Spike", "Fire", "Poison", "Signal" };
    private static readonly string[] Properties = { "frames", "fireFrames", "poisonFrames", "signalFrames" };

    [MenuItem("AbyssRPG/Traps/5 - Install All One-Shot Traps")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ABYSS Traps", "Stop Play Mode first.", "OK");
            return;
        }
        try
        {
            DungeonBuilder builder = UnityEngine.Object.FindAnyObjectByType<DungeonBuilder>();
            if (builder == null)
                throw new InvalidOperationException("Open DungeonTest: DungeonBuilder is missing.");
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(ComponentPath);
            Type imported = script != null ? script.GetClass() : null;
            if (imported != typeof(AbyssSpikeTrapGrid))
                throw new InvalidOperationException("Script import mismatch: " + ComponentPath +
                    "\nExpected AbyssSpikeTrapGrid, imported " + (imported != null ? imported.FullName : "NULL") +
                    ". Check duplicate script files or red Console errors. No changes made.");

            // Validate ALL 16 sprites before adding/changing any scene components.
            Sprite[][] art = new Sprite[FrameNames.Length][];
            for (int kind = 0; kind < art.Length; kind++) art[kind] = LoadFrames(kind);

            AbyssSpikeTrapGrid component = builder.GetComponent<AbyssSpikeTrapGrid>();
            bool added = component == null;
            if (component == null) component = Undo.AddComponent<AbyssSpikeTrapGrid>(builder.gameObject);
            if (component == null)
                throw new InvalidOperationException("Could not attach AbyssSpikeTrapGrid. Check Console for earlier errors.");

            Undo.RecordObject(component, "Configure One-Shot Traps");
            SerializedObject data = new SerializedObject(component);
            Required(data, "builder").objectReferenceValue = builder;
            for (int kind = 0; kind < art.Length; kind++)
            {
                SerializedProperty property = Required(data, Properties[kind]);
                property.arraySize = 4;
                for (int frame = 0; frame < 4; frame++)
                    property.GetArrayElementAtIndex(frame).objectReferenceValue = art[kind][frame];
            }
            Sprite gasOverlay = AssetDatabase.LoadAssetAtPath<Sprite>(GasOverlayPath);
            if (gasOverlay == null)
                throw new InvalidOperationException("Missing poison cloud overlay: " + GasOverlayPath +
                    ". Copy the full Assets directory from the Poison Diamond ZIP.");
            Required(data, "poisonGasSprite").objectReferenceValue = gasOverlay;
            data.ApplyModifiedProperties();
            EditorUtility.SetDirty(component);

            // Disable only old scene spawners; do not delete user prefabs or scripts.
            int oldHostsDisabled = 0;
            foreach (GameObject host in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (host.name != "SpikeTrapSpawner" || host.scene != builder.gameObject.scene ||
                    !host.activeSelf || host == builder.gameObject)
                    continue;
                Undo.RecordObject(host, "Disable Legacy Spike Spawner");
                host.SetActive(false);
                oldHostsDisabled++;
            }
            EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
            AssetDatabase.SaveAssets();

            string message = "ALL_TRAPS_INSTALLED: Spike + Fire + Poison + Signal (16 frames)\n" +
                "DungeonBuilder component: " + (added ? "ADDED" : "REUSED") + "\n" +
                "Legacy spawner hosts disabled: " + oldHostsDisabled + "\n" +
                "Each trap triggers ONLY ONCE. F6 reveals hidden traps for testing.\n\n" +
                "Ctrl+S, then Play. Look for TRAPS_SPAWNED in Console.";
            Debug.Log(message, component);
            EditorUtility.DisplayDialog("ABYSS One-Shot Traps", message, "OK");
        }
        catch (Exception error)
        {
            Debug.LogError("ALL_TRAPS_INSTALL_FAILED: " + error);
            EditorUtility.DisplayDialog("ABYSS Traps - installation failed", error.Message, "OK");
        }
    }

    [MenuItem("AbyssRPG/Traps/6 - Check All One-Shot Traps")]
    public static void Check()
    {
        DungeonBuilder builder = UnityEngine.Object.FindAnyObjectByType<DungeonBuilder>();
        AbyssSpikeTrapGrid system = builder != null ? builder.GetComponent<AbyssSpikeTrapGrid>() : null;
        MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(ComponentPath);
        string result = "Grid component: " + (system != null ? "FOUND" : "MISSING") + "\n" +
            "Script imported correctly: " + (script != null && script.GetClass() == typeof(AbyssSpikeTrapGrid) ? "YES" : "NO") + "\n";
        for (int kind = 0; kind < FrameNames.Length; kind++)
        {
            int found = 0;
            Sprite[] all = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToArray();
            for (int frame = 0; frame < 4; frame++)
                if (all.Any(sprite => sprite.name == FrameNames[kind][frame]) ||
                    AssetDatabase.LoadAssetAtPath<Sprite>(IndividualRoot + Folders[kind] + "/" + FrameNames[kind][frame] + ".png") != null)
                    found++;
            result += Folders[kind] + " art: " + found + "/4\n";
        }
        if (system != null)
        {
            SerializedObject data = new SerializedObject(system);
            for (int kind = 0; kind < Properties.Length; kind++)
            {
                SerializedProperty list = data.FindProperty(Properties[kind]);
                int assigned = 0;
                if (list != null && list.isArray)
                    for (int frame = 0; frame < list.arraySize; frame++)
                        if (list.GetArrayElementAtIndex(frame).objectReferenceValue != null) assigned++;
                result += Folders[kind] + " assigned: " + assigned + "/4\n";
            }
        }
        if (system != null)
        {
            SerializedObject data = new SerializedObject(system);
            SerializedProperty gas = data.FindProperty("poisonGasSprite");
            SerializedProperty duration = data.FindProperty("poisonCloudFullRounds");
            result += "Poison gas overlay: " + (gas != null && gas.objectReferenceValue != null ? "ASSIGNED" : "MISSING") + "\n";
            result += "Poison full-size rounds: " + (duration != null ? duration.intValue.ToString() : "MISSING") + "\n";
        }
        Debug.Log("ALL_TRAPS_CHECK:\n" + result);
        EditorUtility.DisplayDialog("ABYSS Traps Check", result, "OK");
    }

    private static Sprite[] LoadFrames(int kind)
    {
        Sprite[] sprites = new Sprite[4];
        Sprite[] sheet = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToArray();
        for (int i = 0; i < 4; i++)
        {
            string name = FrameNames[kind][i];
            sprites[i] = sheet.FirstOrDefault(sprite => sprite.name == name);
            if (sprites[i] == null)
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(IndividualRoot + Folders[kind] + "/" + name + ".png");
            if (sprites[i] == null)
                throw new InvalidOperationException("Missing trap sprite " + name +
                    ". Install ABYSS_TrapSprites_AutoSliced_Unity66.zip first.");
        }
        return sprites;
    }

    private static SerializedProperty Required(SerializedObject data, string property)
    {
        SerializedProperty result = data.FindProperty(property);
        if (result == null) throw new InvalidOperationException("Missing field '" + property +
            "' in AbyssSpikeTrapGrid. Check script versions and compilation.");
        return result;
    }
}
