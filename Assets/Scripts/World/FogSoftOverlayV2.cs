using UnityEngine;
using UnityEngine.Tilemaps;

// Optional visual-only layer: softens the edge of FogOfWar without changing visibility,
// LOS, enemy logic, collider rules or F8. Disable to restore the original hard tiles.
[RequireComponent(typeof(FogOfWar))]
public sealed class FogSoftOverlayV2 : MonoBehaviour
{
    [SerializeField] private FogOfWar sourceFog;
    [SerializeField] private Tilemap fogTilemap;
    [Tooltip("8 means eight fog-mask pixels per map cell. Higher is smoother but uses more memory.")]
    [SerializeField, Range(4, 16)] private int pixelsPerCell = 8;
    [Tooltip("How strongly the image is smoothed at cell borders. Unknown areas remain opaque.")]
    [SerializeField, Range(0f, 1f)] private float softEdge = 0.85f;

    private TilemapRenderer originalRenderer;
    private SpriteRenderer maskRenderer;
    private GameObject maskObject;
    private Texture2D maskTexture;
    private Sprite maskSprite;
    private BoundsInt textureBounds;
    private int lastRevision = -1;
    private float[] opacityByCell;
    private Color32[] pixels;

    private void Awake()
    {
        if (sourceFog == null)
            sourceFog = GetComponent<FogOfWar>();
        if (fogTilemap != null)
            originalRenderer = fogTilemap.GetComponent<TilemapRenderer>();
    }

    private void LateUpdate()
    {
        if (sourceFog == null || fogTilemap == null || !sourceFog.isActiveAndEnabled)
            return;

        if (originalRenderer == null)
            originalRenderer = fogTilemap.GetComponent<TilemapRenderer>();
        if (originalRenderer == null || fogTilemap.GetUsedTilesCount() == 0)
            return;

        BoundsInt bounds = fogTilemap.cellBounds;
        if (maskTexture == null || bounds.position != textureBounds.position || bounds.size != textureBounds.size)
        {
            if (!CreateMask(bounds))
                return; // Keep the old fog visible if the new mask cannot be created.
        }

        if (lastRevision != sourceFog.VisibilityRevision)
        {
            UpdateMask();
            lastRevision = sourceFog.VisibilityRevision;
        }

        if (maskRenderer != null)
        {
            // The original FogOfWar.Update sets the old renderer every frame.
            // Replace only its presentation, after visibility has been calculated.
            originalRenderer.enabled = false;
            maskRenderer.enabled = !sourceFog.DebugRevealAll;
        }
    }

    private bool CreateMask(BoundsInt bounds)
    {
        int width = bounds.size.x * pixelsPerCell;
        int height = bounds.size.y * pixelsPerCell;
        if (width < 1 || height < 1 || width > 4096 || height > 4096)
        {
            Debug.LogWarning("FogSoftOverlayV2: fog dimensions are unsupported; keeping the original fog.", this);
            enabled = false;
            return false;
        }

        ReleaseGraphics();
        textureBounds = bounds;
        opacityByCell = new float[bounds.size.x * bounds.size.y];
        pixels = new Color32[width * height];

        maskTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        maskTexture.name = "ABYSS Fog V2 Soft Mask";
        maskTexture.filterMode = FilterMode.Bilinear;
        maskTexture.wrapMode = TextureWrapMode.Clamp;

        // The sprite is measured in map cells; the world-space scale accounts for Grid.cellSize.
        maskSprite = Sprite.Create(maskTexture, new Rect(0, 0, width, height),
            Vector2.zero, pixelsPerCell, 0, SpriteMeshType.FullRect);

        maskObject = new GameObject("Fog V2 Soft Mask (runtime)");
        maskObject.transform.SetParent(transform, false);
        maskObject.transform.position = fogTilemap.CellToWorld(bounds.min);
        maskObject.transform.rotation = fogTilemap.transform.rotation;

        Vector3 worldMax = fogTilemap.CellToWorld(bounds.max);
        Vector3 worldMin = fogTilemap.CellToWorld(bounds.min);
        maskObject.transform.localScale = new Vector3(
            Mathf.Abs(worldMax.x - worldMin.x) / bounds.size.x,
            Mathf.Abs(worldMax.y - worldMin.y) / bounds.size.y, 1f);

        maskRenderer = maskObject.AddComponent<SpriteRenderer>();
        maskRenderer.sprite = maskSprite;
        maskRenderer.sortingLayerID = originalRenderer.sortingLayerID;
        maskRenderer.sortingOrder = originalRenderer.sortingOrder;
        maskRenderer.sharedMaterial = originalRenderer.sharedMaterial;

        lastRevision = -1;
        return true;
    }

