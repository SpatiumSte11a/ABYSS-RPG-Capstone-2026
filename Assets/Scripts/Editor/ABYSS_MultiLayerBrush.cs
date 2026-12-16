#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

// Editor-only brush for paired tree bases and canopies on aligned sibling Tilemaps.
[CustomGridBrush(false, true, false, "ABYSS Multi-Layer Brush")]
[CreateAssetMenu(fileName = "ABYSS Tree Brush", menuName = "ABYSS/Tree Brush")]
public class ABYSS_MultiLayerBrush : GridBrushBase
{
    [Serializable]
    public class Part
    {
        public bool canopy;
        public Vector3Int offset;
        public TileBase tile;
        public Matrix4x4 matrix;
        public Color color;
    }

    [Serializable]
    public class Variant
    {
        public string name;
        public List<Part> parts = new List<Part>();
    }

    public enum PaintMode { Random, Single }
    public PaintMode mode = PaintMode.Random;
    [Min(0)] public int selectedVariant;
    public bool onlyOnFloor = true;
    public List<TileBase> allowedFloorTiles = new List<TileBase>();
    [SerializeField, HideInInspector] private List<Variant> variants = new List<Variant>();
    public int VariantCount => variants.Count;

    private static Tilemap Find(Transform parent, string name)
    {
        var child = parent.Find(name);
        return child == null ? null : child.GetComponent<Tilemap>();
    }

    private static bool Resolve(GameObject target, out Tilemap floor, out Tilemap trunks,
        out Tilemap crowns, out Tilemap walls, out Tilemap props)
    {
        floor = trunks = crowns = walls = props = null;
        if (target == null || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorUtility.IsPersistent(target) || !target.scene.IsValid() ||
            !target.scene.isLoaded || EditorSceneManager.IsPreviewScene(target.scene)) return false;
        var map = target.GetComponent<Tilemap>();
        var parent = target.transform.parent;
        if (map == null || parent == null || parent.GetComponent<Grid>() == null) return false;
        floor = Find(parent, "Floor");
        trunks = Find(parent, "OpaqueProps");
        crowns = Find(parent, "Overlays");
        walls = Find(parent, "Walls");
        props = Find(parent, "Props");
        return floor != null && trunks != null && crowns != null &&
            (map == trunks || map == crowns || map == floor);
    }

    public override void Pick(GridLayout gridLayout, GameObject brushTarget, BoundsInt position, Vector3Int pivot)
    {
        if (!Resolve(brushTarget, out _, out var trunks, out var crowns, out _, out _)) return;
        if (position.size.x > 32 || position.size.y > 32 || position.size.z != 1)
        {
            Debug.LogWarning("[ABYSS Brush] Select one tree, maximum 32 x 32 cells.");
            return;
        }
        var parts = new List<Part>();
        Vector3Int anchor = default;
        bool foundTrunk = false;
        foreach (var cell in position.allPositionsWithin)
        {
            if (trunks.HasTile(cell))
            {
                if (!foundTrunk || cell.y < anchor.y || (cell.y == anchor.y && cell.x < anchor.x))
                    anchor = cell;
                foundTrunk = true;
                parts.Add(ReadPart(trunks, cell, false));
            }
            if (crowns.HasTile(cell)) parts.Add(ReadPart(crowns, cell, true));
        }
        if (!foundTrunk || !parts.Exists(p => p.canopy))
        {
            Debug.LogWarning("[ABYSS Brush] Select a complete tree with tiles in both OpaqueProps and Overlays.");
            return;
        }
        foreach (var part in parts) part.offset -= anchor;
        Undo.RecordObject(this, "Capture Tree Variant");
        variants.Add(new Variant { name = "Tree " + (variants.Count + 1), parts = parts });
        selectedVariant = variants.Count - 1;
        EditorUtility.SetDirty(this);
        Debug.Log("[ABYSS Brush] Captured " + variants.Count + " tree variant(s).");
    }

