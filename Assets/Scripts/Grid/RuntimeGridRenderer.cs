using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class RuntimeGridRenderer : MonoBehaviour
{
    [SerializeField] private GridSystem gridSystem;
    [SerializeField] private float lineWidth = 0.025f;
    [SerializeField] private float lineHeight = 0.015f;

    [SerializeField, Tooltip("그리드 크기에 맞출 단위 큐브 바닥")] private Transform ground;

    private Mesh gridMesh;
    private MaterialPropertyBlock demolitionColors;

    public void SetDemolitionMode(bool active)
    {
        if (active && demolitionColors == null)
        {
            demolitionColors = new MaterialPropertyBlock();
            demolitionColors.SetColor("_BaseColor", Color.red);
        }
        GetComponent<MeshRenderer>().SetPropertyBlock(active ? demolitionColors : null);
    }

    private void Awake()
    {
        if (gridSystem == null)
        {
            Debug.LogError("GridSystem이 지정되지 않았습니다.", this);
            return;
        }

        float cellSize = gridSystem.CellSize;
        float width = gridSystem.Width * cellSize;
        float height = gridSystem.Height * cellSize;
        Vector3 corner = gridSystem.GetWorldPosition(new GridPosition(gridSystem.MinX, gridSystem.MinZ));
        if (ground != null)
        {
            float thickness = ground.localScale.y;
            ground.localScale = new Vector3(width, thickness, height);
            ground.position = corner + new Vector3(width, -thickness, height) * 0.5f;
        }

        // 그리드 오브젝트의 위치와 무관하게 월드 좌표로 선을 계산한다.
        corner.y = transform.position.y + lineHeight;
        List<Vector3> vertices = new();
        List<int> triangles = new();
        for (int x = 0; x <= gridSystem.Width; x++)
        {
            Vector3 start = corner + Vector3.right * (x * cellSize);
            AddLine(vertices, triangles, start, start + Vector3.forward * height);
        }
        for (int z = 0; z <= gridSystem.Height; z++)
        {
            Vector3 start = corner + Vector3.forward * (z * cellSize);
            AddLine(vertices, triangles, start, start + Vector3.right * width);
        }

        for (int i = 0; i < vertices.Count; i++)
            vertices[i] = transform.InverseTransformPoint(vertices[i]);

        gridMesh = new Mesh { name = "RuntimeGridMesh" };
        if (vertices.Count > ushort.MaxValue)
            gridMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        gridMesh.SetVertices(vertices);
        gridMesh.SetTriangles(triangles, 0);
        GetComponent<MeshFilter>().sharedMesh = gridMesh;
    }

    private void AddLine(List<Vector3> vertices, List<int> triangles, Vector3 start, Vector3 end)
    {
        Vector3 direction = (end - start).normalized;

        Vector3 side = Vector3.Cross(Vector3.up, direction) * (lineWidth * 0.5f);

        int index = vertices.Count;

        vertices.Add(start - side);
        vertices.Add(start + side);
        vertices.Add(end - side);
        vertices.Add(end + side);

        triangles.Add(index);
        triangles.Add(index + 2);
        triangles.Add(index + 1);

        triangles.Add(index + 2);
        triangles.Add(index + 3);
        triangles.Add(index + 1);
    }

    private void OnDestroy()
    {
        if (gridMesh != null)
            Destroy(gridMesh);
    }
}
