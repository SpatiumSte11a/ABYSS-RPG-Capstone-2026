using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// ABYSS Prop Audit v2 - READ ONLY.
// No SetTile, prefab saves, asset edits, scene saves, or gameplay hit simulation.
// Compatible with the existing PropTile / PropGroupPart / RoomPreset runtime APIs.
public static class ABYSSPropAuditReadOnly
{
    private const string ScenePath = "Assets/Scenes/DungeonTest.unity";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const string PropFolder = "Assets/Data/PropTiles";

    // Keep in sync with PlayerPropInteractor.Layers.
    private static readonly HashSet<string> RuntimeLayerNames =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "Props", "OpaqueProps", "Walls", "GroundDecor", "Decoration",
            "Decorations", "Overlays", "DecorationsTop"
        };

    private sealed class Totals
    {
        public int Prefabs;
        public int Rooms;
        public int Breakables;
        public int Chests;
        public int StaticProps;
        public int PlainProps;
        public int Errors;
        public int Warnings;
        public int GroupReviews;
        public int OverlayCandidates;
        public int OverlayInteractive;
    }

    private sealed class Audit
    {
        public readonly StringBuilder Lines = new StringBuilder(160000);
        public readonly Totals Total = new Totals();
        public readonly Dictionary<Sprite, PropTile> KnownInteractiveSprites =
            new Dictionary<Sprite, PropTile>();

        // Do not repeat the same visual top several times for adjacent anchors.
        public readonly HashSet<string> SeenOverlayCells =
            new HashSet<string>(StringComparer.Ordinal);

        public void Note(string level, string path, string layer, Vector3Int? cell, string message)
        {
            if (level == "ERROR") Total.Errors++;
            if (level == "WARN") Total.Warnings++;
            string location = cell.HasValue ? " cell=" + cell.Value : "";
            Lines.AppendLine(level + " | " + path + " | " + layer + location + " | " + message);
        }

        public void GroupReview(string source, string layer, Vector3Int anchor,
            PropTile part, Vector3Int otherCell, PropTile other, PropGroupPart expected)
        {
            Total.GroupReviews++;
            string actual = other == null ? "no PropTile" :
                other.name + " (interaction=" + other.interaction +
                ", groupPart=" + other.groupPart + ")";
            Lines.AppendLine("GROUP REVIEW | " + source + " | " + layer +
                " cell=" + anchor + " | " + part.name +
                " has groupPart=" + part.groupPart +
                "; matching cell=" + otherCell +
                " must have groupPart=" + expected + "; found: " + actual +
                ". Runtime treats an unmatched piece as independently breakable." +
                " No separate left/right sprite is required; groupPart is asset metadata.");
        }
    }

    [MenuItem("Tools/ABYSS RPG/Audit/Props - ALL Room Presets + DungeonTest (READ ONLY)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ABYSS Prop Audit", "Exit Play Mode first.", "OK");
            return;
        }

        Audit audit = new Audit();
        audit.Lines.AppendLine("ABYSS RPG - Prop Audit v2 (READ ONLY)");
        audit.Lines.AppendLine("Timestamp: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        audit.Lines.AppendLine("Scene: " + ScenePath);
        audit.Lines.AppendLine("This is a STATIC authoring audit, NOT a live attack test.");
        audit.Lines.AppendLine("GROUP REVIEW is a non-fatal grouping mismatch, not a missing sprite.");
        audit.Lines.AppendLine("OVERLAY CHECK marks visual tops near breakables; it cannot prove runtime cleanup.");
        audit.Lines.AppendLine("No asset, scene, or prefab will be modified by this audit.");
        audit.Lines.AppendLine();

        try
        {
            LoadKnownSprites(audit);
            CheckPlayerPrefab(audit);
            CheckAllPrefabs(audit);
            CheckDungeonTest(audit);
        }
        catch (Exception e)
        {
            audit.Note("ERROR", "AUDIT", "", null, "Unexpected audit failure: " + e);
        }

        audit.Lines.AppendLine();
        audit.Lines.AppendLine("==== HOW TO READ RESULTS ====");
        audit.Lines.AppendLine("ERROR = definite static authoring/wiring problem or a dangerous interactive top.");
        audit.Lines.AppendLine("WARN = potential issue requiring manual review.");
        audit.Lines.AppendLine("GROUP REVIEW = unmatched groupPart metadata. Runtime falls back to individual hits.");
        audit.Lines.AppendLine("OVERLAY CHECK = top near breakable; verify that it disappears in Play Mode.");
        audit.Lines.AppendLine("NOTE: In the inspected PlayerPropInteractor Hit implementation, only the hit Tilemap is cleared.");
        audit.Lines.AppendLine("      It does not explicitly erase a separate Overlays Tilemap. Fix runtime separately if needed.");

        string summary =
            "Prefabs scanned=" + audit.Total.Prefabs +
            "; RoomPresets=" + audit.Total.Rooms +
            "; breakables=" + audit.Total.Breakables +
            "; chests=" + audit.Total.Chests +
            "; static PropTiles=" + audit.Total.StaticProps +
            "; ordinary Tiles in Props=" + audit.Total.PlainProps +
            "; errors=" + audit.Total.Errors +
            "; warnings=" + audit.Total.Warnings +
            "; group reviews=" + audit.Total.GroupReviews +
            "; overlay checks=" + audit.Total.OverlayCandidates +
            "; interactive tops=" + audit.Total.OverlayInteractive;

        string project = Directory.GetParent(Application.dataPath).FullName;
        string folder = Path.Combine(project, "Temp", "ABYSS_PropAudit");
        string file = Path.Combine(folder,
            "PropAuditV2_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file,
                "SUMMARY: " + summary + Environment.NewLine +
                "Unity runtime must still be tested in Play Mode." + Environment.NewLine +
                Environment.NewLine + audit.Lines,
                new UTF8Encoding(false));
            Debug.Log("[ABYSS PROP AUDIT V2] " + summary + "\nFull report: " + file);
            EditorUtility.DisplayDialog("ABYSS Prop Audit v2 - complete",
                summary + "\n\nReport saved to:\n" + file +
                "\n\nNo scenes, prefabs or scripts were modified by the audit.", "OK");
        }
        catch (Exception e)
        {
            Debug.LogError("[ABYSS PROP AUDIT V2] Could not write report: " + e +
                "\nPartial results:\n" + audit.Lines);
        }
    }

    private static void LoadKnownSprites(Audit audit)
    {
        if (!AssetDatabase.IsValidFolder(PropFolder))
        {
            audit.Note("ERROR", PropFolder, "", null, "PropTiles folder not found.");
            return;
        }

        foreach (string guid in AssetDatabase.FindAssets("", new[] { PropFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) continue;
            PropTile prop = AssetDatabase.LoadAssetAtPath<PropTile>(path);
            if (prop == null || prop.sprite == null) continue;
            if (prop.interaction != PropInteractionKind.Breakable &&
                prop.interaction != PropInteractionKind.Chest) continue;
            if (!audit.KnownInteractiveSprites.ContainsKey(prop.sprite))
                audit.KnownInteractiveSprites.Add(prop.sprite, prop);
        }
        audit.Lines.AppendLine("Known interactive sprites loaded: " +
            audit.KnownInteractiveSprites.Count);
        audit.Lines.AppendLine();
    }

    private static void CheckPlayerPrefab(Audit audit)
    {
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (player == null)
        {
            audit.Note("ERROR", PlayerPrefabPath, "", null, "Player prefab missing.");
            return;
        }
        if (player.GetComponentInChildren<PlayerPropInteractor>(true) == null)
            audit.Note("ERROR", PlayerPrefabPath, "", null,
                "No PlayerPropInteractor: player cannot hit/open props.");
        else
            audit.Lines.AppendLine("PASS | Player prefab contains PlayerPropInteractor.");
        audit.Lines.AppendLine();
    }

    private static void CheckAllPrefabs(Audit audit)
    {
        audit.Lines.AppendLine("==== ALL RoomPreset prefab assets under Assets ====");
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        Array.Sort(guids, StringComparer.Ordinal);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;
            RoomPreset[] rooms = prefab.GetComponentsInChildren<RoomPreset>(true);
            if (rooms.Length == 0) continue;
            audit.Total.Prefabs++;

            foreach (RoomPreset room in rooms)
            {
                audit.Total.Rooms++;
                string label = path + " :: " + room.name;
                if (room.props == null)
                    audit.Note("WARN", label, "Props", null,
                        "RoomPreset.props is NULL: authored breakables will not copy into dungeon Props.");
                else if (room.props.name != "Props")
                    audit.Note("WARN", label, room.props.name, null,
                        "Props source Tilemap name differs; confirm DungeonBuilder destination.");

                if (!RoomPresetValidator.ValidatePreset(room, out string reason))
                    audit.Note("ERROR", label, "RoomValidator", null, reason);
                else
                    audit.Lines.AppendLine("ROOM PASS | " + label + " | geometry/path connectivity OK");

                Tilemap[] maps = room.GetComponentsInChildren<Tilemap>(true);
                Tilemap overlays = room.overlays != null ? room.overlays :
                    maps.FirstOrDefault(m => m != null &&
                        (m.name == "Overlays" || m.name == "DecorationsTop"));
                ScanMaps(audit, label, maps, room.props, room.walls, room.opaqueProps, overlays);
            }
        }

        if (audit.Total.Rooms == 0)
            audit.Note("ERROR", "Assets", "Prefabs", null,
                "Found zero RoomPresets. Check Unity asset import/assemblies.");
        audit.Lines.AppendLine();
    }

    private static void CheckDungeonTest(Audit audit)
    {
        audit.Lines.AppendLine("==== DungeonTest scene (saved preview, not generated gameplay) ====");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            audit.Note("ERROR", ScenePath, "", null, "Scene asset not found.");
            return;
        }

        Scene scene = default;
        bool openedPreview = false;
        try
        {
            scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenPreviewScene(ScenePath);
                openedPreview = true;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            DungeonBuilder[] builders = roots.SelectMany(x =>
                x.GetComponentsInChildren<DungeonBuilder>(true)).ToArray();
            Tilemap[] maps = roots.SelectMany(x =>
                x.GetComponentsInChildren<Tilemap>(true)).ToArray();

            if (builders.Length == 0)
                audit.Note("WARN", ScenePath, "DungeonBuilder", null,
                    "No DungeonBuilder found; inspect static Tilemap scene wiring manually.");

            foreach (DungeonBuilder builder in builders)
            {
                if (builder.Props == null)
                {
                    audit.Note("ERROR", ScenePath, "DungeonBuilder.Props", null,
                        "Builder destination Props is NULL: prefab breakables cannot be painted.");
                }
                else
                {
                    if (builder.Props.name != "Props")
                        audit.Note("ERROR", ScenePath, builder.Props.name, null,
                            "Builder Props Tilemap must be named Props for current PlayerPropInteractor.");
                    if (builder.Floor != null &&
                        builder.Floor.GetComponentInParent<Grid>() !=
                        builder.Props.GetComponentInParent<Grid>())
                        audit.Note("ERROR", ScenePath, "DungeonBuilder", null,
                            "Floor and Props belong to different Grids: player lookup may miss props.");
                    if (!builder.Props.gameObject.activeInHierarchy)
                        audit.Note("WARN", ScenePath, "Props", null,
                            "Scene Props Tilemap inactive; runtime lookup will skip it.");
                }
                if (builder.OpaqueProps != null && builder.OpaqueProps.name != "OpaqueProps")
                    audit.Note("WARN", ScenePath, builder.OpaqueProps.name, null,
                        "OpaqueProps runtime layer has an unexpected name.");
            }

            Tilemap expectedProps = builders.Length == 1 ? builders[0].Props : null;
            Tilemap expectedWalls = builders.Length == 1 ? builders[0].Walls : null;
            Tilemap expectedOpaque = builders.Length == 1 ? builders[0].OpaqueProps : null;
            Tilemap expectedOverlays = builders.Length == 1 ? builders[0].Overlays : null;
            ScanMaps(audit, ScenePath + " (saved scene tiles)", maps,
                expectedProps, expectedWalls, expectedOpaque, expectedOverlays);

            audit.Lines.AppendLine("NOTICE: DungeonTest may generate/repaint its map in Play Mode.");
            audit.Lines.AppendLine("NOTICE: Source RoomPresets above determine actual generated prop placements.");
        }
        catch (Exception e)
        {
            audit.Note("ERROR", ScenePath, "", null, "Could not inspect scene: " + e);
        }
        finally
        {
            if (openedPreview && scene.IsValid())
                EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void ScanMaps(Audit audit, string source, Tilemap[] maps,
        Tilemap props, Tilemap walls, Tilemap opaque, Tilemap overlays)
    {
        if (maps == null) return;

        foreach (Tilemap map in maps)
        {
            if (map == null) continue;
            bool isProps = map == props || map.name == "Props";
            bool isOverlay = map == overlays || map.name == "Overlays" ||
                map.name == "DecorationsTop";

            foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
            {
                TileBase tile = map.GetTile(cell);
                if (tile == null) continue;

                PropTile special = tile as PropTile;
                if (special == null)
                {
                    if (isProps)
                    {
                        audit.Total.PlainProps++;
                        audit.Lines.AppendLine("STATIC TILE | " + source + " | " + map.name +
                            " cell=" + cell + " | " + tile.name + " (not breakable)");
                    }

                    Sprite sprite = map.GetSprite(cell);
                    if (sprite != null &&
                        audit.KnownInteractiveSprites.TryGetValue(sprite, out PropTile expected))
                    {
                        audit.Note("ERROR", source, map.name, cell,
                            "Ordinary Tile uses SAME SPRITE as interactive " + expected.name +
                            ". It will NOT be recognized as Breakable/Chest. Asset=" + tile.name);
                    }
                    else if (isProps && LooksLikeContainer(tile.name, sprite != null ? sprite.name : ""))
                    {
                        audit.Note("WARN", source, map.name, cell,
                            "Possible plain box/barrel/chest (not PropTile). Asset=" + tile.name);
                    }
                    continue;
                }

                switch (special.interaction)
                {
                    case PropInteractionKind.Breakable: audit.Total.Breakables++; break;
                    case PropInteractionKind.Chest: audit.Total.Chests++; break;
                    default: audit.Total.StaticProps++; break;
                }

                audit.Lines.AppendLine("PROP | " + source + " | " + map.name +
                    " cell=" + cell + " | " + special.name +
                    " | interaction=" + special.interaction +
                    " | hits=" + special.hitsToBreak +
                    " | groupPart=" + special.groupPart);

                if (isOverlay && special.interaction != PropInteractionKind.None &&
                    IsLikelyTopName(special.name))
                {
                    audit.Total.OverlayInteractive++;
                    audit.Note("ERROR", source, map.name, cell,
                        "Interactive top visual: " + special.name +
                        " is itself Breakable/Chest. Runtime can hit the top rather than its base." +
                        " Use noninteractive visual top art (interaction=None) in Overlays.");
                }

                if (special.interaction == PropInteractionKind.None) continue;

                if (!RuntimeLayerNames.Contains(map.name))
                    audit.Note("ERROR", source, map.name, cell,
                        "Interactive PropTile is on a layer NOT searched by PlayerPropInteractor. " +
                        "Asset=" + special.name);

                if (map != props && props != null)
                    audit.Note("WARN", source, map.name, cell,
                        "Interactive PropTile is not on Props source/destination layer. " +
                        "Check painter destination/collisions. Asset=" + special.name);

                if (special.interaction != PropInteractionKind.Breakable) continue;

                if (special.hitsToBreak < 1)
                    audit.Note("ERROR", source, map.name, cell,
                        "hitsToBreak < 1: " + special.name);

                if (map != walls && walls != null && walls.HasTile(cell))
                    audit.Note("ERROR", source, map.name, cell,
                        "Wall exists on breakable anchor: movement stays blocked after hit.");
                if (map != opaque && opaque != null && opaque.HasTile(cell))
                    audit.Note("ERROR", source, map.name, cell,
                        "OpaqueProps exists on breakable anchor: collision remains after hit.");

                // IMPORTANT: A missing group partner is NOT automatically a hard ERROR.
                // PlayerPropInteractor.GroupKey falls back to an independent prop.
                // A group mismatch may still matter if two painted cells were intended
                // to break together, so show explicit metadata instead of a fake art rule.
                if (special.groupPart == PropGroupPart.HorizontalLeft)
                {
                    Vector3Int neighbor = cell + Vector3Int.right;
                    PropTile other = map.GetTile(neighbor) as PropTile;
                    if (other == null || other.interaction != PropInteractionKind.Breakable ||
                        other.groupPart != PropGroupPart.HorizontalRight)
                        audit.GroupReview(source, map.name, cell, special, neighbor,
                            other, PropGroupPart.HorizontalRight);
                }
                else if (special.groupPart == PropGroupPart.HorizontalRight)
                {
                    Vector3Int neighbor = cell + Vector3Int.left;
                    PropTile other = map.GetTile(neighbor) as PropTile;
                    if (other == null || other.interaction != PropInteractionKind.Breakable ||
                        other.groupPart != PropGroupPart.HorizontalLeft)
                        audit.GroupReview(source, map.name, cell, special, neighbor,
                            other, PropGroupPart.HorizontalLeft);
                }

                // Static cross-layer check. This is informational because whether
                // the top disappears can only be established by actual runtime logic.
                if (isProps && overlays != null && overlays != map)
                    CheckOverlayCandidate(audit, source, overlays, cell, special);
            }
        }
    }

    private static void CheckOverlayCandidate(Audit audit, string source,
        Tilemap overlayMap, Vector3Int anchor, PropTile baseTile)
    {
        Vector3Int[] likelyCells = { anchor, anchor + Vector3Int.up };
        foreach (Vector3Int visualCell in likelyCells)
        {
            TileBase visual = overlayMap.GetTile(visualCell);
            if (visual == null || !IsLikelyTopName(visual.name)) continue;

            string key = source + "|" + overlayMap.name + "|" + visualCell;
            if (!audit.SeenOverlayCells.Add(key)) continue;
            audit.Total.OverlayCandidates++;
            audit.Lines.AppendLine("OVERLAY CHECK | " + source + " | " + overlayMap.name +
                " cell=" + visualCell + " | top=" + visual.name +
                "; nearby breakable=" + baseTile.name + " at " + anchor +
                ". Check in Play Mode whether top art disappears on destruction.");
        }
    }

    private static bool IsLikelyTopName(string name)
    {
        string n = (name ?? "").ToLowerInvariant();
        return n.Contains("_top") && LooksLikeContainer(n, "");
    }

    private static bool LooksLikeContainer(string tileName, string spriteName)
    {
        string name = ((tileName ?? "") + " " + (spriteName ?? "")).ToLowerInvariant();
        return name.Contains("box") || name.Contains("barrel") ||
            name.Contains("crate") || name.Contains("chest") ||
            name.Contains("ящик") || name.Contains("бочк") ||
            name.Contains("сундук");
    }
}
