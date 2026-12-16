// ABYSS RPG - one-time art import and effect asset generation.
// Tested target API: Unity 6 / 6000.6, 2D Sprite Editor Data Provider.
// Recommended location: Assets/Editor/ABYSS_Interactions_OneClick_Setup.cs.
// Uses #if UNITY_EDITOR so it can also live temporarily under Assets/Art/AbyssDungeon/Interactions.
// Menu: Tools > ABYSS RPG > Interactions > Build Icons + Effects (One Click)
// This is an EDITOR-ONLY utility. Delete this .cs after a successful run;
// generated .anim/.controller/.prefab and imported sprites stay in your project.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class ABYSS_Interactions_OneClick_Setup
{
    private const string Root = "Assets/Art/AbyssDungeon/Interactions";
    private const string SkillsSource = Root + "/Skills_Icons(32x32)";
    private const string StatusIconsSource = Root + "/Buff_Debuff_Icons(32x32)";
    private const string StatusAnimationsSource = Root + "/Buffs_Debuffs_Animations(32x32)";
    private const string InteractionsSource = Root + "/Interaction_Animations";

    private const string SkillIconsDestination = "Assets/Art/AbyssDungeon/UI/Icons/Skills";
    private const string StatusIconsDestination = "Assets/Art/AbyssDungeon/UI/Icons/StatusEffects";
    private const string AnimationsDestination = "Assets/Animations/Effects";
    private const string PrefabsDestination = "Assets/Prefabs/Effects";
    private const string ExistingSwordPrefab = "Assets/Prefabs/Effects/SwordAttackEffect.prefab";

    private const int FramesPerSecond = 12;
    private const bool IgnoreFullyTransparentCells = true;
    private const string Prefix = "[ABYSS Interactions] ";

    private sealed class Result
    {
        public int sourcePngCount;
        public int importCorrected;
        public int importAlreadyCorrect;
        public int spritesCount;
        public int movedIcons;
        public int clipsCreated;
        public int clipsExisting;
        public int controllersCreated;
        public int prefabsCreated;
        public int skippedExistingPrefabs;
        public int errors;
        public int invalidSheets;
        public int sourceHpCopied;
        public readonly List<string> details = new List<string>();

        public void Warn(string message)
        {
            details.Add("WARNING: " + message);
            Debug.LogWarning(Prefix + message);
        }

        public void Error(string message, Exception exception = null)
        {
            errors++;
            details.Add("ERROR: " + message);
            Debug.LogError(Prefix + message + (exception == null ? "" : "\n" + exception));
        }
    }

    private sealed class Sheet
    {
        public string path;
        public Sprite[] frames;
    }

    // A separate menu command allows inspection before writing files.
    [MenuItem("Tools/ABYSS RPG/Interactions/Check Sources (No Changes)")]
    public static void CheckSources()
    {
        int skills = FindPngs(SkillsSource).Length + FindPngs(SkillIconsDestination).Length;
        int statusIcons = FindPngs(StatusIconsSource).Length + FindPngs(StatusIconsDestination).Length;
        int statuses = FindPngs(StatusAnimationsSource).Length;
        int interaction = FindPngs(InteractionsSource).Length;
        string message =
            "Detected PNG files:\n" +
            "Skill icons: " + skills + "\n" +
            "Status icons: " + statusIcons + "\n" +
            "Buff/Debuff animations: " + statuses + "\n" +
            "Interaction animations: " + interaction + " (Sword is excluded)\n\n" +
            "Only the known ABYSS Interactions folders are processed.\n" +
            "No assets were changed.";
        Debug.Log(Prefix + message);
        EditorUtility.DisplayDialog("ABYSS RPG - Source Check", message, "OK");
    }

    [MenuItem("Tools/ABYSS RPG/Interactions/Build Icons + Effects (One Click)")]
    public static void BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(Root))
        {
            EditorUtility.DisplayDialog("ABYSS RPG - Missing Source",
                "Missing: " + Root + "\nPull your latest Git commit first.", "OK");
            return;
        }

        bool yes = EditorUtility.DisplayDialog(
            "ABYSS RPG - Generate Interactions",
            "This will:\n" +
            "- Correct the slicing and Point/None import settings\n" +
            "- Move SKILL/STATUS ICON PNGs into UI/Icons (GUIDs are preserved)\n" +
            "- Create one-shot .anim + Animator Controller + effect Prefab\n" +
            "- Separate Buffs, Debuffs and Interaction effects\n\n" +
            "Existing SwordAttackEffect and pre-existing generated clips/prefabs are NOT overwritten.\n" +
            "Save your Unity scene and commit/backup before continuing.",
            "Build", "Cancel");
        if (!yes) return;

        var result = new Result();
        try
        {
            EnsureFolder(SkillIconsDestination);
            EnsureFolder(StatusIconsDestination);
            EnsureFolder(AnimationsDestination + "/Buffs");
            EnsureFolder(AnimationsDestination + "/Debuffs");
            EnsureFolder(AnimationsDestination + "/Interactions");
            EnsureFolder(PrefabsDestination + "/Buffs");
            EnsureFolder(PrefabsDestination + "/Debuffs");
            EnsureFolder(PrefabsDestination + "/Interactions");

            // Additional latest-source HP icon, if present at the repo root.
            CopyOptionalHpIcon(result);

            // GUI / HUD sprites: 32x32 single icons or atlases.
            ProcessIcons(SkillsSource, SkillIconsDestination, result);
            ProcessIcons(StatusIconsSource, StatusIconsDestination, result);

            // Animated status effects. Stat increases are buffs; decreases + ailments are debuffs.
            foreach (string path in FindPngs(StatusAnimationsSource))
            {
                try
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    string category = name.EndsWith("_Up", StringComparison.OrdinalIgnoreCase)
                        ? "Buffs" : "Debuffs";
                    Sheet sheet = ImportSheet(path, 32, 32, 32, result);
                    if (sheet == null) continue;
                    MakeEffect(name, category, sheet.frames, result);
                }
                catch (Exception ex) { result.Error("Failed status animation: " + path, ex); }
            }

            // 64x96 and 64x64 effects are sized per filename, Pulse is 32x32.
            // SwordAttack has an existing gameplay prefab/clip/controller: leave it alone.
            foreach (string path in FindPngs(InteractionsSource))
            {
                try
                {
                    string fileName = Path.GetFileNameWithoutExtension(path);
                    if (fileName.StartsWith("Sword(", StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.Log(Prefix + "Keeping existing SwordAttackEffect: " + path);
                        continue;
                    }

                    int cellW, cellH;
                    if (!TryGetInteractionCellSize(fileName, out cellW, out cellH))
                    {
                        result.Warn("Unknown effect cell dimensions; skipped: " + path);
                        result.invalidSheets++;
                        continue;
                    }
                    string name = NormalizeInteractionName(fileName);
                    Sheet sheet = ImportSheet(path, cellW, cellH, 32, result);
                    if (sheet == null) continue;
                    MakeEffect(name, "Interactions", sheet.frames, result);
                }
                catch (Exception ex) { result.Error("Failed interaction animation: " + path, ex); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        catch (Exception ex) { result.Error("Unexpected failure", ex); }
        finally { EditorUtility.ClearProgressBar(); }

        string report =
            "PNG processed: " + result.sourcePngCount + "\n" +
            "Import fixed / already OK: " + result.importCorrected + " / " + result.importAlreadyCorrect + "\n" +
            "Individual sprites: " + result.spritesCount + "\n" +
            "Icons moved to UI: " + result.movedIcons + "\n" +
            "Optional HP icon imported: " + result.sourceHpCopied + "\n" +
            "Clips created / existing: " + result.clipsCreated + " / " + result.clipsExisting + "\n" +
            "Animator Controllers created: " + result.controllersCreated + "\n" +
            "Prefabs created / existing: " + result.prefabsCreated + " / " + result.skippedExistingPrefabs + "\n" +
            "Invalid sheets: " + result.invalidSheets + "\n" +
            "Errors: " + result.errors + "\n\n" +
            "Outputs: Assets/Animations/Effects/ and Assets/Prefabs/Effects/\n" +
            "Sprites: Assets/Art/AbyssDungeon/UI/Icons/";
        Debug.Log(Prefix + "RUN REPORT\n" + report + "\n" + string.Join("\n", result.details.ToArray()));
        EditorUtility.DisplayDialog("ABYSS RPG - Interactions Setup",
            report + (result.errors > 0 ? "\nSee Console for error details." : "\nCompleted. Inspect the generated assets in Unity."), "OK");
    }

    private static void CopyOptionalHpIcon(Result result)
    {
        const string input = "UPDATA ASSET/Interactions/Png/Buff_Debuff_Icons(32x32)/HP.png";
        string dest = StatusIconsSource + "/HP.png";
        string final = StatusIconsDestination + "/HP.png";
        if (File.Exists(FullPath(dest)) || File.Exists(FullPath(final))) return;
        string raw = FullPath(input);
        if (!File.Exists(raw))
        {
            result.Warn("Optional source HP.png not present outside Assets; other icons will still be processed.");
            return;
        }
        EnsureFolder(StatusIconsSource);
        File.Copy(raw, FullPath(dest));
        AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceUpdate);
        result.sourceHpCopied++;
        Debug.Log(Prefix + "Copied optional status icon: " + dest);
    }

    private static void ProcessIcons(string sourceFolder, string destinationFolder, Result result)
    {
        // Include the destination as well, so the command can be run twice safely.
        var pngs = FindPngs(sourceFolder).Concat(FindPngs(destinationFolder))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p).ToArray();
        foreach (string originalPath in pngs)
        {
            try
            {
                Sheet sheet = ImportSheet(originalPath, 32, 32, 100, result);
                if (sheet == null) continue;
                if (!originalPath.StartsWith(sourceFolder + "/", StringComparison.OrdinalIgnoreCase))
                    continue;
                string destination = destinationFolder + "/" + Path.GetFileName(originalPath);
                if (AssetDatabase.LoadMainAssetAtPath(destination) != null)
                {
                    result.Warn("Icon destination already exists; original was NOT moved: " + destination);
                    continue;
                }
                string error = AssetDatabase.MoveAsset(originalPath, destination);
                if (!string.IsNullOrEmpty(error))
                    result.Error("Cannot move icon " + originalPath + ": " + error);
                else
                {
                    result.movedIcons++;
                    Debug.Log(Prefix + "Icon moved (same .meta/GUID): " + destination);
                }
            }
            catch (Exception ex) { result.Error("Failed icon: " + originalPath, ex); }
        }
    }

    private static Sheet ImportSheet(string path, int cellW, int cellH, int ppu, Result result)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            result.Error("No TextureImporter: " + path);
            return null;
        }
        Texture2D pixels = null;
        try
        {
            byte[] bytes = File.ReadAllBytes(FullPath(path));
            pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(pixels, bytes, false))
            {
                result.Error("Could not decode PNG: " + path);
                return null;
            }
            int width = pixels.width, height = pixels.height;
            if (width == 0 || height == 0 || width % cellW != 0 || height % cellH != 0)
            {
                result.invalidSheets++;
                result.Warn("Wrong PNG dimensions: " + path + " = " + width + "x" + height +
                    ", expected whole " + cellW + "x" + cellH + " cells. No changes made.");
                return null;
            }

            int columns = width / cellW, rows = height / cellH;
            var active = new List<Rect>();
            Color32[] colors = pixels.GetPixels32();
            for (int row = rows - 1; row >= 0; row--)
            {
                for (int col = 0; col < columns; col++)
                {
                    Rect rect = new Rect(col * cellW, row * cellH, cellW, cellH);
                    if (!IgnoreFullyTransparentCells || HasVisiblePixels(colors, width,
                            col * cellW, row * cellH, cellW, cellH))
                        active.Add(rect);
                }
            }
            if (active.Count == 0)
            {
                result.invalidSheets++;
                result.Warn("No visible cells: " + path);
                return null;
            }
            if (active.Count > 2048)
            {
                result.invalidSheets++;
                result.Warn("Too many cells: " + path + " = " + active.Count);
                return null;
            }

            SpriteImportMode targetMode = columns * rows == 1
                ? SpriteImportMode.Single : SpriteImportMode.Multiple;
            bool settingsCorrect = importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == targetMode &&
                Mathf.Approximately(importer.spritePixelsPerUnit, ppu) &&
                importer.filterMode == FilterMode.Point &&
                !importer.mipmapEnabled &&
                importer.textureCompression == TextureImporterCompression.Uncompressed;

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var oldRects = new SpriteRect[0];
            if (importer.spriteImportMode == SpriteImportMode.Multiple)
            {
                var oldProvider = factories.GetSpriteEditorDataProviderFromObject(importer);
                if (oldProvider != null)
                {
                    oldProvider.InitSpriteEditorDataProvider();
                    oldRects = oldProvider.GetSpriteRects() ?? new SpriteRect[0];
                }
            }
            bool gridCorrect = targetMode == SpriteImportMode.Single || SameGrid(oldRects, active);
            bool needsChange = !settingsCorrect || !gridCorrect;

            result.sourcePngCount++;
            if (needsChange)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = targetMode;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                if (importer.maxTextureSize < Mathf.Max(width, height))
                    importer.maxTextureSize = Mathf.NextPowerOfTwo(Mathf.Max(width, height));
                importer.SaveAndReimport();

                if (targetMode == SpriteImportMode.Multiple && !gridCorrect)
                {
                    importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                    if (provider == null)
                    {
                        result.Error("Missing Sprite Editor Data Provider: " + path);
                        return null;
                    }
                    provider.InitSpriteEditorDataProvider();
                    List<SpriteRect> created = BuildSpriteRects(path, active, oldRects);
                    provider.SetSpriteRects(created.ToArray());
                    var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                    if (names == null)
                    {
                        result.Error("Missing SpriteNameFileIdDataProvider: " + path);
                        return null;
                    }
                    names.SetNameFileIdPairs(created.Select(rect =>
                        new SpriteNameFileIdPair(rect.name, rect.spriteID)).ToList());
                    provider.Apply();
                    importer.SaveAndReimport();
                }
                result.importCorrected++;
            }
            else result.importAlreadyCorrect++;

            // Query new imported sprites AFTER reimport. Sort by sheet coordinates, never by name.
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.y)
                .ThenBy(sprite => sprite.rect.x)
                .ToArray();
            if (frames.Length != active.Count)
            {
                result.Error("Sprite count mismatch after import: " + path +
                    ". Expected " + active.Count + ", found " + frames.Length);
                return null;
            }
            result.spritesCount += frames.Length;
            Debug.Log(Prefix + "OK " + path + " => " + frames.Length + " sprites, " +
                cellW + "x" + cellH + ", PPU " + ppu +
                (needsChange ? " (reimported)" : " (unchanged)"));
            return new Sheet { path = path, frames = frames };
        }
        catch (Exception exception)
        {
            result.Error("Cannot slice " + path, exception);
            return null;
        }
        finally { if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels); }
    }

    private static List<SpriteRect> BuildSpriteRects(string path, List<Rect> wanted, SpriteRect[] old)
    {
        var result = new List<SpriteRect>(wanted.Count);
        var used = new HashSet<GUID>();
        string stem = Path.GetFileNameWithoutExtension(path);
        for (int i = 0; i < wanted.Count; i++)
        {
            Rect cell = wanted[i];
            SpriteRect matching = old.FirstOrDefault(existing =>
                existing != null && !used.Contains(existing.spriteID) && SameRect(existing.rect, cell));
            if (matching == null)
            {
                matching = old.FirstOrDefault(existing => existing != null &&
                    !used.Contains(existing.spriteID) && cell.Contains(existing.rect.center));
            }
            GUID id = matching == null ? GUID.Generate() : matching.spriteID;
            used.Add(id);
            string name = matching != null && !string.IsNullOrWhiteSpace(matching.name)
                ? matching.name : stem + "_" + i.ToString("D3");
            result.Add(new SpriteRect
            {
                name = name,
                spriteID = id,
                rect = cell,
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f)
            });
        }
        // Names must be unique to register FileIDs reliably.
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < result.Count; i++)
        {
            if (names.Add(result[i].name)) continue;
            result[i].name = stem + "_" + i.ToString("D3");
            names.Add(result[i].name);
        }
        return result;
    }

    private static bool SameGrid(SpriteRect[] old, List<Rect> wanted)
    {
        if (old == null || old.Length != wanted.Count) return false;
        var remaining = new List<Rect>(wanted);
        foreach (SpriteRect sprite in old)
        {
            if (sprite == null) return false;
            int index = remaining.FindIndex(rect => SameRect(rect, sprite.rect));
            if (index < 0) return false;
            remaining.RemoveAt(index);
        }
        return remaining.Count == 0;
    }

    private static bool SameRect(Rect a, Rect b)
    {
        return Mathf.Abs(a.x - b.x) < 0.01f && Mathf.Abs(a.y - b.y) < 0.01f &&
               Mathf.Abs(a.width - b.width) < 0.01f && Mathf.Abs(a.height - b.height) < 0.01f;
    }

    private static bool HasVisiblePixels(Color32[] pixels, int sheetWidth,
        int x, int y, int width, int height)
    {
        for (int row = y; row < y + height; row++)
        {
            int first = row * sheetWidth + x;
            for (int col = 0; col < width; col++)
                if (pixels[first + col].a != 0) return true;
        }
        return false;
    }

    private static void MakeEffect(string name, string category, Sprite[] frames, Result result)
    {
        if (frames == null || frames.Length == 0) return;
        string animDir = AnimationsDestination + "/" + category;
        string prefabDir = PrefabsDestination + "/" + category;
        string clipPath = animDir + "/" + name + ".anim";
        string controllerPath = animDir + "/" + name + ".controller";
        string prefabPath = prefabDir + "/" + name + "Effect.prefab";

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip == null)
        {
            clip = new AnimationClip { frameRate = FramesPerSecond, wrapMode = WrapMode.Once };
            var keys = new List<ObjectReferenceKeyframe>(frames.Length + 1);
            for (int i = 0; i < frames.Length; i++)
                keys.Add(new ObjectReferenceKeyframe {
                    time = i / (float)FramesPerSecond, value = frames[i]
                });
            // Hold the final image for one complete frame; AttackEffect uses clip.length.
            keys.Add(new ObjectReferenceKeyframe {
                time = frames.Length / (float)FramesPerSecond,
                value = frames[frames.Length - 1]
            });
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(
                "", typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());
            AssetDatabase.CreateAsset(clip, clipPath);
            result.clipsCreated++;
        }
        else result.clipsExisting++;

        RuntimeAnimatorController runtimeController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
        if (runtimeController == null)
        {
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.AddState(name);
            state.motion = clip;
            stateMachine.defaultState = state;
            EditorUtility.SetDirty(controller);
            runtimeController = controller;
            result.controllersCreated++;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
        {
            result.skippedExistingPrefabs++;
            return;
        }

        GameObject obj = new GameObject(name + "Effect");
        try
        {
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            // Copy the visual sorting settings from the existing working SwordAttack effect.
            GameObject sword = AssetDatabase.LoadAssetAtPath<GameObject>(ExistingSwordPrefab);
            if (sword != null)
            {
                var swordRenderer = sword.GetComponent<SpriteRenderer>();
                if (swordRenderer != null)
                {
                    renderer.sortingLayerID = swordRenderer.sortingLayerID;
                    renderer.sortingOrder = swordRenderer.sortingOrder;
                    renderer.sharedMaterial = swordRenderer.sharedMaterial;
                }
            }
            Animator animator = obj.AddComponent<Animator>();
            animator.runtimeAnimatorController = runtimeController;
            animator.applyRootMotion = false;
            obj.AddComponent<AttackEffect>(); // Existing script: destroy after clip has played.
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obj, prefabPath);
            if (prefab == null)
            {
                result.Error("Unity did not save prefab: " + prefabPath);
                return;
            }
            result.prefabsCreated++;
            Debug.Log(Prefix + "Created " + prefabPath + " (" + frames.Length + " frames)");
        }
        finally { UnityEngine.Object.DestroyImmediate(obj); }
    }

    private static bool TryGetInteractionCellSize(string filename, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (filename.IndexOf("(64x96)", StringComparison.OrdinalIgnoreCase) >= 0)
        { width = 64; height = 96; return true; }
        if (filename.IndexOf("(64x64)", StringComparison.OrdinalIgnoreCase) >= 0)
        { width = 64; height = 64; return true; }
        if (filename.IndexOf("(32x32)", StringComparison.OrdinalIgnoreCase) >= 0)
        { width = 32; height = 32; return true; }
        return false;
    }

    private static string NormalizeInteractionName(string filename)
    {
        int openParen = filename.IndexOf('(');
        return (openParen < 0 ? filename : filename.Substring(0, openParen)).Trim();
    }

    private static string[] FindPngs(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return new string[0];
        return AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase) &&
                path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string FullPath(string projectRelative)
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(project, projectRelative.Replace('/', Path.DirectorySeparatorChar));
    }

    private static void EnsureFolder(string path)
    {
        string[] segments = path.Split('/');
        if (segments.Length == 0 || segments[0] != "Assets")
            throw new ArgumentException("Unity asset path must begin with Assets: " + path);
        string parent = "Assets";
        for (int i = 1; i < segments.Length; i++)
        {
            string folder = parent + "/" + segments[i];
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parent, segments[i]);
            parent = folder;
        }
    }
}
#endif
