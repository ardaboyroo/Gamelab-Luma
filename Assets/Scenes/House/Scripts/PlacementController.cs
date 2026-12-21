using System;
using UnityEngine;

/// Holds the "ghost" while the player is positioning furniture, and the current selection
/// when they tap a piece that is already placed.
/// Driven by the UI: Begin(item), MoveToScreenPoint(), Rotate(), Confirm(), Cancel(),
/// TapSelect(), MoveSelected(), RemoveSelected(), Deselect().
public class PlacementController : MonoBehaviour
{
    public GridManager grid;
    public GridManager[] wallGrids = Array.Empty<GridManager>();
    GridManager activeGrid;
    GridManager moveGrid;
    public Camera cam;                         // leave empty to use Camera.main

    public event Action<bool> PlacementChanged;   // true = a ghost is active
    public event Action<bool> ValidityChanged;    // true = ghost is on free cells
    public event Action<bool> SelectionChanged;   // true = a placed piece is selected
    public event Action<FurnitureData> Placed;    // a NEW piece was placed (not fired when moving an existing one)

    public bool IsPlacing => current != null;
    public bool HasSelection => selected != null;

    FurnitureData current;
    GameObject ghost;
    Vector2Int origin;
    int rotation;
    bool valid;

    PlacedFurniture selected;

    // When an existing piece is being moved we remember where it came from,
    // so Cancel can put it back exactly as it was.
    bool moving;
    FurnitureData moveData;
    Vector2Int moveOrigin;
    int moveRotation;

    Vector2Int Size => GridManager.RotatedSize(current.size, rotation);

    void Awake() { if (!cam) cam = Camera.main; }

    // ---------- placing ----------
    public void Begin(FurnitureData data)
    {
        if (data == null || data.prefab == null) return;
        Cancel();       // drop any ghost (and put a half-moved piece back)
        Deselect();
        activeGrid = grid;
        if (data.surface == FurnitureSurface.Wall)
        {
            activeGrid = Array.Find(wallGrids, g => g && g.SurfaceVisible);
            if (!activeGrid) return;
        }
        StartGhost(data, 0, null);
    }

    void StartGhost(FurnitureData data, int startRotation, Vector2Int? startOrigin)
    {
        current = data;
        rotation = startRotation;
        ghost = Instantiate(data.prefab);
        foreach (var c in ghost.GetComponentsInChildren<Collider>()) c.enabled = false;

        var s = Size;
        origin = startOrigin ?? new Vector2Int((activeGrid.width - s.x) / 2, (activeGrid.height - s.y) / 2);
        SetWallCellsVisible(data.surface == FurnitureSurface.Wall);
        Refresh();
        PlacementChanged?.Invoke(true);
    }

    /// Call with a screen position in pixels (origin bottom-left, like Input.mousePosition).
    public void MoveToScreenPoint(Vector2 screen)
    {
        if (!IsPlacing) return;
        Ray ray = cam.ScreenPointToRay(screen);
        if (current.surface == FurnitureSurface.Wall)
        {
            GridManager hitGrid = null;
            float nearest = float.PositiveInfinity;
            foreach (var wall in wallGrids)
            {
                if (!wall || !wall.SurfaceVisible || Vector3.Dot(ray.direction, wall.Normal) >= 0) continue;
                var wallPlane = new Plane(wall.Normal, wall.transform.position);
                if (!wallPlane.Raycast(ray, out float distance) || distance >= nearest) continue;
                if (!wall.InBounds(wall.WorldToCell(ray.GetPoint(distance)))) continue;
                nearest = distance;
                hitGrid = wall;
            }
            if (!hitGrid)
            {
                valid = false;
                ghost.SetActive(false);
                activeGrid.ClearPreview();
                ValidityChanged?.Invoke(false);
                return;
            }
            activeGrid.ClearPreview();
            activeGrid = hitGrid;
        }
        var plane = new Plane(activeGrid.Normal, activeGrid.transform.position);
        if (!plane.Raycast(ray, out float dist)) return;

        Vector2Int cell = activeGrid.WorldToCell(ray.GetPoint(dist));
        var s = Size;
        origin = ClampOrigin(cell - new Vector2Int(s.x / 2, s.y / 2));   // footprint centered on the finger
        Refresh();
    }

