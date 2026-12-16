using System.Collections.Generic;
using UnityEngine;

// 스킬을 고르는 동안 몬스터 그림 위에 바로 보여 준다:
//  - 이 스킬로 맞출 수 있는 몬스터: 밝은 테두리가 깜빡인다
//  - 맞출 수 없는 몬스터(사거리 밖·벽 뒤 등): 그림을 어둡게 덮는다
// 몬스터 그림(SpriteRenderer)의 색·머티리얼은 건드리지 않고, 그 아래·위에 같은 모양의 그림을 따로 그린다.
// SkillRangeOverlay가 매 프레임 Refresh / Clear를 부른다.
public static class SkillTargetHighlight
{
    public static Color OutlineColor = new Color(1f, 0.93f, 0.55f, 1f);
    public static Color DimColor = new Color(0.03f, 0.02f, 0.08f, 0.6f);

    private sealed class View
    {
        public SpriteRenderer source;
        public GameObject root;
        public readonly SpriteRenderer[] outline = new SpriteRenderer[4];
        public SpriteRenderer dim;
    }

    private static readonly Vector2[] Offsets = { Vector2.right, Vector2.left, Vector2.up, Vector2.down };
    private static readonly Dictionary<EnemyController, View> views = new();
    private static readonly List<EnemyController> stale = new();
    private static readonly HashSet<EnemyController> seen = new();
    // 테두리용과 어둡게 덮기용 머티리얼 (색은 머티리얼에 넣는다. 테두리 깜빡임은 outlineMaterial 색만 바꾼다)
    private static Material outlineMaterial;
    private static Material dimMaterial;
    private static bool materialMissing;
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public static void Refresh(SkillPreview preview)
    {
        if (preview == null || !preview.IsSelecting) { Clear(); return; }
        if (!EnsureMaterials()) return;

        float pulse = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
        outlineMaterial.SetColor(ColorId, new Color(OutlineColor.r, OutlineColor.g, OutlineColor.b, OutlineColor.a * pulse));
        dimMaterial.SetColor(ColorId, DimColor);
        seen.Clear();
        foreach (EnemyController enemy in EnemyController.AllEnemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled) continue;
            if (enemy.TryGetComponent(out UnitStats stats) && stats.IsDead) continue;
            SpriteRenderer source = SourceOf(enemy);
            // 안개 속이라 그림이 꺼진 몬스터는 표시하지 않는다
            if (source == null || !source.enabled || source.sprite == null || !preview.Visible(enemy.CurrentCell)) continue;

            seen.Add(enemy);
            View view = GetView(enemy, source);
            bool targetable = CanHit(preview, enemy);
            Sync(view, targetable);
        }

        // 죽었거나 사라진 몬스터의 표시는 지운다
        stale.Clear();
        foreach (KeyValuePair<EnemyController, View> pair in views)
            if (pair.Key == null || !seen.Contains(pair.Key)) stale.Add(pair.Key);
        foreach (EnemyController enemy in stale) Remove(enemy);
    }

    public static void Clear()
    {
        if (views.Count == 0) return;
        foreach (View view in views.Values)
            if (view.root != null) Object.Destroy(view.root);
        views.Clear();
    }

    // 지금 고른 스킬로 이 몬스터를 맞출 수 있는지. 클릭했을 때 실제로 쓰이는 판정과 같다:
    //  - 몬스터를 고르는 스킬: SkillPreview.CanTarget
    //  - 칸을 고르는 스킬(화염구·서리·무기 범위): 몬스터가 선 칸(큰 몬스터는 차지한 모든 칸) 중 하나라도 고를 수 있으면
    private static bool CanHit(SkillPreview preview, EnemyController enemy)
    {
        if (!preview.TargetsCells) return preview.CanTarget(enemy);
        if (enemy.TryGetComponent(out EnemyFootprint footprint))
        {
            foreach (Vector3Int cell in footprint.Cells(enemy.CurrentCell))
                if (preview.CanTargetCell(cell)) return true;
            return false;
        }
        return preview.CanTargetCell(enemy.CurrentCell);
    }

    private static SpriteRenderer SourceOf(EnemyController enemy)
    {
        if (views.TryGetValue(enemy, out View view) && view.source != null) return view.source;
        Transform visual = enemy.transform.Find("Visual");
        if (visual != null && visual.TryGetComponent(out SpriteRenderer sprite)) return sprite;
        return enemy.GetComponentInChildren<SpriteRenderer>();
    }

    private static View GetView(EnemyController enemy, SpriteRenderer source)
    {
        if (views.TryGetValue(enemy, out View view) && view.root != null) return view;

        view = new View { source = source, root = new GameObject("Skill Target Highlight") };
        view.root.transform.SetParent(source.transform, false);
        for (int i = 0; i < view.outline.Length; i++)
            view.outline[i] = NewRenderer("Outline", view.root.transform, outlineMaterial);
        view.dim = NewRenderer("Dim", view.root.transform, dimMaterial);
        views[enemy] = view;
        return view;
    }

    private static SpriteRenderer NewRenderer(string name, Transform parent, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sharedMaterial = mat;
        return renderer;
    }

    private static void Sync(View view, bool targetable)
    {
        SpriteRenderer source = view.source;
        // 테두리 두께: 그림 1픽셀 (그림 크기 배율을 그대로 따른다)
        float pixel = source.sprite.pixelsPerUnit > 0f ? 1f / source.sprite.pixelsPerUnit : 0.03125f;
        for (int i = 0; i < view.outline.Length; i++)
        {
            SpriteRenderer r = view.outline[i];
            r.enabled = targetable;
            if (!targetable) continue;
            Copy(source, r, -1);
            r.transform.localPosition = (Vector3)(Offsets[i] * pixel);
        }

        view.dim.enabled = !targetable;
        if (!targetable)
        {
            Copy(source, view.dim, 1);
            view.dim.transform.localPosition = Vector3.zero;
        }
    }

    private static void Copy(SpriteRenderer source, SpriteRenderer target, int orderOffset)
    {
        if (target.sprite != source.sprite) target.sprite = source.sprite;
        target.flipX = source.flipX;
        target.flipY = source.flipY;
        target.sortingLayerID = source.sortingLayerID;
        target.sortingOrder = source.sortingOrder + orderOffset;
    }

    private static void Remove(EnemyController enemy)
    {
        if (views.TryGetValue(enemy, out View view) && view.root != null) Object.Destroy(view.root);
        views.Remove(enemy);
    }

    private static bool EnsureMaterials()
    {
        if (outlineMaterial != null && dimMaterial != null) return true;
        if (materialMissing) return false;
        Shader shader = Resources.Load<Shader>("SpriteSilhouette");
        if (shader == null || !shader.isSupported)
        {
            materialMissing = true;
            Debug.LogWarning("SkillTargetHighlight: Resources/SpriteSilhouette.shader is missing or unsupported.");
            return false;
        }
        outlineMaterial = new Material(shader) { name = "Skill Target Outline" };
        dimMaterial = new Material(shader) { name = "Skill Target Dim" };
        return true;
    }
}
