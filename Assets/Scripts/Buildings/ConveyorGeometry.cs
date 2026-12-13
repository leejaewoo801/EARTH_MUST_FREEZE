using UnityEngine;

/// <summary>Uses the same centreline for the belt surface and the moving item.</summary>
public sealed class ConveyorGeometry : MonoBehaviour
{
    private Mesh mesh;
    private MeshRenderer beltRenderer;
    private Transform arrow;
    private Quaternion arrowRotation;
    private GridDirection lastInput;
    private GridDirection lastOutput;
    private float lastCellSize;
    private bool configured;

    public void Configure(GridDirection localInput, GridDirection localOutput, float cellSize)
    {
        if (configured && localInput == lastInput && localOutput == lastOutput &&
            Mathf.Approximately(lastCellSize, cellSize))
            return;

        if (mesh == null)
        {
            Transform source = transform.Find("Model/Belt");
            MeshRenderer sourceRenderer = source != null ? source.GetComponent<MeshRenderer>() : null;
            GameObject surface = new GameObject("ConveyorSurface", typeof(MeshFilter), typeof(MeshRenderer));
            surface.transform.SetParent(transform, false);
            mesh = new Mesh { name = "Conveyor Surface" };
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            beltRenderer = surface.GetComponent<MeshRenderer>();
            if (sourceRenderer != null)
            {
                beltRenderer.sharedMaterials = sourceRenderer.sharedMaterials;
                sourceRenderer.enabled = false;
                foreach (Collider collider in source.GetComponents<Collider>())
                    collider.enabled = false;
            }
            arrow = transform.Find("Model/Arrow");
            if (arrow != null)
                arrowRotation = arrow.localRotation;
        }

        lastInput = localInput;
        lastOutput = localOutput;
        lastCellSize = cellSize;
        configured = true;
        BuildMesh(localInput, localOutput, cellSize);

        if (arrow != null)
        {
            arrow.localPosition = Evaluate(localInput, localOutput, 0.5f, cellSize, 0.46f * cellSize);
            Vector3 tangent = EvaluateTangent(localInput, localOutput, 0.5f);
            arrow.localRotation = Quaternion.FromToRotation(Vector3.right, tangent.normalized) * arrowRotation;
        }
    }

    public static Vector3 Evaluate(GridDirection input, GridDirection output, float t, float size, float height)
    {
        Vector3 start = ToVector(input) * (size * 0.5f);
        Vector3 end = ToVector(output) * (size * 0.5f);
        Vector3 point = input == GridDirectionUtility.Opposite(output)
            ? Vector3.Lerp(start, end, t)
            : (1f - t) * (1f - t) * start + t * t * end;
        point.y = height;
        return point;
    }

    public static Vector3 ToVector(GridDirection direction)
    {
        GridPosition offset = GridDirectionUtility.ToOffset(direction);
        return new Vector3(offset.x, 0f, offset.z);
    }

    public static Vector3 EvaluateTangent(GridDirection input, GridDirection output, float t)
    {
        if (input == GridDirectionUtility.Opposite(output)) return ToVector(output);
        t = Mathf.Clamp01(t);
        return (-(1f - t) * ToVector(input) + t * ToVector(output)).normalized;
    }

    private void BuildMesh(GridDirection input, GridDirection output, float size)
    {
        int segments = input == GridDirectionUtility.Opposite(output) ? 1 : 12;
        Vector3[] vertices = new Vector3[(segments + 1) * 4];
        Vector2[] uv = new Vector2[vertices.Length];
        int[] triangles = new int[segments * 24 + 12];
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector3 center = Evaluate(input, output, t, size, 0.45f * size);
            Vector3 tangent = EvaluateTangent(input, output, t);
            Vector3 side = Vector3.Cross(tangent.normalized, Vector3.up) * (0.275f * size);
            int v = i * 4;
            vertices[v] = center - side;
            vertices[v + 1] = center + side;
            vertices[v + 2] = center - side - Vector3.up * (0.1f * size);
            vertices[v + 3] = center + side - Vector3.up * (0.1f * size);
            uv[v] = uv[v + 2] = new Vector2(t, 0f);
            uv[v + 1] = uv[v + 3] = new Vector2(t, 1f);
        }

        int cursor = 0;
        for (int i = 0; i < segments; i++)
        {
            int a = i * 4;
            int b = a + 4;
            Quad(triangles, ref cursor, a, b, b + 1, a + 1);
            Quad(triangles, ref cursor, a + 2, a + 3, b + 3, b + 2);
            Quad(triangles, ref cursor, a, a + 2, b + 2, b);
            Quad(triangles, ref cursor, a + 1, b + 1, b + 3, a + 3);
        }
        Quad(triangles, ref cursor, 0, 1, 3, 2);
        int last = segments * 4;
        Quad(triangles, ref cursor, last, last + 2, last + 3, last + 1);
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    private static void Quad(int[] indices, ref int cursor, int a, int b, int c, int d)
    {
        indices[cursor++] = a; indices[cursor++] = c; indices[cursor++] = b;
        indices[cursor++] = a; indices[cursor++] = d; indices[cursor++] = c;
    }

    private void OnDestroy()
    {
        if (mesh != null)
            Destroy(mesh);
    }
}