    private static Part ReadPart(Tilemap map, Vector3Int cell, bool canopy)
    {
        return new Part { canopy = canopy, offset = cell, tile = map.GetTile(cell),
            matrix = map.GetTransformMatrix(cell), color = map.GetColor(cell) };
    }

    public override void Paint(GridLayout gridLayout, GameObject brushTarget, Vector3Int position)
    {
        if (variants.Count == 0 || !Resolve(brushTarget, out var floor, out var trunks,
                out var crowns, out var walls, out var props)) return;
        int index = mode == PaintMode.Random ? UnityEngine.Random.Range(0, variants.Count) :
            Mathf.Clamp(selectedVariant, 0, variants.Count - 1);
        var variant = variants[index];
        // Validate the entire stamp before writing anything. No existing objects are overwritten.
        foreach (var part in variant.parts)
        {
            var cell = position + part.offset;
            if (part.tile == null || trunks.HasTile(cell) || crowns.HasTile(cell) ||
                (walls != null && walls.HasTile(cell)) || (props != null && props.HasTile(cell))) return;
            if (onlyOnFloor && !floor.HasTile(cell)) return;
            if (!part.canopy && allowedFloorTiles.Count > 0 &&
                !allowedFloorTiles.Contains(floor.GetTile(cell))) return;
        }
        Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { trunks, crowns }, "Paint Tree");
        foreach (var part in variant.parts)
        {
            var map = part.canopy ? crowns : trunks;
            var cell = position + part.offset;
            map.SetTile(cell, part.tile);
            var flags = map.GetTileFlags(cell);
            map.SetTileFlags(cell, TileFlags.None);
            map.SetTransformMatrix(cell, part.matrix);
            map.SetColor(cell, part.color);
            map.SetTileFlags(cell, flags);
        }
        EditorSceneManager.MarkSceneDirty(trunks.gameObject.scene);
    }

    // Intentionally do not implement destructive erasing or flood filling.
    // Undo removes the entire last stamp; the normal brush can edit individual layers.
    public void RemoveLast()
    {
        if (variants.Count == 0) return;
        Undo.RecordObject(this, "Remove Tree Variant");
        variants.RemoveAt(variants.Count - 1);
        selectedVariant = Mathf.Clamp(selectedVariant, 0, Mathf.Max(0, variants.Count - 1));
        EditorUtility.SetDirty(this);
    }

    public void ClearVariants()
    {
        Undo.RecordObject(this, "Clear Tree Variants");
        variants.Clear();
        selectedVariant = 0;
        EditorUtility.SetDirty(this);
    }
}

[CustomEditor(typeof(ABYSS_MultiLayerBrush))]
public class ABYSS_MultiLayerBrushEditor : GridBrushEditorBase
{
    public override void OnInspectorGUI() => DrawBrushSettings();
    public override void OnPaintInspectorGUI() => DrawBrushSettings();

    private void DrawBrushSettings()
    {
        var brush = (ABYSS_MultiLayerBrush)target;
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("mode"));
        if (brush.mode == ABYSS_MultiLayerBrush.PaintMode.Single)
            EditorGUILayout.PropertyField(serializedObject.FindProperty("selectedVariant"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("onlyOnFloor"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("allowedFloorTiles"), true);
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.LabelField("Captured variants", brush.VariantCount.ToString());
        EditorGUILayout.HelpBox("Choose OpaqueProps as Active Tilemap. Use the Picker in Scene view to select one complete tree, then use Paint. Each pick adds one variant. Single mode uses a zero-based index. Ctrl+Z undoes painting.", MessageType.Info);
        using (new EditorGUI.DisabledScope(brush.VariantCount == 0))
        {
            if (GUILayout.Button("Remove Last Variant")) brush.RemoveLast();
            if (GUILayout.Button("Clear All Variants") && EditorUtility.DisplayDialog("Clear variants?", "This only clears the brush, not the scene.", "Clear", "Cancel"))
                brush.ClearVariants();
        }
        if (GUILayout.Button("Save Brush Asset")) AssetDatabase.SaveAssets();
    }
}
#endif
