using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 일반 선택은 건설, 철거, 파이프 연결 입력과 분리한다.
internal sealed class BuildingSelectionUI
{
    private readonly BuildingDetailsUI owner;
    private readonly BuildingPlacementManager placement;
    private readonly GridMouseSelector selector;
    private readonly BuildingSelectionOutline outline;
    private readonly Material material;
    private readonly List<BuildingInstance> selected = new();
    private readonly RectTransform root, menu;
    private readonly Image marquee;
    private readonly Image[] edges;
    private readonly TMP_Text menuTitle, detailsLabel, moveLabel;
    private readonly Button detailsButton, moveButton;
    private BuildingInstance contextTarget, previousClick;
    private Vector2 press, previousPoint;
    private float previousTime;
    private bool pending, dragging, rightPressed;

    public IReadOnlyList<BuildingInstance> Selected => selected;
    public bool HasSelection => selected.Count != 0 || pending || menu.gameObject.activeSelf;

    public BuildingSelectionUI(BuildingDetailsUI owner, BuildingPlacementManager placement, GridMouseSelector selector,
        BuildingSelectionOutline outline, Material material, TMP_FontAsset font)
    {
        this.owner = owner;
        this.placement = placement;
        this.selector = selector;
        this.outline = outline;
        this.material = material;
        root = (RectTransform)owner.transform;
        marquee = MenuElements.Box(root, "SelectionArea", 0, 0, 0, 0, Color.clear);
        edges = new[] {
            Edge("Top", Vector2.up, Vector2.one), Edge("Bottom", Vector2.zero, Vector2.right),
            Edge("Left", Vector2.zero, Vector2.up), Edge("Right", Vector2.right, Vector2.one)
        };
        marquee.gameObject.SetActive(false);

        var background = MenuElements.Box(root, "BuildingContextMenu", 0, 0, 240, 156, new Color(0, 0, 0, .7f));
        background.raycastTarget = true;
        menu = background.rectTransform;
        float width = menu.rect.width - 12;
        detailsLabel = MenuElements.Choice(menu, font, "Details", "상세", 6, 6, width, 48, 23, OpenDetails, true);
        detailsButton = detailsLabel.GetComponentInParent<Button>();
        var colors = detailsButton.colors;
        colors.disabledColor = Color.clear;
        detailsButton.colors = colors;
        moveLabel = MenuElements.Choice(menu, font, "Move", "옮기기", 6, 54, width, 48, 23, Move, true);
        moveButton = moveLabel.GetComponentInParent<Button>();
        moveButton.colors = colors;
        MenuElements.Choice(menu, font, "Demolish", "철거", 6, 102, width, 48, 23, Demolish, true)
            .color = new Color32(255, 82, 82, 255);
        menuTitle = MenuElements.AddContextTitle(menu, font);
        menu.gameObject.SetActive(false);
    }

    private Image Edge(string name, Vector2 from, Vector2 to)
    {
        var edge = MenuElements.Box(marquee.transform, name, 0, 0, 0, 0, Color.white);
        var rect = edge.rectTransform;
        rect.anchorMin = rect.pivot = from;
        rect.anchorMax = to;
        rect.sizeDelta = from.x == to.x ? new Vector2(2, 0) : new Vector2(0, 2);
        return edge;
    }

    private void OpenDetails()
    {
        if (selected.Count == 1) owner.SelectBuilding(selected[0]);
    }

    private void Move()
    {
        if (!moveButton.interactable) return;
        placement.BeginMove(selected, contextTarget);
        owner.ClearSelection();
    }

    private void Demolish()
    {
        placement.DemolishImmediately(selected);
        owner.ClearSelection();
    }

