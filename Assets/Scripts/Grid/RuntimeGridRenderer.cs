using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class RuntimeGridRenderer : MonoBehaviour
{
    [SerializeField] private GridSystem gridSystem;
    [SerializeField] private float lineWidth = 0.025f;
    [SerializeField] private float lineHeight = 0.015f;

    private Mesh gridMesh;

    private void Awake()
    {
        GenerateGridMesh();
    }

    // 그리드 전체를 하나의 메시로 생성
    private void GenerateGridMesh()
    {
        if (gridSystem == null)
        {
            Debug.LogError("GridSystem이 연결되지 않았습니다.", this);
            return;
        }

        List<Vector3> vertices = new();
        List<int> triangles = new();

        float cellSize = gridSystem.CellSize;
        float width = gridSystem.Width * cellSize;
        float height = gridSystem.Height * cellSize;

        // X 방향 기준 세로선
        for (int x = 0; x <= gridSystem.Width; x++)
        {
            float positionX = x * cellSize;

            AddLine(vertices, triangles, new Vector3(positionX, lineHeight, 0f), new Vector3(positionX, lineHeight, height));
        }

        // Z 방향 기준 가로선
        for (int z = 0; z <= gridSystem.Height; z++)
        {
            float positionZ = z * cellSize;

            AddLine(vertices, triangles, new Vector3(0f, lineHeight, positionZ), new Vector3(width, lineHeight, positionZ));
        }

        gridMesh = new Mesh();
        gridMesh.name = "RuntimeGridMesh";

        gridMesh.SetVertices(vertices);
        gridMesh.SetTriangles(triangles, 0);

        gridMesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = gridMesh;
    }

    // 두 점 사이에 얇은 사각형 선 생성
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
