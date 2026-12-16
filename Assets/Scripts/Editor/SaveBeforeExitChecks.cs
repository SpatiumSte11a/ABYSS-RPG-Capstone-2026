using System;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

public static class SaveBeforeExitChecks
{
    [MenuItem("Abyss UI/Validate Save Before Exit")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Exit Play Mode first.");
        var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
        try
        {
            var menu = root.GetComponentInChildren<PauseSettingsMenu>(true);
            var data = new SerializedObject(menu);
            var panel = (GameObject)data.FindProperty("load").FindPropertyRelative("panel").objectReferenceValue;
            ((GameObject)data.FindProperty("settings").FindPropertyRelative("panel").objectReferenceValue).SetActive(false);
            ((GameObject)data.FindProperty("exitConfirmPanel").objectReferenceValue).SetActive(false);
            panel.SetActive(true);
            int exits = 0, cancellations = 0;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var saved = typeof(PauseSettingsMenu).GetField("afterExitSave", flags);
            var cancelled = typeof(PauseSettingsMenu).GetField("cancelExitSave", flags);
            saved.SetValue(menu, (Action)(() => exits++));
            cancelled.SetValue(menu, (Action)(() => cancellations++));
            menu.ReturnToPauseMenu();
            if (exits != 0 || cancellations != 1 || saved.GetValue(menu) != null || cancelled.GetValue(menu) != null || menu.IsOpen)
                throw new Exception("Cancelling exit-save left pending navigation.");
            if (menu.OpenSaveBeforeExit(() => exits++) || exits != 0)
                throw new Exception("Uninitialized save menu allowed navigation.");
            Debug.Log("PASS: cancelling save-before-exit returns without navigating; pending callbacks cleared; unavailable save UI blocks exit.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
