using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/** Что нарисовать на поле */
public class RuneBoardRenderState {
    public IReadOnlyList<RunePlacedGlyph> placed;
    public IReadOnlyDictionary<string, RuneGlyphDefinition> glyphById;
    public Dictionary<HexCoord, string> occupied = new Dictionary<HexCoord, string>();
    public HashSet<string> selected = new HashSet<string>();
    /** Выделенные руны держат над палитрой, отпустят - и они исчезнут */
    public bool removingSelected;
    /** Руны, которые держат там, где поставить их нельзя */
    public HashSet<string> floating = new HashSet<string>();
    /** Руны, выход которых ведет в соседнюю */
    public HashSet<string> joined = new HashSet<string>();
    /** Руны, которые не попадут в заклинание */
    public HashSet<string> unlinked = new HashSet<string>();
    public string errorPlacementId = string.Empty;
}

/** Силуэт руны до установки */
public class RuneGhost {
    public RuneGlyphDefinition glyph;
    public HexCoord anchor;
    public int rotation;
    public bool canPlace;
}

public class RuneCraftBoardView : MonoBehaviour {
    [SerializeField] private RectTransform cellsRoot;
    [SerializeField] private RuneHexCellButton cellPrefab;
    [SerializeField] private float cellSize = 31f;
    [SerializeField] private RuneUiTheme theme;
    [SerializeField] private Sprite outputTriangleSprite;

    private readonly Dictionary<HexCoord, RuneHexCellButton> _cells = new Dictionary<HexCoord, RuneHexCellButton>();
    private Canvas _canvas;
    private int _radius;
    private RectTransform _bottomPanel;
    /** Место под клетки относительно середины поля */
    private Rect _area;
    private RuneBoardRenderState _renderedState;
    private RuneGhost _renderedGhost;

    public event Action<HexCoord, PointerEventData> CellClicked;
    public event Action<HexCoord, PointerEventData> CellDragStarted;
    public event Action<HexCoord, PointerEventData> CellDragged;
    public event Action<HexCoord, PointerEventData> CellDragEnded;

    /** Поле радиуса radius, а вокруг него бледные клетки до краев родителя и до панели снизу, у которой тот же родитель */
    public void BuildGrid(int radius, RectTransform bottomPanel) {
        _radius = radius;
        _bottomPanel = bottomPanel;
        _area = GetArea();
        ClearGrid();
        // Клетки, контуры и значки лежат слоями: иначе соседняя клетка закрывает контур и стрелку на стыке
        var outerCells = CreateLayer("Outer Cells");
        var cells = CreateLayer("Cells");
        var contours = CreateLayer("Contours");
        var marks = CreateLayer("Marks");
        for (var q = -radius; q <= radius; q++) {
            var minR = Math.Max(-radius, -q - radius);
            var maxR = Math.Min(radius, -q + radius);
            for (var r = minR; r <= maxR; r++) {
                AddCell(new HexCoord(q, r), cells, contours, marks);
            }
        }

        var cellExtents = new Vector2(Mathf.Sqrt(3f) * 0.5f, 1f) * cellSize;
        var min = (_area.min - cellExtents) / cellSize;
        var max = (_area.max + cellExtents) / cellSize;
        for (var r = Mathf.CeilToInt(min.y / 1.5f); r <= Mathf.FloorToInt(max.y / 1.5f); r++) {
            var minQ = Mathf.CeilToInt(min.x / Mathf.Sqrt(3f) - r * 0.5f);
            var maxQ = Mathf.FloorToInt(max.x / Mathf.Sqrt(3f) - r * 0.5f);
            for (var q = minQ; q <= maxQ; q++) {
                var coord = new HexCoord(q, r);
                if (!_cells.ContainsKey(coord))
                    AddCell(coord, outerCells, contours, marks, theme.outerCellOpacity);
            }
        }
    }

    private void Update() {
        // При смене разрешения вокруг поля становится больше или меньше места.
        // С зажатой кнопкой ждем: клетка, за которую тащат руну, должна дожить до конца перетаскивания
        if (_bottomPanel == null || Input.GetMouseButton(0) || GetArea() == _area)
            return;

        BuildGrid(_radius, _bottomPanel);
        if (_renderedState != null)
            Render(_renderedState, _renderedGhost);
    }

