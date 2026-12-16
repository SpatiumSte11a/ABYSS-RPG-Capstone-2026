using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// v3 replaces the previous v2 installer IN PLACE to avoid duplicate setup menus.
// All changes are opt-in. Exact source patches are checked before writing anything.
public static class AbyssPropV2Installer
{
    private const string PlayerFile = "Assets/Scripts/Player/PlayerController.cs";
    private const string SpawnerFile = "Assets/Scripts/Gameplay/EntitySpawner.cs";
    private const string PlacerFile = "Assets/Scripts/Gameplay/DungeonEntityPlacer.cs";
    private const string PrefabFile = "Assets/Prefabs/Player/Player.prefab";
    private const string TileFolder = "Assets/Data/PropTiles";
    private const string BackupFolder = "Temp/AbyssPropsV3Backup";

    private static readonly string[] Names =
    {
        "Box01", "Box02", "Box03", "Box04", "Box05",
        "Barrel01", "Barrel02", "Barrel03", "Barrel04",
        "Chest01", "Chest02", "Chest03"
    };

    [MenuItem("AbyssRPG/Props/1 - Install and Convert Rooms (v3.1)")]
    public static void InstallAndConvert()
    {
        if (!EditorStopped()) return;
        try
        {
            var sprites = LoadMapping();
            string sourcePlayer = Read(PlayerFile);
            string sourceSpawner = Read(SpawnerFile);
            string sourcePlacer = Read(PlacerFile);
            string player = PatchPlayer(sourcePlayer);
            string spawner = PatchSpawner(sourceSpawner);
            string placer = PatchPlacer(sourcePlacer);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFile);
            if (prefab == null || prefab.GetComponentInChildren<PlayerController>(true) == null)
                throw new InvalidOperationException("Missing Player.prefab or PlayerController: " + PrefabFile);

            int sourceChanges = 0;
            sourceChanges += WriteIfChanged(PlayerFile, sourcePlayer, player) ? 1 : 0;
            sourceChanges += WriteIfChanged(SpawnerFile, sourceSpawner, spawner) ? 1 : 0;
            sourceChanges += WriteIfChanged(PlacerFile, sourcePlacer, placer) ? 1 : 0;

            bool componentAdded = false;
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabFile);
            try
            {
                PlayerController controller = contents.GetComponentInChildren<PlayerController>(true);
                if (controller.GetComponent<PlayerPropInteractor>() == null)
                {
                    Backup(PrefabFile);
                    controller.gameObject.AddComponent<PlayerPropInteractor>();
                    PrefabUtility.SaveAsPrefabAsset(contents, PrefabFile);
                    componentAdded = true;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }

            int converted, presets, skipped;
            ConvertRoomPrefabs(sprites, out converted, out presets, out skipped);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary = $"ABYSS Props v3.1 installed: changed scripts={sourceChanges}, " +
                $"PlayerPropInteractor added={componentAdded}, converted tiles={converted}, " +
                $"RoomPreset prefabs changed={presets}, skipped occupied cells={skipped}. " +
                $"Backups: {BackupFolder}.";
            Debug.Log(summary);
            EditorUtility.DisplayDialog("ABYSS Props v3", summary +
                "\n\nAfter compilation, test DungeonTest. If converted tiles = 0, no matching boxes/chests were painted in the scanned room prefabs; paint the provided PropTiles in Props.", "OK");
        }
        catch (Exception error)
        {
            Debug.LogError("ABYSS Props v3 install stopped: " + error);
            EditorUtility.DisplayDialog("ABYSS Props v3 — installation failed",
                error.Message + "\nCheck Console. Backups (if changes were made): " + BackupFolder, "OK");
        }
    }

    [MenuItem("AbyssRPG/Props/2 - Convert Open Scene (v3.1)")]
    public static void ConvertOpenScene()
    {
        if (!EditorStopped()) return;
        try
        {
            var sprites = LoadMapping();
            int converted = 0;
            int skipped = 0;
            int grids = 0;
            foreach (Grid grid in UnityEngine.Object.FindObjectsByType<Grid>())
            {
                Tilemap[] maps = grid.GetComponentsInChildren<Tilemap>(true);
                Tilemap props = maps.FirstOrDefault(m => m.name == "Props");
                if (props == null) continue;
                grids++;
                foreach (string name in new[] { "Props", "OpaqueProps", "GroundDecor", "Decorations", "Decoration", "Overlays", "DecorationsTop", "Walls" })
                {
                    foreach (Tilemap source in maps.Where(m => m.name == name))
                        converted += ConvertMap(source, props, sprites, ref skipped);
                }
            }
            if (converted > 0)
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"ABYSS Props v3 current scene: converted={converted}, skipped={skipped}, grids with Props={grids}. Save scene if changed.");
        }
        catch (Exception error)
        {
            Debug.LogError("ABYSS Props v3 scene migration: " + error);
        }
    }

    [MenuItem("AbyssRPG/Props/3 - Check Installation (v3.1)")]
    public static void CheckInstallation()
    {
        try
        {
            LoadMapping();
            string player = Read(PlayerFile);
            string spawner = Read(SpawnerFile);
            string placer = Read(PlacerFile);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFile);
            bool input = player.Contains("private IEnumerator AttackProp(PlayerPropInteractor") &&
                player.Contains("IsChest(clickedCell)") &&
                player.Contains("DungeonCellRules.IsWalkable(targetCell, floor, walls)");
            bool enemies = spawner.Contains("DungeonCellRules.IsWalkable(cell, floor, walls)") &&
                placer.Contains("DungeonCellRules.IsWalkable(cell, dungeonBuilder.Floor, dungeonBuilder.Walls)");
            bool component = prefab != null &&
                prefab.GetComponentInChildren<PlayerPropInteractor>(true) != null;
            string message = $"12 PropTiles: OK\nPlayer input: {(input ? "OK" : "NOT INSTALLED")}\n" +
                $"Enemy collision: {(enemies ? "OK" : "NOT INSTALLED")}\n" +
                $"Player prefab: {(component ? "OK" : "NOT INSTALLED")}";
            Debug.Log("ABYSS Props v3.1 check:\n" + message);
            EditorUtility.DisplayDialog("ABYSS Props v3 — setup check", message, "OK");
        }
        catch (Exception error)
        {
            Debug.LogError("ABYSS Props v3 check failed: " + error);
        }
    }

    private static bool EditorStopped()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode) return true;
        Debug.LogError("Stop Unity Play Mode before changing scripts / room prefabs.");
        return false;
    }

    private static string Read(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Missing required source", path);
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    private static void Backup(string path)
    {
        string dest = Path.Combine(BackupFolder, path);
        if (File.Exists(dest)) return;
        string dir = Path.GetDirectoryName(dest);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.Copy(path, dest, false);
    }

    private static bool WriteIfChanged(string path, string previous, string replacement)
    {
        if (previous == replacement) return false;
        Backup(path);
        File.WriteAllText(path, replacement, new UTF8Encoding(false));
        return true;
    }

    private static string Once(string source, string before, string after, string label)
    {
        int at = source.IndexOf(before, StringComparison.Ordinal);
        if (at < 0 || source.IndexOf(before, at + before.Length, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException("Cannot locate unique code section: " + label +
                ". Project script may have diverged. No source changes have been written yet.");
        return source.Substring(0, at) + after + source.Substring(at + before.Length);
    }

    // Patch one known method instead of matching whole blocks of source text.
    // Existing game logic and custom comments remain untouched.
    private static string EditMethod(string source, string signature,
        Func<string, string> edit)
    {
        int methodStart = source.IndexOf(signature, StringComparison.Ordinal);
        if (methodStart < 0 || source.IndexOf(signature, methodStart + signature.Length,
                StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException("Cannot find method: " + signature +
                ". Nothing has been written.");

        int open = source.IndexOf('{', methodStart + signature.Length);
        if (open < 0) throw new InvalidOperationException("Method body missing: " + signature);
        int depth = 0;
        int close = -1;
        for (int i = open; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}')
            {
                depth--;
                if (depth == 0) { close = i; break; }
            }
        }
        if (close < 0) throw new InvalidOperationException("Unclosed method: " + signature);
        string method = source.Substring(methodStart, close - methodStart + 1);
        string replacement = edit(method);
        return source.Substring(0, methodStart) + replacement + source.Substring(close + 1);
    }

    private static string InsertAfter(string body, string anchor, string inserted, string label)
    {
        int index = body.IndexOf(anchor, StringComparison.Ordinal);
        if (index < 0) throw new InvalidOperationException("Cannot locate " + label +
            ". No project files were changed.");
        return body.Substring(0, index + anchor.Length) + inserted +
            body.Substring(index + anchor.Length);
    }

    private static string InsertAtMethodStart(string method, string text)
    {
        int index = method.IndexOf('{');
        return method.Substring(0, index + 1) + text + method.Substring(index + 1);
    }

    private static string PatchPlayer(string s)
    {
        // PlayerController from the repository and partially modified versions are both supported.
        // Each operation independently checks whether its patch is already present.
        s = EditMethod(s, "public List<Vector3Int> GetMovementPreview(", method =>
        {
            if (method.Contains("DungeonCellRules.IsWalkable(target, floor, walls)")) return method;
            return InsertAtMethodStart(method,
                "\n        if (!DungeonCellRules.IsWalkable(target, floor, walls))\n" +
                "            return new List<Vector3Int>();\n");
        });

        s = EditMethod(s, "private void SetMousePath(", method =>
        {
            if (!method.Contains("IsChest(clickedCell)"))
            {
                method = InsertAfter(method, "Vector3Int clickedCell = GetMouseCell();",
                    @"

        PlayerPropInteractor props = GetComponent<PlayerPropInteractor>();
        if (props != null && props.IsChest(clickedCell))
        {
            CancelAutoMovement();
            if (!CombatSystem.IsInAttackRange(currentCell, clickedCell, 1))
                Abyss.UI.AbyssHUD.Notify(""Get next to the chest to open it."");
            else if (props.Open(clickedCell))
                TurnManager.Instance.EndPlayerTurn();
            return;
        }", "chest click position");
            }
            if (!method.Contains("DungeonCellRules.IsWalkable(clickedCell, floor, walls)"))
            {
                // Insert this before path computation so an invalid cell cannot queue movement.
                string line = "List<Vector3Int> path = GetMovementPreview(clickedCell);";
                int at = method.IndexOf(line, StringComparison.Ordinal);
                if (at < 0) throw new InvalidOperationException("Cannot locate path preview; no files changed.");
                method = method.Substring(0, at) +
                    "if (!DungeonCellRules.IsWalkable(clickedCell, floor, walls)) return;\n\n        " +
                    method.Substring(at);
            }
            return method;
        });

        s = EditMethod(s, "private void HandleAttackInput(", method =>
        {
            if (method.Contains("IsBreakable(targetCell)")) return method;
            return InsertAfter(method, "Vector3Int targetCell = GetMouseCell();",
                @"

        PlayerPropInteractor props = GetComponent<PlayerPropInteractor>();
        if (props != null && props.IsBreakable(targetCell))
        {
            if (!CanBasicAttackCell(targetCell)) return;
            CancelAutoMovement();
            StartCoroutine(AttackProp(props, targetCell, targetCell - currentCell));
            return;
        }", "right-click target position");
        });

        if (!s.Contains("private IEnumerator AttackProp(PlayerPropInteractor"))
        {
            // Insert new action before the existing enemy attack method.
            string anchor = "    private IEnumerator AttackEnemy(";
            int index = s.IndexOf(anchor, StringComparison.Ordinal);
            string action = @"    private IEnumerator AttackProp(PlayerPropInteractor props, Vector3Int cell, Vector3Int direction)
    {
        isActing = true;
        if (unitFacing != null) unitFacing.FaceDirection(direction);
        if (attackEffects != null)
            attackEffects.PlayBasicWeaponAttack(BasicAttackWeaponFamily, direction);
        if (UsesMagicWeapon && attackEffects != null && grid != null)
            yield return attackEffects.PlayMagicAttack(grid.GetCellCenterWorld(cell));
        else
            yield return new WaitForSeconds(attackImpactDelay);
        if (props != null) props.Hit(cell);
        yield return new WaitForSeconds(attackRecoveryDelay);
        isActing = false;
        if (TurnManager.Instance != null) TurnManager.Instance.EndPlayerTurn();
    }

";
            s = s.Substring(0, index) + action + s.Substring(index);
        }

        s = EditMethod(s, "private void MoveToCell(", method =>
        {
            if (method.Contains("DungeonCellRules.IsWalkable(targetCell, floor, walls)")) return method;
            return InsertAtMethodStart(method,
                "\n        if (!DungeonCellRules.IsWalkable(targetCell, floor, walls)) return;\n");
        });

        s = EditMethod(s, "private void FollowCurrentPath(", method =>
        {
            if (method.Contains("DungeonCellRules.IsWalkable(nextCell, floor, walls)")) return method;
            return InsertAfter(method, "Vector3Int nextCell = currentPath.Peek();",
                @"

        if (!DungeonCellRules.IsWalkable(nextCell, floor, walls))
        {
            currentPath.Clear();
            isFollowingMousePath = false;
            return;
        }", "queued movement");
        });

        return s;
    }

    private static string PatchSpawner(string s)
    {
        return EditMethod(s, "public EnemyController SpawnEnemy(", method =>
        {
            if (method.Contains("DungeonCellRules.IsWalkable(cell, floor, walls)")) return method;
            return InsertAtMethodStart(method,
                "\n        if (!DungeonCellRules.IsWalkable(cell, floor, walls)) return null;\n");
        });
    }

    private static string PatchPlacer(string s)
    {
        return EditMethod(s, "private bool IsWalkable(Vector3Int cell)", method =>
        {
            if (method.Contains("DungeonCellRules.IsWalkable(cell, dungeonBuilder.Floor, dungeonBuilder.Walls)"))
                return method;
            int open = method.IndexOf('{');
            return method.Substring(0, open + 1) +
                "\n        return DungeonCellRules.IsWalkable(cell, dungeonBuilder.Floor, dungeonBuilder.Walls);\n    }";
        });
    }

    private static Dictionary<Sprite, PropTile> LoadMapping()
    {
        var dict = new Dictionary<Sprite, PropTile>();
        foreach (string name in Names)
        {
            PropTile tile = AssetDatabase.LoadAssetAtPath<PropTile>($"{TileFolder}/{name}_PropTile.asset");
            if (tile == null || tile.sprite == null)
                throw new InvalidOperationException("Missing PropTile/sprite: " + name);
            if (dict.ContainsKey(tile.sprite))
                throw new InvalidOperationException("The same sprite is assigned to more than one PropTile: " + name);
            dict.Add(tile.sprite, tile);
            if (tile.interaction == PropInteractionKind.None)
                throw new InvalidOperationException("PropTile interaction unset: " + name);
            if (name.StartsWith("Box") && (tile.additionalFootprintCells == null ||
                !tile.additionalFootprintCells.Contains(Vector2Int.up)))
                throw new InvalidOperationException("Box must occupy two vertical grid cells: " + name);
        }
        PropTile left = AssetDatabase.LoadAssetAtPath<PropTile>(TileFolder + "/Box02_PropTile.asset");
        PropTile right = AssetDatabase.LoadAssetAtPath<PropTile>(TileFolder + "/Box03_PropTile.asset");
        if (left.groupPart != PropGroupPart.HorizontalLeft ||
            right.groupPart != PropGroupPart.HorizontalRight)
            throw new InvalidOperationException("Box02+Box03 must form the wide 2x2 box.");
        return dict;
    }

    private static bool HasMatch(RoomPreset preset, Dictionary<Sprite, PropTile> dict)
    {
        foreach (Tilemap source in new[] { preset.props, preset.opaqueProps, preset.groundDecor, preset.overlays, preset.walls })
        {
            if (source == null) continue;
            foreach (Vector3Int cell in source.cellBounds.allPositionsWithin)
            {
                Sprite sprite = source.GetSprite(cell);
                if (sprite != null && dict.ContainsKey(sprite)) return true;
            }
        }
        return false;
    }

    private static void ConvertRoomPrefabs(Dictionary<Sprite, PropTile> dict,
        out int converted, out int presets, out int skipped)
    {
        converted = 0;
        presets = 0;
        skipped = 0;
        string[] folders = { "Assets/Prefabs/Dungeon/RoomPrefabs", "Assets/GeneratedRoomShells" };
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", folders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                RoomPreset preset = root.GetComponentInChildren<RoomPreset>(true);
                if (preset == null || !HasMatch(preset, dict)) continue;

                Tilemap dest = preset.props;
                if (dest == null)
                {
                    GameObject go = new GameObject("Props");
                    go.transform.SetParent(preset.transform, false);
                    dest = go.AddComponent<Tilemap>();
                    go.AddComponent<TilemapRenderer>();
                    preset.props = dest;
                }
                int changed = 0;
                changed += ConvertMap(dest, dest, dict, ref skipped);
                changed += ConvertMap(preset.opaqueProps, dest, dict, ref skipped);
                changed += ConvertMap(preset.groundDecor, dest, dict, ref skipped);
                changed += ConvertMap(preset.overlays, dest, dict, ref skipped);
                changed += ConvertMap(preset.walls, dest, dict, ref skipped);
                if (changed == 0) continue;

                Backup(path);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                converted += changed;
                presets++;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    private static int ConvertMap(Tilemap source, Tilemap props,
        Dictionary<Sprite, PropTile> dict, ref int skipped)
    {
        if (source == null || props == null) return 0;
        int converted = 0;
        foreach (Vector3Int cell in source.cellBounds.allPositionsWithin)
        {
            TileBase oldTile = source.GetTile(cell);
            if (oldTile == null || oldTile is PropTile) continue;
            Sprite sprite = source.GetSprite(cell);
            if (sprite == null || !dict.TryGetValue(sprite, out PropTile replacement)) continue;
            if (source != props && props.HasTile(cell)) { skipped++; continue; }

            Color color = source.GetColor(cell);
            Matrix4x4 transform = source.GetTransformMatrix(cell);
            source.SetTile(cell, null);
            props.SetTile(cell, replacement);
            props.SetTileFlags(cell, TileFlags.None);
            props.SetColor(cell, color);
            props.SetTransformMatrix(cell, transform);
            converted++;
        }
        return converted;
    }
}
