using UnityEngine;
using UnityEngine.Rendering;

// 지면에 평행한 삼각형과 동일한 평면에서 판정한다. 높은 엘리베이터 뒤쪽도 클릭 가능하다.
public sealed class CargoPipeButtons : MonoBehaviour
{
    private readonly MeshRenderer[] buttons = new MeshRenderer[4];
    private Mesh triangle;
    private Material normal;
    private Material highlight;
    public BuildingInstance Source { get; private set; }

    public void Initialize(Shader shader)
    {
        triangle = new Mesh { name = "Cargo direction" };
        triangle.vertices = new[] { new Vector3(-0.5f, 0, -0.55f), new Vector3(-0.5f, 0, 0.55f), new Vector3(0.5f, 0, 0) };
        triangle.uv = new[] { Vector2.right, Vector2.up, Vector2.zero };
        triangle.triangles = new[] { 0, 1, 2 };
        normal = new Material(shader);
        highlight = new Material(shader);
        highlight.SetColor("_Tint", new Color(1f, 0.65f, 0.08f));
        for (int i = 0; i < 4; i++)
        {
            var marker = new GameObject(((GridDirection)i).ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            marker.transform.SetParent(transform, false);
            marker.GetComponent<MeshFilter>().sharedMesh = triangle;
            buttons[i] = marker.GetComponent<MeshRenderer>();
            buttons[i].shadowCastingMode = ShadowCastingMode.Off;
            buttons[i].receiveShadows = false;
        }
    }

    public void Show(BuildingInstance source)
    {
        Source = source;
        gameObject.SetActive(true);
        float cell = source.GridSystem.CellSize;
        source.TryGetComponent(out CargoPipe pipe);
        for (int i = 0; i < 4; i++)
        {
            var direction = (GridDirection)i;
            var marker = buttons[i];
            marker.gameObject.SetActive(!CargoPipePath.Connected(source, direction));
            float width = pipe == null ? source.Size.x :
                (pipe.Shape & CargoPipe.Bit(direction)) != 0 ? CargoPipe.Length : CargoPipe.Width;
            var rotation = Quaternion.Euler(0, i * 90f, 0);
            var position = source.transform.position + rotation * Vector3.right * ((width * 0.5f + 1.4f) * cell);
            marker.transform.SetPositionAndRotation(position + Vector3.up * 0.22f, rotation);
            marker.transform.localScale = Vector3.one * (2.05f * cell);
            marker.sharedMaterial = normal;
        }
    }

    public bool Hover(Ray ray, out GridDirection direction)
    {
        direction = default;
        bool hit = false;
        for (int i = 0; i < 4; i++)
        {
            var marker = buttons[i];
            if (!marker.gameObject.activeSelf) continue;
            var t = marker.transform;
            var plane = new Plane(Vector3.up, t.position);
            marker.sharedMaterial = normal;
            if (!plane.Raycast(ray, out float distance)) continue;
            var p = t.InverseTransformPoint(ray.GetPoint(distance));
            if (p.x < -0.55f || p.x > 0.55f || Mathf.Abs(p.z) > (0.55f - p.x) * 0.55f + 0.04f) continue;
            marker.sharedMaterial = highlight;
            direction = (GridDirection)i;
            hit = true;
        }
        return hit;
    }

    private void OnDestroy()
    {
        Destroy(triangle);
        Destroy(normal);
        Destroy(highlight);
    }
}
