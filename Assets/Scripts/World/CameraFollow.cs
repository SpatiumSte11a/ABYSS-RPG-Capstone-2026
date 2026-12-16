using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.Tilemaps;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float smoothTime = 0.12f;

    private Vector3 velocity;

    [Header("Free Camera")]
    [SerializeField] private float panSpeed = 7f;
    [SerializeField] private float dragSensitivity = 1f;
    [Tooltip("Used only in Town to keep the original town camera behavior. Other maps allow exploring their full area.")]
    [SerializeField, Min(0f)] private float maxFreePanCells = 10f;

    [Header("Edge Scrolling")]
    [Tooltip("Move the camera when the cursor rests at an unobstructed viewport edge. UI always takes priority.")]
    [SerializeField] private bool edgeScrollEnabled = true;
    [Tooltip("Fastest camera speed right against the real viewport edge (world units/sec).")]
    [SerializeField, Min(0f)] private float edgeScrollMaxSpeed = 9f;
    [Tooltip("Width of the gradual speed-up zone at the REAL viewport edge, in screen pixels. The HUD is still protected.")]
    [SerializeField, Range(8f, 128f)] private float edgeScrollGradientPixels = 48f;
    [Tooltip("Speed response: 1 = linear, above 1 = slower near the zone entrance and faster near the outer edge.")]
    [SerializeField, Range(0.5f, 3f)] private float edgeScrollSpeedCurve = 1.45f;
    [Tooltip("How quickly the camera catches up to the target scrolling speed (world units/sec squared).")]
    [SerializeField, Min(0.1f)] private float edgeScrollAccelerationRate = 28f;
    [Tooltip("Pause at the actual screen edge before auto-panning. Prevents camera jumps while moving to HUD skills.")]
    [SerializeField, Range(0f, 0.6f)] private float edgeScrollActivationDelay = 0.18f;

    [Header("Map Bounds")]
    [Tooltip("Optional. Auto-detected from the DungeonBuilder or an active Floor Tilemap when left empty.")]
    [SerializeField] private Tilemap mapFloor;
    [Tooltip("Use black behind the map, so non-playable space never shows a bright blue camera background.")]
    [SerializeField] private bool blackOutsideMap = true;

    [Header("Forest / Dungeon Camera")]
    [Tooltip("How far the player is placed ABOVE the screen center while following (fraction of screen height). Helps keep the player clear of the bottom HUD.")]
    [SerializeField, Range(0f, 0.25f)] private float followScreenLift = 0.10f;
    [Tooltip("Extra room to pan past the horizontal map edge as a fraction of the screen width. Stops the camera at the edge without requiring a full screen of map tiles.")]
    [SerializeField, Range(0f, 0.35f)] private float horizontalEdgeOverpan = 0.12f;
    [Tooltip("Extra room to pan past the vertical map edge as a fraction of the screen height, allowing the area behind the bottom HUD to be moved up.")]
    [SerializeField, Range(0f, 0.40f)] private float verticalEdgeOverpan = 0.30f;

    // The existing Town camera feels right: retain its strict view bounds and 10-cell free look.
    // On other scenes, allow inspecting the entire map (including distant dungeon rooms).
    private bool UseTownCameraLimits => gameObject.scene.name == "Town";

    private bool followTarget = true;
    private Camera viewCamera;
    private bool hasMapBounds;
    private Vector2 mapMin;
    private Vector2 mapMax;
    private BoundsInt lastCellBounds;
    private DungeonBuilder dungeonBuilder;
    private DungeonMap lastGeneratedDungeonMap;
    private Vector2 edgeScrollVelocity;
    private bool edgeScrollNeedsReentry;
    private float edgeScrollDwell;
    private bool middleDragStartedInWorld;
    private EventSystem cachedEventSystem;
    private PointerEventData edgePointerData;
    private readonly List<RaycastResult> edgeUiHits = new List<RaycastResult>(8);

    private void Awake()
    {
        viewCamera = GetComponent<Camera>();
        // Apply the approved zoom once per camera instance; keep map bounds and HUD lift.
        if (viewCamera != null && viewCamera.orthographic) viewCamera.orthographicSize *= 1.10f;
        if (viewCamera != null && blackOutsideMap)
            viewCamera.backgroundColor = Color.black;
    }

    private void Start()
    {
        if (target == null)
        {
            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player != null)
                target = player.transform;
        }

        RefreshMapBounds();
        SnapToTarget();
    }

    private void Update()
    {
        // Keep the existing behavior: modal windows block all camera controls.
        if (Abyss.UI.AbyssHUD.BlocksMovement)
        {
            StopEdgeScrolling();
            middleDragStartedInWorld = false;
            return;
        }

        bool pointerOverUI = IsPointerOverGameUI();
        bool middleHeld = Mouse.current != null && Mouse.current.middleButton.isPressed;

        // Like Stoneshard's updated MMB behavior, an existing world drag can continue
        // across HUD graphics. Starting a drag ON the HUD does not capture the camera.
        if (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame && !pointerOverUI)
            middleDragStartedInWorld = true;
        if (!middleHeld)
            middleDragStartedInWorld = false;

        // 상점창을 보는 동안에는 방향키가 상점 페이지 넘기기에 쓰이므로 카메라를 움직이지 않는다
        bool allowManualKeys = !pointerOverUI && !Abyss.UI.ShopWindow.AnyOpen;
        if (allowManualKeys && Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            ReturnToPlayer();
            StopEdgeScrolling();
            return;
        }

        Vector2 direction = Vector2.zero;
        if (allowManualKeys && Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.isPressed) direction.x -= 1f;
            if (Keyboard.current.rightArrowKey.isPressed) direction.x += 1f;
            if (Keyboard.current.upArrowKey.isPressed) direction.y += 1f;
            if (Keyboard.current.downArrowKey.isPressed) direction.y -= 1f;
        }

        Vector2 drag = Vector2.zero;
        if (middleHeld && middleDragStartedInWorld && Mouse.current != null)
            drag = Mouse.current.delta.ReadValue();

        bool mouseBusy = Mouse.current != null &&
            (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed);

        // UI priority is absolute for AUTO-panning. Any old velocity is cleared
        // immediately when the pointer moves onto a skill, item, button, etc.
        if (pointerOverUI || direction.sqrMagnitude > 0f || middleHeld || mouseBusy)
        {
            StopEdgeScrolling();
        }
        else
        {
            Vector2 edgeDirection = GetEdgeScrollDirection();
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (edgeDirection.sqrMagnitude < 0.000001f)
            {
                StopEdgeScrolling();
            }
            else
            {
                // A short hover is required before auto-pan starts. Passing the
                // bottom edge on the way to a hotbar button does not move the view.
                edgeScrollDwell += dt;
                if (edgeScrollDwell >= edgeScrollActivationDelay)
                {
                    // The closer the cursor gets to the real viewport boundary,
                    // the faster the camera pans. A curved response makes the
                    // inner edge gentle while the outermost pixels reach max speed.
                    float curve = Mathf.Max(0.1f, edgeScrollSpeedCurve);
                    Vector2 curvedDirection = new Vector2(
                        Mathf.Sign(edgeDirection.x) * Mathf.Pow(Mathf.Abs(edgeDirection.x), curve),
                        Mathf.Sign(edgeDirection.y) * Mathf.Pow(Mathf.Abs(edgeDirection.y), curve));
                    Vector2 desired = Vector2.ClampMagnitude(curvedDirection, 1f) * edgeScrollMaxSpeed;
                    edgeScrollVelocity = Vector2.MoveTowards(
                        edgeScrollVelocity, desired, edgeScrollAccelerationRate * dt);
                }
                else
                {
                    edgeScrollVelocity = Vector2.zero;
                }
            }
        }

        if (direction.sqrMagnitude == 0f && drag.sqrMagnitude == 0f &&
            edgeScrollVelocity.sqrMagnitude < 0.000001f)
            return;

        followTarget = false;
        velocity = Vector3.zero;

        // Camera shake remains a pure visual offset (original logic preserved).
        Vector3 requested = transform.position - shakeOffset +
            (Vector3)(direction.normalized * panSpeed * Time.unscaledDeltaTime) +
            (Vector3)(edgeScrollVelocity * Mathf.Min(Time.unscaledDeltaTime, 0.05f));

        if (viewCamera != null && viewCamera.orthographic && viewCamera.pixelHeight > 0)
        {
            float worldPerPixel = viewCamera.orthographicSize * 2f / viewCamera.pixelHeight;
            requested -= (Vector3)(drag * worldPerPixel * dragSensitivity);
        }

        transform.position = ConstrainCameraPosition(requested) + shakeOffset;
    }

    private void StopEdgeScrolling()
    {
        edgeScrollDwell = 0f;
        edgeScrollVelocity = Vector2.zero;
    }

    // Detect actual UI under the pointer instead of guessing HUD height. The
    // normal AbyssHUD raycaster covers skills, and other Canvas UI is also protected.
    // The reusable data/list avoids per-frame GC allocation from this extra test.
    private bool IsPointerOverGameUI()
    {
        if (Abyss.UI.AbyssHUD.BlocksGameplayInput ||
            (Abyss.UI.AbyssHUD.Active != null && Abyss.UI.AbyssHUD.Active.HoveredSlot >= 0))
            return true;

        if (Mouse.current == null || EventSystem.current == null)
            return false;

        // The HUD does its own fast raycast. Search other Canvas raycasters only
        // when edge panning might start or when M3 is first pressed; do not
        // perform a second global UI raycast every frame in normal gameplay.
        if (!Mouse.current.middleButton.wasPressedThisFrame && !IsNearViewportEdge())
            return false;

        if (cachedEventSystem != EventSystem.current || edgePointerData == null)
        {
            cachedEventSystem = EventSystem.current;
            edgePointerData = new PointerEventData(cachedEventSystem);
        }

        edgePointerData.Reset();
        edgePointerData.position = Mouse.current.position.ReadValue();
        edgeUiHits.Clear();
        cachedEventSystem.RaycastAll(edgePointerData, edgeUiHits);
        for (int i = 0; i < edgeUiHits.Count; i++)
        {
            // Avoid mistaking world physics hits for HUD elements.
            if (edgeUiHits[i].module is GraphicRaycaster)
                return true;
        }
        return false;
    }

    private bool IsNearViewportEdge()
    {
        if (!edgeScrollEnabled || Mouse.current == null || viewCamera == null)
            return false;

        Rect rect = viewCamera.pixelRect;
        if (rect.width < 2f || rect.height < 2f)
            rect = new Rect(0f, 0f, Screen.width, Screen.height);
        if (rect.width < 2f || rect.height < 2f)
            return false;

        Vector2 p = Mouse.current.position.ReadValue();
        if (p.x < rect.xMin - 2f || p.x > rect.xMax + 2f ||
            p.y < rect.yMin - 2f || p.y > rect.yMax + 2f)
            return false;

        float border = Mathf.Min(edgeScrollGradientPixels,
            Mathf.Min(rect.width * 0.24f, rect.height * 0.24f));
        return p.x <= rect.xMin + border || p.x >= rect.xMax - border ||
            p.y <= rect.yMin + border || p.y >= rect.yMax - border;
    }

    // Auto-pan only in the real camera viewport border. Its intensity scales
    // continuously with proximity to that border, including diagonals.
    private Vector2 GetEdgeScrollDirection()
    {
        if (!edgeScrollEnabled || edgeScrollMaxSpeed <= 0f || Mouse.current == null ||
            viewCamera == null || Cursor.lockState != CursorLockMode.None)
            return Vector2.zero;

        Rect rect = viewCamera.pixelRect;
        if (rect.width < 2f || rect.height < 2f)
            rect = new Rect(0f, 0f, Screen.width, Screen.height);
        if (rect.width < 2f || rect.height < 2f)
            return Vector2.zero;

        Vector2 pointer = Mouse.current.position.ReadValue();
        // Small tolerance for WebGL/canvas rounding at the outermost pixel.
        const float edgeEpsilon = 2f;
        if (pointer.x < rect.xMin - edgeEpsilon || pointer.x > rect.xMax + edgeEpsilon ||
            pointer.y < rect.yMin - edgeEpsilon || pointer.y > rect.yMax + edgeEpsilon)
            return Vector2.zero;

        pointer.x = Mathf.Clamp(pointer.x, rect.xMin, rect.xMax);
        pointer.y = Mathf.Clamp(pointer.y, rect.yMin, rect.yMax);

        float border = Mathf.Min(edgeScrollGradientPixels, Mathf.Min(rect.width * 0.24f, rect.height * 0.24f));
        if (border < 1f) return Vector2.zero;

        float x = pointer.x <= rect.xMin + border
            ? -Mathf.Clamp01((rect.xMin + border - pointer.x) / border)
            : pointer.x >= rect.xMax - border
                ? Mathf.Clamp01((pointer.x - (rect.xMax - border)) / border)
                : 0f;

        // Bottom edge is the REAL bottom edge. No hidden pan strip above the HUD.
        // The UI raycast blocks any section occupied by interactive HUD elements.
        float y = pointer.y <= rect.yMin + border
            ? -Mathf.Clamp01((rect.yMin + border - pointer.y) / border)
            : pointer.y >= rect.yMax - border
                ? Mathf.Clamp01((pointer.y - (rect.yMax - border)) / border)
                : 0f;

        Vector2 result = Vector2.ClampMagnitude(new Vector2(x, y), 1f);

        // Returning to the player (Space or click path) must not be immediately
        // cancelled by a cursor that was already resting at the border.
        if (edgeScrollNeedsReentry)
        {
            if (result.sqrMagnitude < 0.000001f)
                edgeScrollNeedsReentry = false;
            return Vector2.zero;
        }
        return result;
    }

    // Camera shake is a temporary visual offset, not part of the tracked camera position.
    private Vector3 shakeOffset;
    private float shakeStrength, shakeDuration, shakeElapsed;

    public void Shake(float distance, float duration)
    {
        if (distance <= 0 || duration <= 0) return;
        float current = shakeElapsed < shakeDuration ? shakeStrength : 0;
        shakeStrength = Mathf.Max(current, distance);
        shakeDuration = duration;
        shakeElapsed = 0;
    }

    private void StopShake()
    {
        transform.position -= shakeOffset;
        shakeOffset = Vector3.zero;
        shakeStrength = shakeDuration = shakeElapsed = 0;
    }

    private void OnDisable()
    {
        StopEdgeScrolling();
        middleDragStartedInWorld = false;
        StopShake();
    }

    private void LateUpdate()
    {
        transform.position -= shakeOffset;
        shakeOffset = Vector3.zero;

        // Dungeon floor tiles may be painted after this component's Start.
        if (!hasMapBounds || (mapFloor != null && !mapFloor.cellBounds.Equals(lastCellBounds)) ||
            (dungeonBuilder != null && dungeonBuilder.CurrentMap != lastGeneratedDungeonMap))
            RefreshMapBounds();

        if (target != null && followTarget)
        {
            Vector3 targetPosition = GetFollowPosition();
            transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref velocity, smoothTime);
        }

        Vector3 unclamped = transform.position;
        transform.position = ConstrainCameraPosition(transform.position);
        if (!Mathf.Approximately(unclamped.x, transform.position.x)) velocity.x = 0f;
        if (!Mathf.Approximately(unclamped.y, transform.position.y)) velocity.y = 0f;

        if (shakeStrength <= 0 || shakeElapsed >= shakeDuration) return;
        shakeElapsed = Mathf.Min(shakeDuration, shakeElapsed + Time.unscaledDeltaTime);
        float fade = 1f - shakeElapsed / shakeDuration;
        float phase = shakeElapsed * 65f;
        shakeOffset = new Vector3(
            Mathf.Round(Mathf.Sin(phase) * shakeStrength * fade * 32f) / 32f,
            Mathf.Round(Mathf.Cos(phase * 1.3f) * shakeStrength * fade * 0.65f * 32f) / 32f, 0);
        transform.position += shakeOffset;
    }

    // Can also be called after regenerating the map within the same scene.
    public void RefreshMapBounds()
    {
        TryFindFloor();
        lastGeneratedDungeonMap = dungeonBuilder != null ? dungeonBuilder.CurrentMap : null;
        hasMapBounds = false;
        if (mapFloor == null)
            return;

        BoundsInt cells = mapFloor.cellBounds;
        lastCellBounds = cells;
        if (cells.size.x <= 0 || cells.size.y <= 0)
            return;

        int minX = int.MaxValue, minY = int.MaxValue;
        int maxX = int.MinValue, maxY = int.MinValue;

        // Read actual painted cells, not Tilemap bounds that might include empty space.
        foreach (Vector3Int cell in cells.allPositionsWithin)
        {
            if (!mapFloor.HasTile(cell)) continue;
            minX = Mathf.Min(minX, cell.x);
            minY = Mathf.Min(minY, cell.y);
            maxX = Mathf.Max(maxX, cell.x);
            maxY = Mathf.Max(maxY, cell.y);
        }
        if (minX == int.MaxValue)
            return;

        Vector3 first = mapFloor.CellToWorld(new Vector3Int(minX, minY, 0));
        Vector3 last = mapFloor.CellToWorld(new Vector3Int(maxX + 1, maxY + 1, 0));
        mapMin = new Vector2(Mathf.Min(first.x, last.x), Mathf.Min(first.y, last.y));
        mapMax = new Vector2(Mathf.Max(first.x, last.x), Mathf.Max(first.y, last.y));
        hasMapBounds = true;
    }

    private void TryFindFloor()
    {
        // Cache the builder even when Floor was assigned manually in the Inspector,
        // so rebuilding an equally sized dungeon still triggers bounds refresh.
        if (dungeonBuilder == null)
            dungeonBuilder = FindFirstObjectByType<DungeonBuilder>();
        if (mapFloor != null)
            return;

        if (dungeonBuilder != null && dungeonBuilder.Floor != null)
        {
            mapFloor = dungeonBuilder.Floor;
            return;
        }

        // Works for Town, SlimeForest and the four prologue scenes without scene changes.
        foreach (Tilemap tilemap in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (tilemap.name == "Floor" && tilemap.gameObject.scene == gameObject.scene)
            {
                mapFloor = tilemap;
                return;
            }
        }
    }

    private Vector3 ConstrainCameraPosition(Vector3 requested)
    {
        if (!hasMapBounds || viewCamera == null || !viewCamera.orthographic)
            return requested;

        // First keep the visible camera rectangle within the overall painted map.
        requested = ClampToWorldRectangle(requested);

        // Preserve the existing short-distance free camera ONLY in Town.
        // Forests, prologues, and dungeons can be freely inspected all the way to the map edge.
        if (UseTownCameraLimits && !followTarget && target != null && maxFreePanCells > 0f)
        {
            float cellSize = 1f;
            if (mapFloor != null && mapFloor.layoutGrid != null)
            {
                Vector3 gridCellSize = mapFloor.layoutGrid.cellSize;
                cellSize = Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(gridCellSize.x), Mathf.Abs(gridCellSize.y)));
            }

            Vector2 center = new Vector2(target.position.x, target.position.y);
            Vector2 offset = new Vector2(requested.x, requested.y) - center;
            offset = Vector2.ClampMagnitude(offset, maxFreePanCells * cellSize);
            requested.x = center.x + offset.x;
            requested.y = center.y + offset.y;
            requested = ClampToWorldRectangle(requested);
        }

        return requested;
    }

    private Vector3 ClampToWorldRectangle(Vector3 requested)
    {
        float halfHeight = viewCamera.orthographicSize;
        float halfWidth = halfHeight * viewCamera.aspect;
        // In Town keep the original strict rectangle clamp.
        // Everywhere else allow modest overpan at edges; the map stays the main part of the view,
        // but the player can slide a floor edge away from the HUD instead of getting stuck.
        float marginX = UseTownCameraLimits ? 0f : 2f * halfWidth * horizontalEdgeOverpan;
        float marginY = UseTownCameraLimits ? 0f : 2f * halfHeight * verticalEdgeOverpan;
        float xMin = mapMin.x + halfWidth - marginX;
        float xMax = mapMax.x - halfWidth + marginX;
        float yMin = mapMin.y + halfHeight - marginY;
        float yMax = mapMax.y - halfHeight + marginY;

        // If the map is smaller than the viewport, center the map on that axis.
        requested.x = xMin > xMax ? (mapMin.x + mapMax.x) * 0.5f : Mathf.Clamp(requested.x, xMin, xMax);
        requested.y = yMin > yMax ? (mapMin.y + mapMax.y) * 0.5f : Mathf.Clamp(requested.y, yMin, yMax);
        return requested;
    }

    private Vector3 GetFollowPosition()
    {
        Vector3 position = new Vector3(target.position.x, target.position.y, transform.position.z);
        if (!UseTownCameraLimits && viewCamera != null && viewCamera.orthographic)
            position.y -= viewCamera.orthographicSize * 2f * followScreenLift;
        return position;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        RefreshMapBounds();
        SnapToTarget();
    }

    public void ReturnToPlayer()
    {
        StopEdgeScrolling();
        edgeScrollNeedsReentry = true;
        if (followTarget)
            return;

        followTarget = true;
        velocity = Vector3.zero;
    }

    private void SnapToTarget()
    {
        StopShake();
        StopEdgeScrolling();
        edgeScrollNeedsReentry = false;
        if (target == null)
            return;

        transform.position = ConstrainCameraPosition(GetFollowPosition());
        velocity = Vector3.zero;
    }
}