    private Vector2 Local(Vector2 point)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out var local);
        return local - new Vector2(root.rect.xMin, root.rect.yMax);
    }

    private void OpenMenu(BuildingInstance target, Vector2 point)
    {
        if (!selected.Contains(target)) SelectOnly(target);
        contextTarget = target;
        menuTitle.text = owner.DisplayName(target);
        detailsButton.interactable = selected.Count == 1;
        detailsLabel.color = detailsButton.interactable ? Color.white : Color.gray;
        moveButton.interactable = !selected.Exists(b => !b.CanMove);
        moveLabel.color = moveButton.interactable ? Color.white : Color.gray;
        var local = Local(point);
        local.x += local.x + menu.rect.width + 10 <= root.rect.width ? 10 : -menu.rect.width - 10;
        menu.anchoredPosition = new Vector2(Mathf.Clamp(local.x, 0, Mathf.Max(0, root.rect.width - menu.rect.width)),
            Mathf.Clamp(local.y, Mathf.Min(0, menu.rect.height - root.rect.height), 0));
        menu.gameObject.SetActive(true);
    }

    public void Clear()
    {
        pending = dragging = rightPressed = false;
        previousClick = contextTarget = null;
        selected.Clear();
        marquee.gameObject.SetActive(false);
        menu.gameObject.SetActive(false);
    }

    private void SelectOnly(BuildingInstance building)
    {
        owner.ClearSelection();
        if (building == null) return;
        selected.Add(building);
        outline.Add(building, material);
    }

    private BuildingInstance Hit(Vector2 point) =>
        selector.TryGetBuildingAtScreenPoint(point, out var b) && b.CanSelect && b.GridSystem == selector.Grid ? b : null;

    public void HandleInput(bool shortRightClick)
    {
        if (selected.Exists(b => b == null || !b.CanSelect)) owner.ClearSelection();
        var mouse = Mouse.current;
        if (mouse == null || selector == null) return;
        Vector2 point = mouse.position.ReadValue();
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (mouse.rightButton.wasPressedThisFrame)
        {
            rightPressed = !overUI;
            previousClick = null;
            pending = dragging = false;
            marquee.gameObject.SetActive(false);
        }
        if (mouse.rightButton.wasReleasedThisFrame && rightPressed)
        {
            rightPressed = false;
            if (!shortRightClick || overUI) return;
            var target = Hit(point);
            if (target != null) OpenMenu(target, point);
            else owner.ClearSelection();
            return;
        }

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (overUI)
            {
                previousClick = null;
                if (menu.gameObject.activeSelf && !RectTransformUtility.RectangleContainsScreenPoint(menu, point))
                    menu.gameObject.SetActive(false);
                return;
            }
            menu.gameObject.SetActive(false);
            if (Keyboard.current != null && Keyboard.current.ctrlKey.isPressed)
            {
                previousClick = null;
                if (owner.IsOpen) SelectOnly(owner.SelectedBuilding);
                pending = true;
                press = point;
            }
            else
            {
                var target = Hit(point);
                if (target != null && previousClick == target && Time.unscaledTime - previousTime <= .3f &&
                    (point - previousPoint).sqrMagnitude <= 64f)
                {
                    owner.SelectBuilding(target);
                    return;
                }
                SelectOnly(target);
                previousClick = target;
                previousPoint = point;
                previousTime = Time.unscaledTime;
            }
        }
        if (!pending) return;
        if (!dragging && (point - press).sqrMagnitude >= 25f) dragging = true;
        if (dragging) DrawArea(point);
        if (mouse.leftButton.isPressed) return;
        pending = false;
        marquee.gameObject.SetActive(false);
        if (dragging)
        {
            dragging = false;
            SelectArea(point);
        }
        else
        {
            var target = Hit(press);
            if (target == null) return;
            if (selected.Remove(target))
            {
                outline.Clear();
                foreach (var b in selected) outline.Add(b, material);
            }
            else Add(target);
        }
    }

    private void Add(BuildingInstance building)
    {
        selected.Add(building);
        outline.Add(building, material);
    }

    private void DrawArea(Vector2 point)
    {
        Vector2 a = Local(press), b = Local(point);
        marquee.rectTransform.anchoredPosition = new Vector2(Mathf.Min(a.x, b.x), Mathf.Max(a.y, b.y));
        marquee.rectTransform.sizeDelta = Vector2.Max(a, b) - Vector2.Min(a, b);
        Color color = point.x >= press.x ? new Color32(65, 154, 255, 255) : new Color32(56, 237, 142, 255);
        foreach (var edge in edges) edge.color = color;
        color.a = .16f;
        marquee.color = color;
        marquee.gameObject.SetActive(true);
    }

    private void SelectArea(Vector2 point)
    {
        var area = new Rect(Vector2.Min(point, press), Vector2.Max(point, press) - Vector2.Min(point, press));
        foreach (var b in BuildingInstance.ActiveInstances)
        {
            if (!b.CanSelect || b.GridSystem != selector.Grid || selected.Contains(b)) continue;
            if (MatchesArea(selector.ViewCamera, b, area, point.x < press.x)) Add(b);
        }
    }

    internal static bool MatchesArea(Camera camera, BuildingInstance building, Rect area, bool crossing)
    {
        var grid = building.GridSystem;
        var cells = building.State.Cells;
        if (cells.Count == building.Size.x * building.Size.y)
            return MatchesFootprint(camera, grid, building.Origin, building.Size, area, crossing);

        // 꺾이거나 갈라진 파이프의 빈 모서리는 제외한다. 교차는 한 칸, 포함은 모든 칸이 대상이다.
        foreach (var cell in cells)
        {
            bool match = MatchesFootprint(camera, grid, cell, Vector2Int.one, area, crossing);
            if (crossing && match) return true;
            if (!crossing && !match) return false;
        }
        return !crossing && cells.Count > 0;
    }

    private static bool MatchesFootprint(Camera camera, GridSystem grid, GridPosition origin, Vector2Int size,
        Rect area, bool crossing)
    {
        var corner = grid.GetWorldPosition(origin);
        var x = Vector3.right * (size.x * grid.CellSize);
        var z = Vector3.forward * (size.y * grid.CellSize);
        System.Span<Vector2> points = stackalloc Vector2[4];
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < 4; i++)
        {
            var p = camera.WorldToScreenPoint(corner + (i == 1 || i == 2 ? x : Vector3.zero) + (i >= 2 ? z : Vector3.zero));
            if (p.z <= 0) return false;
            points[i] = p;
            min = Vector2.Min(min, points[i]);
            max = Vector2.Max(max, points[i]);
        }
        if (!crossing) return min.x >= area.xMin && min.y >= area.yMin && max.x <= area.xMax && max.y <= area.yMax;
        if (max.x < area.xMin || max.y < area.yMin || min.x > area.xMax || min.y > area.yMax) return false;
        for (int i = 0; i < 4; i++)
        {
            Vector2 normal = Vector2.Perpendicular(points[(i + 1) % 4] - points[i]);
            if (Vector2.Dot(normal, points[(i + 2) % 4] - points[i]) < 0) normal = -normal;
            float radius = (Mathf.Abs(normal.x) * area.width + Mathf.Abs(normal.y) * area.height) * .5f;
            if (Vector2.Dot(normal, area.center - points[i]) < -radius) return false;
        }
        return true;
    }
}