    private void UpdateMask()
    {
        int cols = textureBounds.size.x;
        int rows = textureBounds.size.y;
        int resolution = pixelsPerCell;
        int imageWidth = cols * resolution;
        int imageHeight = rows * resolution;

        for (int cy = 0; cy < rows; cy++)
        {
            for (int cx = 0; cx < cols; cx++)
            {
                Vector3Int cell = new Vector3Int(
                    textureBounds.xMin + cx, textureBounds.yMin + cy, textureBounds.zMin);

                // The existing tilemap is the authoritative source for visible,
                // explored and unexplored colors, including FogEdgeBlend overhangs.
                opacityByCell[cy * cols + cx] = fogTilemap.HasTile(cell)
                    ? Mathf.Clamp01(fogTilemap.GetColor(cell).a)
                    : 1f;
            }
        }

        for (int py = 0; py < imageHeight; py++)
        {
            int currentY = py / resolution;
            float sampleY = (py + 0.5f) / resolution - 0.5f;
            int y0 = Mathf.FloorToInt(sampleY);
            float fy = Smooth(sampleY - y0);

            for (int px = 0; px < imageWidth; px++)
            {
                int currentX = px / resolution;
                float baseOpacity = GetOpacity(currentX, currentY, cols, rows);
                float finalOpacity = baseOpacity;

                // No light/detail may spill into cells that were never explored.
                if (baseOpacity < 0.999f && softEdge > 0f)
                {
                    float sampleX = (px + 0.5f) / resolution - 0.5f;
                    int x0 = Mathf.FloorToInt(sampleX);
                    float fx = Smooth(sampleX - x0);

                    float bottom = Mathf.Lerp(GetOpacity(x0, y0, cols, rows),
                        GetOpacity(x0 + 1, y0, cols, rows), fx);
                    float top = Mathf.Lerp(GetOpacity(x0, y0 + 1, cols, rows),
                        GetOpacity(x0 + 1, y0 + 1, cols, rows), fx);
                    float smoothOpacity = Mathf.Lerp(bottom, top, fy);
                    finalOpacity = Mathf.Lerp(baseOpacity, smoothOpacity, softEdge);
                }

                pixels[py * imageWidth + px] =
                    new Color32(0, 0, 0, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(finalOpacity)));
            }
        }

        maskTexture.SetPixels32(pixels);
        maskTexture.Apply(false, false);
    }

    private float GetOpacity(int x, int y, int cols, int rows)
    {
        if (x < 0 || x >= cols || y < 0 || y >= rows)
            return 1f;
        return opacityByCell[y * cols + x];
    }

    private static float Smooth(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }

    private void OnDisable()
    {
        if (maskRenderer != null)
            maskRenderer.enabled = false;
        if (originalRenderer != null && sourceFog != null)
            originalRenderer.enabled = !sourceFog.DebugRevealAll;
    }

    private void OnDestroy() => ReleaseGraphics();

    private void ReleaseGraphics()
    {
        if (maskObject != null) Destroy(maskObject);
        if (maskSprite != null) Destroy(maskSprite);
        if (maskTexture != null) Destroy(maskTexture);
        maskObject = null;
        maskRenderer = null;
        maskSprite = null;
        maskTexture = null;
    }
}
