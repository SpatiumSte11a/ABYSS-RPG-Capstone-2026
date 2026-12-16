using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Apply once to the current EndingSequence source, preserving all other ending logic.
public static class AbyssEndingStayScreenFix
{
    private const string SourcePath = "Assets/Scripts/UI/EndingSequence.cs";
    private const string MenuPath = "AbyssRPG/Tools/Fix Ending Stay in Village Screen";

    private const string OldButton =
        "Button keep = NewButton(bar, \"Stay in the village\", -140f, Continue);";
    private const string NewButton =
        "Button keep = NewButton(bar, \"Stay in the village\", -140f, () => Continue(screen));";

    private const string OldContinue =
        "        private void Continue()\n" +
        "        {\n" +
        "            if (exiting || staying) return;\n" +
        "            staying = true;\n" +
        "            StartCoroutine(StayInVillage());\n" +
        "        }";

    private const string NewContinue =
        "        private void Continue(RectTransform playLogScreen)\n" +
        "        {\n" +
        "            if (exiting || staying || playLogScreen == null) return;\n" +
        "            staying = true;\n" +
        "            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);\n" +
        "            // Hide the previous screen and its buttons before showing the character response.\n" +
        "            // Keep it alive until Finish so any in-flight button animation can end safely.\n" +
        "            playLogScreen.gameObject.SetActive(false);\n" +
        "            StartCoroutine(StayInVillage());\n" +
        "        }";

    [MenuItem(MenuPath)]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            Debug.LogError("[Ending Stay Screen] Exit Play Mode and wait for compilation to finish.");
            return;
        }

        try
        {
            if (!File.Exists(SourcePath))
                throw new FileNotFoundException("EndingSequence source not found", SourcePath);

            byte[] originalBytes = File.ReadAllBytes(SourcePath);
            bool hadBom = originalBytes.Length >= 3 && originalBytes[0] == 0xEF &&
                originalBytes[1] == 0xBB && originalBytes[2] == 0xBF;
            string original = File.ReadAllText(SourcePath);
            string lineEnding = original.Contains("\r\n") ? "\r\n" : "\n";
            string source = original.Replace("\r\n", "\n");

            if (Count(source, NewButton) == 1 && Count(source, NewContinue) == 1 &&
                Count(source, OldButton) == 0 && Count(source, OldContinue) == 0)
            {
                Debug.Log("[Ending Stay Screen] PASS: already applied. No files changed.");
                return;
            }

            if (Count(source, OldButton) != 1 || Count(source, OldContinue) != 1 ||
                Count(source, NewButton) != 0 || Count(source, NewContinue) != 0)
                throw new InvalidOperationException("Unexpected EndingSequence version. No files changed. Check the current source before applying.");

            string patched = source.Replace(OldButton, NewButton).Replace(OldContinue, NewContinue);
            if (Count(patched, NewButton) != 1 || Count(patched, NewContinue) != 1 ||
                Count(patched, OldButton) != 0 || Count(patched, OldContinue) != 0 ||
                patched.Replace(NewButton, OldButton).Replace(NewContinue, OldContinue) != source)
                throw new InvalidOperationException("Patch verification failed. No files changed.");

            string backupDir = Path.Combine("Library", "AbyssEndingStayScreenBackups");
            Directory.CreateDirectory(backupDir);
            string backupPath = Path.Combine(backupDir,
                "EndingSequence_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".cs.backup");
            File.WriteAllBytes(backupPath, originalBytes);

            try
            {
                File.WriteAllText(SourcePath, patched.Replace("\n", lineEnding), new UTF8Encoding(hadBom));
                if (File.ReadAllText(SourcePath).Replace("\r\n", "\n") != patched)
                    throw new IOException("Written source verification failed.");
            }
            catch
            {
                File.WriteAllBytes(SourcePath, originalBytes);
                throw;
            }

            Debug.Log("=== ABYSS ENDING STAY SCREEN FIX PASS ===\n" +
                "Changed only EndingSequence.cs: hide Play Log before Stay in the Village response.\n" +
                "All four characters share the fix. Credits, stats, texts and save flow preserved.\n" +
                "Backup: " + backupPath + "\n" +
                "Source verification only. After Unity recompiles, verify the ending in Play Mode.");
            AssetDatabase.ImportAsset(SourcePath, ImportAssetOptions.ForceUpdate);
        }
        catch (Exception e)
        {
            Debug.LogError("[Ending Stay Screen] FAILED: " + e.Message);
        }
    }

    private static int Count(string source, string value)
    {
        int count = 0;
        int pos = 0;
        while ((pos = source.IndexOf(value, pos, StringComparison.Ordinal)) >= 0)
        {
            count++;
            pos += value.Length;
        }
        return count;
    }
}
