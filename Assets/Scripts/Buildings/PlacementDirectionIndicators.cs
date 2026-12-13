using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Flat floor triangles. Input points inward; output points outward.</summary>
public sealed class PlacementDirectionIndicators : MonoBehaviour
{
    private Transform[] markers;
    private MeshRenderer[] renderers;
    private Mesh mesh;
    private Material inputMaterial;
    private Material outputMaterial;
    private Material blockedMaterial;

    public void Initialize(Material template, int count)
    {
        // 건물 선택 시 한 번만 생성하고 회전할 때는 위치와 방향만 바꾼다.
        markers = new Transform[count];
        renderers = new MeshRenderer[count];
        if (count == 0) return;
        mesh = new Mesh { name = "Placement Direction Triangle" };
        mesh.vertices = new[] { new Vector3(-0.2f, 0f, -0.2f), new Vector3(-0.2f, 0f, 0.2f), new Vector3(0.2f, 0f, 0f) };
        mesh.triangles = new[] { 0, 1, 2 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        inputMaterial = CreateMaterial(template, new Color(0.1f, 0.85f, 1f, 1f));
        outputMaterial = CreateMaterial(template, new Color(1f, 0.65f, 0.08f, 1f));
        blockedMaterial = CreateMaterial(template, new Color(1f, 0.15f, 0.15f, 1f));
        for (int i = 0; i < markers.Length; i++)
        {
            GameObject marker = new GameObject("Port Direction", typeof(MeshFilter), typeof(MeshRenderer));
            marker.transform.SetParent(transform, false);
            marker.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderers[i] = marker.GetComponent<MeshRenderer>();
            renderers[i].shadowCastingMode = ShadowCastingMode.Off;
            renderers[i].receiveShadows = false;
            markers[i] = marker.transform;
            marker.SetActive(false);
        }
    }

    public void Hide()
    {
        foreach (Transform marker in markers)
            if (marker != null)
                marker.gameObject.SetActive(false);
    }

    public void ShowBuilding(GridSystem grid, BuildingDefinition definition, GridPosition origin, int steps, bool valid)
    {
        int index = 0;
        for (int i = 0; i < definition.InputPorts.Count; i++)
            Show(index++, grid, definition.InputPorts[i].Resolve(origin, definition.Size, steps), true, valid);
        for (int i = 0; i < definition.OutputPorts.Count; i++)
            Show(index++, grid, definition.OutputPorts[i].Resolve(origin, definition.Size, steps), false, valid);
    }

    public void Show(int index, GridSystem grid, PlacedBuildingPort port, bool input, bool valid)
    {
        Vector3 outward = ConveyorGeometry.ToVector(port.Direction);
        Transform marker = markers[index];
        marker.position = grid.GetCellCenterWorldPosition(port.Cell) + outward * (grid.CellSize * 0.73f) + Vector3.up * 0.065f;
        marker.rotation = Quaternion.FromToRotation(Vector3.right, input ? -outward : outward);
        marker.localScale = Vector3.one * grid.CellSize;
        renderers[index].sharedMaterial = !valid ? blockedMaterial : input ? inputMaterial : outputMaterial;
        marker.gameObject.SetActive(true);
    }

    private static Material CreateMaterial(Material template, Color color)
    {
        Material material = template != null
            ? new Material(template)
            : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.name = "Placement Port";
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 0.5f);
        }
        return material;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (inputMaterial != null) Destroy(inputMaterial);
        if (outputMaterial != null) Destroy(outputMaterial);
        if (blockedMaterial != null) Destroy(blockedMaterial);
    }
}
