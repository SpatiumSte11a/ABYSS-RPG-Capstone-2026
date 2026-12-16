using UnityEngine;

namespace Abyss.UI
{
    public sealed class DestinationHighlight : MonoBehaviour
    {
        [SerializeField] private Color glowColor = new Color(.25f, 1f, .9f, .65f);
        [SerializeField] private Color blockedColor = new Color(1f, .15f, .15f, .85f);
        [SerializeField] private float pulseSpeed = 2.5f;
        [SerializeField, Min(.1f)] private float borderScale = 1.6f;
        [Header("References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private PathVisualizer path;
        [SerializeField, InspectorName("Overlay Renderer")] private MeshRenderer overlay;
        private MaterialPropertyBlock properties;

        private void Awake()
        {
            if (player == null || overlay == null || path == null)
            {
                Debug.LogError("DestinationHighlight: assign Player and Overlay Renderer in the Inspector.", this);
                enabled = false;
                return;
            }
            properties = new MaterialPropertyBlock();
            overlay.enabled = false;
        }

        private void LateUpdate()
        {
            overlay.enabled = false;
            if (path == null || player == null || !player.isActiveAndEnabled || player.MovementGrid == null)
                return;

            Grid grid = player.MovementGrid;
            Vector3 center = path.Destination;
            bool wallHovered = path.HasHoveredCell && player.IsWallTile(path.HoveredCell);
            if (wallHovered)
            {
                center = grid.GetCellCenterWorld(path.HoveredCell);
                center.z = player.transform.position.z;
            }
            if (!wallHovered && !path.HasDestination) return;

            Transform highlightTransform = overlay.transform;
            Vector3 parentScale = highlightTransform.parent != null
                ? highlightTransform.parent.lossyScale : Vector3.one;
            highlightTransform.SetPositionAndRotation(center, grid.transform.rotation);
            highlightTransform.localScale = new Vector3(
                grid.cellSize.x * grid.transform.lossyScale.x * borderScale / parentScale.x,
                grid.cellSize.y * grid.transform.lossyScale.y * borderScale / parentScale.y, 1);

            Color color = wallHovered ? blockedColor : glowColor;
            color.a *= .75f + .25f * Mathf.Sin(Time.time * pulseSpeed);
            properties.SetColor("_Color", color);
            overlay.SetPropertyBlock(properties);
            overlay.enabled = true;
        }

        private void OnDisable()
        {
            if (overlay != null)
                overlay.enabled = false;
        }
    }
}