    public void Rotate()
    {
        if (!IsPlacing) return;
        rotation = (rotation + 1) % 4;
        origin = ClampOrigin(origin);
        Refresh();
    }

    public bool Confirm()
    {
        if (!IsPlacing || !valid) return false;
        if (!activeGrid.SurfaceVisible || activeGrid.Place(current, origin, rotation) == null) return false;
        bool wasMove = moving;
        FurnitureData placedData = current;
        moving = false;
        End();
        if (!wasMove) Placed?.Invoke(placedData);
        return true;
    }

    public void Cancel()
    {
        if (!IsPlacing) return;
        if (moving)
        {
            moveGrid.Place(moveData, moveOrigin, moveRotation);   // back where it was
            moving = false;
        }
        End();
    }

    // ---------- selecting placed furniture ----------
    /// Call with a screen position in pixels. Tapping a piece selects it, tapping empty space deselects.
    public void TapSelect(Vector2 screen)
    {
        if (IsPlacing) return;
        var hit = Pick(screen);
        if (hit == null) { Deselect(); return; }
        if (hit == selected) return;

        if (selected != null) selected.grid.ClearPreview();
        selected = hit;
        SetWallCellsVisible(hit.data.surface == FurnitureSurface.Wall);
        hit.grid.ShowHighlight(hit);
        SelectionChanged?.Invoke(true);
    }

    public void Deselect()
    {
        if (selected == null) return;
        selected.grid.ClearPreview();
        selected = null;
        SetWallCellsVisible(false);
        SelectionChanged?.Invoke(false);
    }

    /// Picks the selected piece up and turns it into the ghost, starting where it stood.
    public void MoveSelected()
    {
        if (selected == null) return;
        var p = selected;
        Deselect();

        moveData = p.data;
        moveOrigin = p.origin;
        moveRotation = p.rotation;
        moveGrid = p.grid;
        activeGrid = p.grid;
        moving = true;

        p.grid.Remove(p);
        StartGhost(p.data, p.rotation, p.origin);
    }

    public void RemoveSelected()
    {
        if (selected == null) return;
        var p = selected;
        Deselect();
        p.grid.Remove(p);
    }

    PlacedFurniture Pick(Vector2 screen)
    {
        Ray ray = cam.ScreenPointToRay(screen);

        // 1) colliders: first piece of furniture along the ray (walls etc. are skipped)
        var hits = Physics.RaycastAll(ray, 200f);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            var handle = h.collider.GetComponentInParent<FurnitureHandle>();
            if (handle != null && handle.placed.grid.SurfaceVisible) return handle.placed;
        }

        // 2) fallback for prefabs without colliders: whatever stands on the tapped floor cell
        var plane = new Plane(Vector3.up, grid.transform.position);
        if (plane.Raycast(ray, out float d)) return grid.GetAt(grid.WorldToCell(ray.GetPoint(d)));
        return null;
    }

    // ---------- internals ----------
    Vector2Int ClampOrigin(Vector2Int o)
    {
        var s = Size;
        return new Vector2Int(Mathf.Clamp(o.x, 0, Mathf.Max(0, activeGrid.width - s.x)), Mathf.Clamp(o.y, 0, Mathf.Max(0, activeGrid.height - s.y)));
    }

    void Refresh()
    {
        var s = Size;
        valid = activeGrid.SurfaceVisible && activeGrid.CanPlace(origin, s);
        ghost.SetActive(activeGrid.SurfaceVisible);
        ghost.transform.SetPositionAndRotation(activeGrid.FootprintCenter(origin, s), activeGrid.PlacementRotation(rotation));
        activeGrid.ShowPreview(origin, s, valid);
        ValidityChanged?.Invoke(valid);
    }

    void End()
    {
        if (current == null) return;
        if (ghost) Destroy(ghost);
        activeGrid.ClearPreview();
        SetWallCellsVisible(false);
        current = null;
        ghost = null;
        PlacementChanged?.Invoke(false);
    }

    void SetWallCellsVisible(bool visible)
    {
        foreach (var wall in wallGrids) if (wall) wall.SetCellsVisible(visible);
    }

    void LateUpdate()
    {
        if (IsPlacing && current.surface == FurnitureSurface.Wall && !activeGrid.SurfaceVisible)
        {
            valid = false;
            ghost.SetActive(false);
            ValidityChanged?.Invoke(false);
        }
    }
}
