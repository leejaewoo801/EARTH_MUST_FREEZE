using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Draws an expanded back-face shell without changing any building material or mesh.</summary>
public sealed class BuildingSelectionOutline : MonoBehaviour
{
    private readonly List<GameObject> shells = new();
    private readonly List<Mesh> meshes = new();
    private Material selectionMaterial;
    private Material outputMaterial;
    private MeshRenderer highlighted;
    public int ShellCount => shells.Count;

    public void Show(BuildingInstance building, Material material)
    {
        Clear();
        if (building == null || material == null) return;
        selectionMaterial = material;
        foreach (MeshFilter source in building.GetComponentsInChildren<MeshFilter>())
        {
            if (source.sharedMesh == null || !source.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled)
                continue;
            // Item visuals are transient contents, rather than part of the selected building.
            if (source.GetComponentInParent<Conveyor>() != null && IsItemVisual(source.transform, building.transform))
                continue;
            Mesh mesh = Instantiate(source.sharedMesh);
            mesh.name = "Selection shell (runtime)";
            if (mesh.isReadable)
            {
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                if (normals.Length == vertices.Length)
                {
                    var smooth = new Dictionary<Vector3, Vector3>();
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        smooth.TryGetValue(vertices[i], out Vector3 normal);
                        smooth[vertices[i]] = normal + normals[i];
                    }
                    for (int i = 0; i < vertices.Length; i++) normals[i] = smooth[vertices[i]].normalized;
                    mesh.normals = normals;
                }
            }
            meshes.Add(mesh);
            var shell = new GameObject("Selection Outline", typeof(MeshFilter), typeof(MeshRenderer));
            shell.layer = source.gameObject.layer;
            shell.transform.SetParent(source.transform, false);
            shell.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer outline = shell.GetComponent<MeshRenderer>();
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            outline.sharedMaterials = materials;
            outline.shadowCastingMode = ShadowCastingMode.Off;
            outline.receiveShadows = false;
            outline.lightProbeUsage = LightProbeUsage.Off;
            outline.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shells.Add(shell);
        }
    }

    public void HighlightOutput(Transform output)
    {
        if (highlighted != null) highlighted.sharedMaterial = selectionMaterial;
        highlighted = null;
        if (output == null) return;

        foreach (GameObject shell in shells)
        {
            if (shell == null || shell.transform.parent != output) continue;
            // 반대쪽에 가려진 출력도 보이도록 해당 모델의 선택 메시만 덧그린다.
            if (outputMaterial == null)
            {
                outputMaterial = new Material(selectionMaterial) { renderQueue = (int)RenderQueue.Overlay };
                outputMaterial.SetFloat("_ZTest", (float)CompareFunction.Always);
                outputMaterial.SetColor("_OutlineColor", new Color(1f, 0.72f, 0.08f));
                outputMaterial.SetFloat("_OutlineWidth", 4f);
            }
            highlighted = shell.GetComponent<MeshRenderer>();
            highlighted.sharedMaterial = outputMaterial;
            break;
        }
    }

    private static bool IsItemVisual(Transform child, Transform root)
    {
        for (Transform t = child; t != null && t != root; t = t.parent)
            if (t.name == "ItemVisual" || t.name == "VisualParent") return true;
        return false;
    }

    public void Clear()
    {
        highlighted = null;
        if (outputMaterial != null) Destroy(outputMaterial);
        outputMaterial = null;
        foreach (GameObject shell in shells)
            if (shell != null) { shell.SetActive(false); Destroy(shell); }
        foreach (Mesh mesh in meshes) if (mesh != null) Destroy(mesh);
        shells.Clear();
        meshes.Clear();
    }

    private void OnDisable() => Clear();
}
