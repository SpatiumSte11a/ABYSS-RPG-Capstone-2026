using System.Collections.Generic;
using UnityEngine;

namespace Abyss.UI
{
    public sealed class PathTileHighlight : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private MeshFilter overlay;
        private Mesh mesh;
        private readonly List<Vector3Int> cells = new();
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector2> uv = new();
        private readonly List<int> triangles = new();

        private void Awake()
        {
            if (player == null || overlay == null)
            {
                Debug.LogError("PathTileHighlight: assign Player and Overlay in the Inspector.", this);
                enabled = false;
                return;
            }
            mesh = new Mesh { name = "Remaining path tiles" };
            mesh.MarkDynamic();
            overlay.sharedMesh = mesh;
        }

        private void LateUpdate()
        {
            mesh.Clear();
            if (player == null || !player.isActiveAndEnabled || player.MovementGrid == null) return;
            Grid grid = player.MovementGrid;
            cells.Clear();
            Vector3 current = grid.GetCellCenterWorld(player.CurrentCell);
            current.z = player.transform.position.z;
            if ((current - player.transform.position).sqrMagnitude > .000001f)
                cells.Add(player.CurrentCell);
            foreach (Vector3Int cell in player.QueuedPath)
                cells.Add(cell);

            vertices.Clear();
            uv.Clear();
            triangles.Clear();
            // 마지막 칸은 DestinationHighlight가 더 밝게 표시합니다.
            for (int i = 0; i < cells.Count - 1; i++)
            {
                Vector3 center = grid.GetCellCenterWorld(cells[i]);
                center.z = player.transform.position.z;
                Vector3 x = grid.transform.TransformVector(Vector3.right * grid.cellSize.x * .5f);
                Vector3 y = grid.transform.TransformVector(Vector3.up * grid.cellSize.y * .5f);
                int start = vertices.Count;
                vertices.Add(overlay.transform.InverseTransformPoint(center - x - y));
                vertices.Add(overlay.transform.InverseTransformPoint(center + x - y));
                vertices.Add(overlay.transform.InverseTransformPoint(center + x + y));
                vertices.Add(overlay.transform.InverseTransformPoint(center - x + y));
                uv.Add(Vector2.zero);
                uv.Add(Vector2.right);
                uv.Add(Vector2.one);
                uv.Add(Vector2.up);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        private void OnDisable()
        {
            if (mesh != null) mesh.Clear();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
