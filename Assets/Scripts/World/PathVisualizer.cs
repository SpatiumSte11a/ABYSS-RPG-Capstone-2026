using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Abyss.UI
{
    [DefaultExecutionOrder(-10)]
    public sealed class PathVisualizer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private Transform dotRoot;
        [Tooltip("점 하나의 프리팹 (Assets/Prefabs/PathDot.prefab). 그림·그리는 순서·머티리얼은 프리팹에서, 크기·색·간격은 아래 값으로 정한다")]
        [SerializeField] private SpriteRenderer dotPrefab;
        [Header("Dots (world units)")]
        [SerializeField, Min(.02f)] private float spacing = .18f;
        [SerializeField, Min(.01f)] private float size = .045f;
        [SerializeField] private Color color = Color.white;
        [SerializeField, Range(0, 1)] private float combatOpacity = .35f;
        [SerializeField, Min(0)] private float destinationGap = .45f;
        [SerializeField, Min(.1f)] private float revealSpeed = 12f;
        private readonly List<SpriteRenderer> pool = new();
        private readonly List<Vector3> points = new();
        private List<Vector3Int> previewPath = new();
        private Vector3Int lastHover, lastCell;
        private float nextPreview, revealStarted;
        private bool hasHover, rejectedClick, wasMoving;
        public bool HasDestination { get; private set; }
        public Vector3 Destination { get; private set; }
        public bool HasHoveredCell { get; private set; }
        public Vector3Int HoveredCell { get; private set; }

        private void Awake()
        {
            if (player != null && dotRoot != null && dotPrefab != null && dotPrefab.sprite != null) return;
            Debug.LogError("PathVisualizer: assign Player, Dot Root and Dot Prefab (with a sprite).", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (player != null) player.MousePathSelected += OnPathSelected;
        }

        private void OnPathSelected(bool accepted)
        {
            rejectedClick = !accepted;
            if (accepted) revealStarted = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            HasDestination = false;
            HasHoveredCell = false;
            HideDots();
            if (player == null || !player.isActiveAndEnabled || player.MovementGrid == null) return;
            UpdateHoveredCell();
            if (TurnManager.Instance == null) return;

            points.Clear();
            points.Add(player.transform.position);
            // The tile being traversed has already been removed from the queue.
            AddCell(player.CurrentCell);
            foreach (var cell in player.QueuedPath) AddCell(cell);
            bool moving = points.Count > 1;
            if (!moving)
            {
                if (wasMoving) hasHover = false;
                TryPreview();
            }
            else if (!wasMoving) revealStarted = Time.unscaledTime;
            wasMoving = moving;
            if (points.Count < 2 || rejectedClick) return;

            Destination = points[points.Count - 1];
            HasDestination = true;
            DrawDots();
        }

        // Shared by path preview and wall highlighting, including while moving.
        private void UpdateHoveredCell()
        {
            var camera = player.MovementCamera;
            if (camera == null || Mouse.current == null || AbyssHUD.BlocksGameplayInput) return;
            Vector2 mouse = Mouse.current.position.ReadValue();
            if (!camera.pixelRect.Contains(mouse)) return;
            var world = camera.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -camera.transform.position.z));
            HoveredCell = player.MovementGrid.WorldToCell(world);
            HasHoveredCell = true;
        }

        private void TryPreview()
        {
            if (player.IsActing || !HasHoveredCell || !TurnManager.Instance.CanPlayerAct)
            {
                hasHover = false;
                return;
            }
            var hover = HoveredCell;
            bool changed = !hasHover || hover != lastHover || player.CurrentCell != lastCell;
            if (changed)
            {
                rejectedClick = false;
                revealStarted = Time.unscaledTime;
            }
            if (changed || Time.unscaledTime >= nextPreview)
            {
                previewPath = player.GetMovementPreview(hover);
                lastHover = hover;
                lastCell = player.CurrentCell;
                hasHover = true;
                nextPreview = Time.unscaledTime + .1f;
            }
            // 전투 중에도 클릭하면 경로 끝까지 한 턴에 한 칸씩 걸으므로 전체 경로를 표시한다 (전투 중은 combatOpacity로 흐리게).
            foreach (var cell in previewPath) AddCell(cell);
        }

        private void AddCell(Vector3Int cell)
        {
            var position = player.MovementGrid.GetCellCenterWorld(cell);
            position.z = player.transform.position.z;
            if ((position - points[points.Count - 1]).sqrMagnitude > .000001f) points.Add(position);
        }

        private void DrawDots()
        {
            var tint = color;
            if (TurnManager.Instance.IsInCombat) tint.a *= combatOpacity;
            float length = 0;
            for (int i = 1; i < points.Count; i++) length += Vector3.Distance(points[i - 1], points[i]);
            float step = Mathf.Max(.02f, spacing);
            float revealed = (Time.unscaledTime - revealStarted) * Mathf.Max(.1f, revealSpeed);
            // Destination-anchored spacing keeps remaining dots stationary as the player moves.
            float distance = Mathf.Max(destinationGap, size);
            float segmentStart = 0;
            int segment = points.Count - 1;
            int used = 0;
            while (distance < length - size)
            {
                float segmentLength = Vector3.Distance(points[segment], points[segment - 1]);
                if (distance > segmentStart + segmentLength && segment > 1)
                {
                    segmentStart += segmentLength;
                    segment--;
                    continue;
                }
                if (length - distance <= revealed)
                {
                    var dot = GetDot(used++);
                    dot.transform.position = Vector3.Lerp(points[segment], points[segment - 1],
                        (distance - segmentStart) / segmentLength);
                    var scale = dotRoot.lossyScale;
                    var spriteSize = dotPrefab.sprite.bounds.size;
                    dot.transform.localScale = new Vector3(size / spriteSize.x / Mathf.Abs(scale.x),
                        size / spriteSize.y / Mathf.Abs(scale.y), 1);
                    dot.color = tint;
                    dot.enabled = true;
                }
                distance += step;
            }
        }

        private SpriteRenderer GetDot(int index)
        {
            if (index < pool.Count) return pool[index];
            var dot = Instantiate(dotPrefab, dotRoot);
            pool.Add(dot);
            return dot;
        }

        private void HideDots()
        {
            foreach (var dot in pool) dot.enabled = false;
        }

        private void OnDisable()
        {
            if (player != null) player.MousePathSelected -= OnPathSelected;
            HasDestination = false;
            HasHoveredCell = false;
            hasHover = false;
            wasMoving = false;
            HideDots();
        }

        private void OnDestroy()
        {
            foreach (var dot in pool) if (dot != null) Destroy(dot.gameObject);
        }
    }
}