    private Rect GetArea() {
        var area = ((RectTransform)cellsRoot.parent).rect;
        area.yMin = _bottomPanel.localPosition.y + _bottomPanel.rect.yMax;
        area.position -= (Vector2)cellsRoot.localPosition + cellsRoot.rect.center;
        return area;
    }

    private void AddCell(
        HexCoord coord,
        RectTransform cells,
        RectTransform contours,
        RectTransform marks,
        float opacity = 1f
    ) {
        var cell = Instantiate(cellPrefab, cells);
        cell.Setup(coord, HandleCellClick, null, HandleCellDragStart, HandleCellDrag, HandleCellDragEnd);
        cell.SetRadius(cellSize);
        ((RectTransform)cell.transform).anchoredPosition = RuneGlyphRenderUtils.ToPlane(coord) * cellSize;
        cell.DetachLayers(contours, marks);
        cell.Fade(theme.card, opacity);
        cell.SetColor(theme.emptyCell);
        _cells[coord] = cell;
    }

    /** Клетка под точкой экрана, в том числе бледная за пределами поля. false, если точка мимо клеток */
    public bool TryGetCell(Vector2 screenPoint, out HexCoord coord) {
        coord = new HexCoord(0, 0);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(cellsRoot, screenPoint, GetEventCamera(), out var point))
            return false;

        point -= cellsRoot.rect.center;
        coord = RuneGlyphRenderUtils.FromPlane(point / cellSize);
        // Крайние клетки заходят под соседние панели
        return _area.Contains(point) && _cells.ContainsKey(coord);
    }

    public void MoveToScreenPoint(RectTransform target, Vector2 screenPoint) {
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(cellsRoot, screenPoint, GetEventCamera(), out var point))
            target.position = point;
    }

    public void Render(RuneBoardRenderState state, RuneGhost ghost) {
        _renderedState = state;
        _renderedGhost = ghost;
        foreach (var pair in _cells) {
            var cell = pair.Value;
            cell.SetIcon(null, string.Empty, Color.white);
            cell.SetOutputMarker(false, 0, Color.white, null);
            if (!state.occupied.ContainsKey(pair.Key)) {
                cell.SetColor(theme.emptyCell);
                cell.SetContour(theme.glyphBorder, null, false);
            }
        }

        for (var i = 0; i < state.placed.Count; i++) {
            var placed = state.placed[i];
            if (!state.glyphById.TryGetValue(placed.glyphId, out var glyph))
                continue;
            if (state.floating.Contains(placed.placementId))
                RenderGhost(new RuneGhost { glyph = glyph, anchor = placed.anchor, rotation = placed.rotation });
            else
                RenderGlyph(state, placed, glyph);
        }

        if (ghost != null)
            RenderGhost(ghost);
    }

    private void RenderGlyph(RuneBoardRenderState state, RunePlacedGlyph placed, RuneGlyphDefinition glyph) {
        var selected = state.selected.Contains(placed.placementId);
        var unlinked = state.unlinked.Contains(placed.placementId);
        var fill = theme.GetColor(glyph);
        var border = theme.glyphBorder;
        var opacity = 1f;
        if (unlinked) {
            fill = Color.Lerp(theme.emptyCell, fill, theme.unlinkedOpacity);
            border = theme.warning;
            opacity = theme.unlinkedOpacity;
        }

        if (placed.placementId == state.errorPlacementId) {
            // Контур выделения важнее, поэтому руна с ошибкой краснеет и целиком
            fill = Color.Lerp(fill, theme.error, 0.55f);
            border = theme.error;
        }

        if (selected)
            border = theme.selected;

        if (selected && state.removingSelected) {
            fill = Color.Lerp(theme.emptyCell, fill, theme.unlinkedOpacity);
            border = theme.error;
            opacity = theme.unlinkedOpacity;
        }

        var cells = RuneGlyphRenderUtils.GetCells(glyph, placed.anchor, placed.rotation);
        for (var i = 0; i < cells.Count; i++) {
            if (!_cells.TryGetValue(cells[i], out var cell))
                continue;
            var mask = RuneGlyphRenderUtils.BuildContourMask(cells[i], placed.placementId, state.occupied);
            cell.SetColor(fill);
            cell.SetContour(border, mask, selected, unlinked && !selected);
        }

        var joined = state.joined.Contains(placed.placementId);
        RenderMarks(glyph, cells, placed.anchor, placed.rotation, joined ? theme.joint : theme.freeOutput, joined, opacity);
    }

    private void RenderGhost(RuneGhost ghost) {
        var cells = RuneGlyphRenderUtils.GetCells(ghost.glyph, ghost.anchor, ghost.rotation);
        var shape = new HashSet<HexCoord>(cells);
        var border = ghost.canPlace ? theme.selected : theme.error;
        var fill = Color.Lerp(theme.emptyCell, ghost.canPlace ? theme.GetColor(ghost.glyph) : theme.error, theme.ghostOpacity);
        for (var i = 0; i < cells.Count; i++) {
            // Часть силуэта может уйти под соседние панели
            if (!_cells.TryGetValue(cells[i], out var cell))
                continue;
            cell.SetColor(fill);
            cell.SetContour(border, RuneGlyphRenderUtils.BuildContourMask(cells[i], shape), true);
            cell.SetIcon(null, string.Empty, Color.white);
            cell.SetOutputMarker(false, 0, Color.white, null);
        }

        RenderMarks(ghost.glyph, cells, ghost.anchor, ghost.rotation, Color.white, false, 1f);
    }

    private void RenderMarks(
        RuneGlyphDefinition glyph,
        List<HexCoord> cells,
        HexCoord anchor,
        int rotation,
        Color outputColor,
        bool joined,
        float opacity
    ) {
        if (cells.Count == 0)
            return;

        if (_cells.TryGetValue(cells[0], out var outputCell)) {
            var side = RuneGlyphRenderUtils.GetOutputSide(glyph, rotation);
            outputColor.a *= opacity;
            outputCell.SetOutputMarker(true, side, outputColor, outputTriangleSprite, joined);
        }

        var center = anchor + HexCoord.Rotate(RuneGlyphRenderUtils.GetCenterCell(glyph), rotation);
        if (_cells.TryGetValue(center, out var iconCell))
            iconCell.SetIcon(glyph.icon, RuneText.Letters(glyph), new Color(1f, 1f, 1f, opacity));
    }

    private void HandleCellClick(RuneHexCellButton cell, PointerEventData eventData) {
        CellClicked?.Invoke(CellAt(eventData.position, cell), eventData);
    }

    private void HandleCellDragStart(RuneHexCellButton cell, PointerEventData eventData) {
        // Перетаскивание начинается не сразу, курсор уже мог уйти на соседнюю клетку
        CellDragStarted?.Invoke(CellAt(eventData.pressPosition, cell), eventData);
    }

    private void HandleCellDrag(RuneHexCellButton cell, PointerEventData eventData) {
        CellDragged?.Invoke(CellAt(eventData.position, cell), eventData);
    }

    private void HandleCellDragEnd(RuneHexCellButton cell, PointerEventData eventData) {
        CellDragEnded?.Invoke(CellAt(eventData.position, cell), eventData);
    }

    /** Картинки соседних клеток перекрываются углами, поэтому клетку точнее искать по координатам */
    private HexCoord CellAt(Vector2 screenPoint, RuneHexCellButton fallback) {
        return TryGetCell(screenPoint, out var coord) ? coord : fallback.coord;
    }

    private Camera GetEventCamera() {
        if (_canvas == null)
            _canvas = GetComponentInParent<Canvas>().rootCanvas;
        return _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
    }

    private RectTransform CreateLayer(string layerName) {
        var layer = (RectTransform)new GameObject(layerName, typeof(RectTransform)).transform;
        layer.SetParent(cellsRoot, false);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.sizeDelta = Vector2.zero;
        return layer;
    }

    private void ClearGrid() {
        _cells.Clear();
        for (var i = cellsRoot.childCount - 1; i >= 0; i--) {
            Destroy(cellsRoot.GetChild(i).gameObject);
        }
    }
}
