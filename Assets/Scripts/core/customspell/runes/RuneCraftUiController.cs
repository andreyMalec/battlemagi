using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RuneCraftUiController : MonoBehaviour, LanguageAware {
    [SerializeField] private RuneCraftEditor editor;
    [SerializeField] private RuneCraftSaves saves;
    [SerializeField] private RuneUiTheme theme;
    [SerializeField] private Button closeButton;

    [Header("Board")]
    [SerializeField] private RuneCraftBoardView boardView;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private RuneInfoCardView infoCard;

    [Header("Palette")]
    [SerializeField] private RuneGlyphPaletteView paletteView;
    [Tooltip("Летит за курсором, пока руну несут из палитры к полю")]
    [SerializeField] private RuneIconView dragIcon;

    [Header("Spell")]
    [SerializeField] private RuneSpellSummaryView summaryView;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private Image messageFill;
    [SerializeField] private Image messageBorder;
    [SerializeField] private TMP_Text messageTitle;
    [SerializeField] private TMP_Text messageBody;
    [SerializeField] private Button craftSpell;
    [SerializeField] private SpellDefinition craftedSpell;

    [Header("Shape editor, only in Unity")]
    [SerializeField] private RuneGlyphShapeEditorView glyphShapeEditor;
    [SerializeField] private Button saveGlyph;
    [SerializeField] private KeyCode shapeEditorKey = KeyCode.F2;

    /** Экран просят закрыть мышкой. Закрывает его тот, кто открыл */
    public event Action CloseClicked;

    /** Клавиши сейчас нужны экрану, закрывать его по ним нельзя */
    public bool InputFocused => paletteView.SearchFocused || saves.InputFocused || saves.OverlayOpen;

    private readonly Dictionary<string, RuneGlyphDefinition> _glyphById = new Dictionary<string, RuneGlyphDefinition>();
    private readonly RuneBoardRenderState _state = new RuneBoardRenderState();

    private bool _started;
    private bool _dragActive;
    private HexCoord _dragCurrentCell;
    private HexCoord _heldCell;
    private readonly List<ClipboardGlyph> _clipboard = new List<ClipboardGlyph>();
    private HexCoord _lastPointerCell;
    private bool _hasLastPointerCell;
    private int _validatedBoardVersion = -1;
    private string _buildError = string.Empty;
    private string _failedPlacementId = string.Empty;

    // Руна, выбранная в палитре. Ее силуэт следует за курсором, пока руну не поставят
    private RuneGlyphDefinition _activeGlyph;
    private int _activeRotation;
    private bool _paletteDragActive;
    private RuneGhost _ghost;
    private int _ghostBoardVersion;

    private struct ClipboardGlyph {
        public string glyphId;
        public HexCoord relativeAnchor;
        public int rotation;
    }

    private void Start() {
        BuildGlyphCache();
        _state.glyphById = _glyphById;
        paletteView.Bind(editor.GlyphCatalog);
        paletteView.GlyphClicked += HandlePaletteGlyphClicked;
        paletteView.GlyphDragStarted += HandlePaletteDragStarted;
        paletteView.GlyphDragEnded += HandlePaletteDragEnded;
        dragIcon.gameObject.SetActive(false);
        // В сцене Test экран открыт сам по себе, закрывать его некому
        closeButton.gameObject.SetActive(CloseClicked != null);
        closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
        saveGlyph.onClick.AddListener(SaveGlyphShape);

        boardView.BuildGrid(editor.Draft.board.radius, (RectTransform)infoCard.transform);
        boardView.CellClicked += HandleBoardCellClick;
        boardView.CellDragStarted += HandleBoardDragStart;
        boardView.CellDragged += HandleBoardDrag;
        boardView.CellDragEnded += HandleBoardDragEnd;

        var inBattle = Ctx.Lobby.State == LobbyManager.PlayerState.InGame;
        craftSpell.gameObject.SetActive(inBattle);
        craftSpell.onClick.AddListener(CraftSpell);
        saves.StatusChanged += SetStatus;
        saves.DraftChanged += HandleDraftChanged;
        saves.WordsChanged += RefreshMessage;
        saves.Init(inBattle);

        _started = true;
        RefreshBoard();
        SetStatus(string.Empty);
    }

    private void OnDisable() {
        // Силуэт и значок под курсором уберет Update, когда экран откроют снова
        _activeGlyph = null;
        _paletteDragActive = false;
        paletteView.SetSelectedGlyph(string.Empty);
        // Выключенные клетки уже не сообщат, что руну отпустили
        editor.EndSelectionDragMove();
        editor.DropFloating();
        _dragActive = false;
        _state.removingSelected = false;
        // Когда экран откроют снова, поле перерисуется
        _validatedBoardVersion = -1;
    }

    /** Экран уже закрыли, но он еще гаснет: клавиши и курсор на него не действуют, из руки все убрано */
    public void StopInput() {
        enabled = false;
        if (!_started)
            return;

        UnselectPaletteGlyph();
        RefreshBoard();
    }

    public void OnLanguageChanged(Language language) {
        if (!_started)
            return;

        paletteView.Bind(editor.GlyphCatalog);
        paletteView.SetSelectedGlyph(_activeGlyph != null ? _activeGlyph.glyphId : string.Empty);
        infoCard.Invalidate();
        saves.Refresh();
        SetStatus(string.Empty);
        // Причина ошибки и сводка тоже должны сменить язык
        _validatedBoardVersion = -1;
    }

    private void CraftSpell() {
        if (editor.Draft.SplitWords().Length == 0) {
            SetStatus(R.Rune("status.enterWords"));
            return;
        }

        if (!editor.TryBuildSpell(out var spell, out _, out _)) {
            // Причина уже написана рядом с ценой
            SetStatus(R.Rune("status.notWorking"));
            return;
        }

        craftedSpell = spell;
        var saved = saves.SaveInBattle(out var saveError);
        var error = AddToLoadout();
        if (!string.IsNullOrEmpty(error)) {
            SetStatus(R.Rune("status.notAccepted", error));
            return;
        }

        saves.Refresh();
        SetStatus(saved ? R.Rune("status.inBattle") : R.Rune("status.inBattleNotSaved", saveError));
    }

    /** Возвращает причину отказа или пустую строку */
    private string AddToLoadout() {
        if (!RuneSpellCompiler.TryToPayload(editor.Draft, out var payload, out var error))
            return error;

        // Редактор в матче открывается только у хоста, поэтому ответ приходит сразу
        Ctx.Players.RuneSpellsError = string.Empty;
        Ctx.Players.AddRuneSpellToLoadoutServerRpc(payload);
        return Ctx.Players.RuneSpellsError;
    }

    private void Update() {
        // Щелчок по кнопкам вокруг поля: сохранять и крафтить надо то, что видно, поэтому руна встает на место
        if (!_dragActive && Input.GetMouseButtonDown(0) && !boardView.TryGetCell(Input.mousePosition, out _))
            DropFloating();

        UpdateGhost();
        UpdateDragIcon();
        UpdateInfoCard();

        if (InputFocused)
            return;

        if (Input.GetKeyDown(KeyCode.E)) {
            RotateClockwise();
        }

        if (Input.GetKeyDown(KeyCode.Q)) {
            RotateCounterClockwise();
        }

        var control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

        if (control && Input.GetKeyDown(KeyCode.C)) {
            CopySelection();
        }

        if (control && Input.GetKeyDown(KeyCode.V)) {
            PasteClipboard();
        }

        if (Input.GetKeyDown(KeyCode.Delete)) {
            DeleteSelection();
        }

        if (_dragActive)
            return;

        if (control && Input.GetKeyDown(KeyCode.Z)) {
            if (IsShiftHeld())
                Redo();
            else
                Undo();
        }

        if (control && Input.GetKeyDown(KeyCode.Y)) {
            Redo();
        }

        if (control && Input.GetKeyDown(KeyCode.A)) {
            editor.SetSelection(editor.Draft.board.glyphs.Select(g => g.placementId).ToArray());
            RefreshBoard();
            SetStatus(R.Rune("status.selectedAll"));
        }

        if (glyphShapeEditor.IsAvailable && Input.GetKeyDown(shapeEditorKey)) {
            ToggleShapeEditor();
        }
    }

    private void LateUpdate() {
        // Во время перетаскивания поле меняется на каждой клетке, проверяем, когда руну отпустят
        if (_dragActive || _validatedBoardVersion == editor.BoardVersion)
            return;

        _validatedBoardVersion = editor.BoardVersion;
        editor.TryBuildSpell(out var spell, out _buildError, out _failedPlacementId);
        summaryView.Show(string.IsNullOrEmpty(_buildError) ? spell : null);
        RefreshBoard();
    }

    /**
     * Return true if handled internally
     */
    public bool OnBackClicked() {
        if (saves.CloseOverlay())
            return true;

        if (glyphShapeEditor.gameObject.activeSelf) {
            glyphShapeEditor.gameObject.SetActive(false);
            return true;
        }

        if (_activeGlyph != null) {
            UnselectPaletteGlyph();
            return true;
        }

        return !_dragActive && DropFloating();
    }

    /** Возвращает на место руны, которые повернули так, что поставить их нельзя */
    private bool DropFloating() {
        if (!editor.DropFloating())
            return false;

        RefreshBoard();
        SetStatus(string.Empty);
        return true;
    }

    public void Undo() {
        if (editor.Undo()) {
            RefreshBoard();
            SetStatus(R.Rune("status.undo"));
        }
    }

    public void Redo() {
        if (editor.Redo()) {
            RefreshBoard();
            SetStatus(R.Rune("status.redo"));
        }
    }

    public void DeleteSelection() {
        if (editor.DeleteSelection()) {
            RefreshBoard();
            SetStatus(R.Rune("status.removed"));
        }
    }

    public void RotateClockwise() {
        Rotate(-1);
    }

    public void RotateCounterClockwise() {
        Rotate(1);
    }

    private void Rotate(int steps) {
        // Пока руна не стоит на поле, вращается ее силуэт
        if (_activeGlyph != null) {
            _activeRotation = RuneGlyphRenderUtils.NormalizeSide(_activeRotation + steps);
            return;
        }

        if (editor.Selection.Count > 0)
            RotateSelection(steps, GetRotationPivot());
    }

    private void RotateSelection(int steps, HexCoord pivot) {
        var placed = editor.RotateSelection(steps, pivot, out var blockingPlacementId);
        ShowPlacement(placed, blockingPlacementId);
    }

    /** Мешающая руна подсвечена до следующего действия */
    private void ShowPlacement(bool placed, string blockingPlacementId) {
        RefreshBoard(blockingPlacementId);
        if (placed)
            SetStatus(string.Empty);
        else
            SetStatus(string.IsNullOrEmpty(blockingPlacementId)
                ? R.Rune("status.edgeBlocks")
                : R.Rune("status.runeBlocks", GetPlacedGlyphName(blockingPlacementId)));
    }

    private void HandleDraftChanged() {
        UnselectPaletteGlyph();
        RefreshBoard();
    }

    private void HandlePaletteGlyphClicked(RuneGlyphDefinition glyph) {
        if (_activeGlyph == glyph)
            UnselectPaletteGlyph();
        else
            SelectPaletteGlyph(glyph);
    }

    private void SelectPaletteGlyph(RuneGlyphDefinition glyph) {
        if (_activeGlyph != glyph)
            _activeRotation = 0;
        _activeGlyph = glyph;
        paletteView.SetSelectedGlyph(glyph.glyphId);
        SetStatus(R.Rune("status.placing"));
        if (glyphShapeEditor.gameObject.activeSelf)
            glyphShapeEditor.BindGlyph(glyph);
    }

    private void UnselectPaletteGlyph() {
        _activeGlyph = null;
        _paletteDragActive = false;
        dragIcon.gameObject.SetActive(false);
        paletteView.SetSelectedGlyph(string.Empty);
        UpdateGhost();
    }

    private void HandlePaletteDragStarted(RuneGlyphDefinition glyph) {
        SelectPaletteGlyph(glyph);
        _paletteDragActive = true;
        dragIcon.Bind(glyph);
    }

    private void HandlePaletteDragEnded(RuneGlyphDefinition glyph) {
        // Руну могли сбросить клавишей Esc, не отпуская кнопку мыши
        if (!_paletteDragActive)
            return;

        _paletteDragActive = false;
        var placed = !saves.OverlayOpen && boardView.TryGetCell(Input.mousePosition, out var cell) && TryPlaceActive(cell);
        if (!placed)
            UnselectPaletteGlyph();
    }

    /** Ставит руну из палитры так, как показывает силуэт. С Shift руна остается в руке */
    private bool TryPlaceActive(HexCoord cell) {
        if (!editor.TryAddGlyph(_activeGlyph.glyphId, GetActiveAnchor(cell), _activeRotation)) {
            SetStatus(R.Rune("status.cannotPlace"));
            return false;
        }

        _heldCell = cell;
        if (!IsShiftHeld())
            UnselectPaletteGlyph();
        RefreshBoard();
        SetStatus(string.Empty);
        return true;
    }

    private HexCoord GetActiveAnchor(HexCoord cell) {
        var center = HexCoord.Rotate(RuneGlyphRenderUtils.GetCenterCell(_activeGlyph), _activeRotation);
        return new HexCoord(cell.q - center.q, cell.r - center.r);
    }

    private void UpdateGhost() {
        if (_activeGlyph == null || saves.OverlayOpen || !boardView.TryGetCell(Input.mousePosition, out var cell)) {
            if (_ghost == null)
                return;
            _ghost = null;
            boardView.Render(_state, null);
            return;
        }

        var anchor = GetActiveAnchor(cell);
        if (_ghost != null && _ghost.glyph == _activeGlyph && _ghost.anchor.Equals(anchor) &&
            _ghost.rotation == _activeRotation && _ghostBoardVersion == editor.BoardVersion)
            return;

        _ghostBoardVersion = editor.BoardVersion;
        _ghost = new RuneGhost {
            glyph = _activeGlyph,
            anchor = anchor,
            rotation = _activeRotation,
            canPlace = editor.CanAddGlyph(_activeGlyph.glyphId, anchor, _activeRotation),
        };
        boardView.Render(_state, _ghost);
    }

    private void UpdateDragIcon() {
        // Над полем руну показывает силуэт
        var visible = _paletteDragActive && _ghost == null || _state.removingSelected;
        dragIcon.gameObject.SetActive(visible);
        if (visible)
            boardView.MoveToScreenPoint((RectTransform)dragIcon.transform, Input.mousePosition);
    }

    private void UpdateInfoCard() {
        if (!saves.OverlayOpen)
            infoCard.Show(GetGlyphToDescribe());
    }

    /** Руна под курсором важнее той, что в руке, а выделенная видна, когда курсор ни на что не указывает */
    private RuneGlyphDefinition GetGlyphToDescribe() {
        if (paletteView.Hovered != null)
            return paletteView.Hovered;
        if (_activeGlyph != null)
            return _activeGlyph;
        if (boardView.TryGetCell(Input.mousePosition, out var cell) && _state.occupied.TryGetValue(cell, out var hoveredId))
            return GetPlacedGlyph(hoveredId);
        return editor.Selection.Count == 1 ? GetPlacedGlyph(editor.Selection[0]) : null;
    }

    private RuneGlyphDefinition GetPlacedGlyph(string placementId) {
        var placed = editor.Draft.board.glyphs.Find(it => it.placementId == placementId);
        return placed != null && _glyphById.TryGetValue(placed.glyphId, out var glyph) ? glyph : null;
    }

    private string GetPlacedGlyphName(string placementId) {
        var glyph = GetPlacedGlyph(placementId);
        return glyph != null ? RuneText.Name(glyph) : string.Empty;
    }

    private void HandleBoardCellClick(HexCoord cell, PointerEventData eventData) {
        RememberPointerCell(cell);
        if (eventData.button == PointerEventData.InputButton.Right) {
            HandleRightClick(cell);
            return;
        }

        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        if (_activeGlyph != null) {
            TryPlaceActive(cell);
            return;
        }

        if (!_state.occupied.TryGetValue(cell, out var placementId)) {
            editor.SetSelection(Array.Empty<string>());
            RefreshBoard();
            return;
        }

        _heldCell = cell;
        if (IsShiftHeld()) {
            editor.SetSelection(editor.Selection.Contains(placementId)
                ? editor.Selection.Where(id => id != placementId).ToArray()
                : editor.Selection.Concat(new[] { placementId }).ToArray());
        } else if (editor.Selection.Count == 0 || !editor.Selection.Contains(placementId)) {
            editor.SetSelection(new[] { placementId });
        }

        RefreshBoard();
        SetStatus(string.Empty);
    }

    private void HandleRightClick(HexCoord cell) {
        if (_activeGlyph != null) {
            Rotate(1);
            return;
        }

        if (_dragActive) {
            RotateSelection(1, _heldCell);
            return;
        }

        if (!_state.occupied.TryGetValue(cell, out var placementId))
            return;

        if (!editor.Selection.Contains(placementId))
            editor.SetSelection(new[] { placementId });
        _heldCell = cell;
        RotateSelection(1, cell);
    }

    private void HandleBoardDragStart(HexCoord cell, PointerEventData eventData) {
        RememberPointerCell(cell);
        if (eventData.button != PointerEventData.InputButton.Left || _activeGlyph != null)
            return;

        if (!_state.occupied.TryGetValue(cell, out var placementId))
            return;

        if (!editor.Selection.Contains(placementId)) {
            editor.SetSelection(new[] { placementId });
            RefreshBoard();
        }

        _heldCell = cell;
        _dragActive = true;
        _dragCurrentCell = cell;
        editor.BeginSelectionDragMove();
    }

    private void HandleBoardDrag(HexCoord cell, PointerEventData eventData) {
        if (!_dragActive)
            return;

        SetRemoving(editor.Selection.Count > 0 && paletteView.Contains(eventData));
        if (cell.Equals(_dragCurrentCell) || !boardView.TryGetCell(eventData.position, out _))
            return;

        var stepDelta = new HexCoord(cell.q - _dragCurrentCell.q, cell.r - _dragCurrentCell.r);
        _dragCurrentCell = cell;
        _heldCell = cell;
        RememberPointerCell(cell);
        var placed = editor.MoveSelection(stepDelta, out var blockingPlacementId);
        ShowPlacement(placed, blockingPlacementId);
    }

    private void HandleBoardDragEnd(HexCoord cell, PointerEventData eventData) {
        if (!_dragActive)
            return;

        SetRemoving(false);
        var removed = paletteView.Contains(eventData) && editor.DeleteSelection();
        editor.EndSelectionDragMove();
        _dragActive = false;
        RefreshBoard();
        if (removed)
            SetStatus(R.Rune("status.removed"));
    }

    private void SetRemoving(bool removing) {
        if (_state.removingSelected == removing)
            return;

        _state.removingSelected = removing;
        if (removing && _state.occupied.TryGetValue(_heldCell, out var placementId)) {
            var glyph = GetPlacedGlyph(placementId);
            if (glyph != null)
                dragIcon.Bind(glyph);
        }

        boardView.Render(_state, _ghost);
        SetStatus(removing ? R.Rune("status.dropToRemove") : string.Empty);
    }

    private void RefreshBoard(string blockingPlacementId = null) {
        _state.placed = editor.GetVisibleGlyphs();
        _state.floating.Clear();
        _state.floating.UnionWith(_state.placed.Map(it => it.placementId).Where(editor.IsFloating));
        _state.occupied.Clear();
        for (var i = 0; i < _state.placed.Count; i++) {
            var placed = _state.placed[i];
            if (!_glyphById.TryGetValue(placed.glyphId, out var glyph))
                continue;
            foreach (var cell in RuneGlyphRenderUtils.GetCells(glyph, placed.anchor, placed.rotation)) {
                _state.occupied[cell] = placed.placementId;
            }
        }

        _state.selected.Clear();
        _state.selected.UnionWith(editor.Selection);
        _state.errorPlacementId = string.IsNullOrEmpty(blockingPlacementId) ? _failedPlacementId : blockingPlacementId;

        var hasCost = editor.TryCalculateSpellCost(out var cost, out _);
        costText.text = hasCost ? $"{cost.totalCost:0.##}" : "-";

        _state.joined.Clear();
        // Связи посчитаны для рун на поле, а те, что в руке, уже отошли от соседей
        _state.joined.UnionWith(editor.Draft.board.links
            .Where(it => !editor.IsFloating(it.fromPlacementId) && !editor.IsFloating(it.toPlacementId))
            .Map(it => it.fromPlacementId));
        _state.unlinked.Clear();
        // Пока заклинание не собирается, неизвестно, какие руны в него вошли бы
        if (hasCost) {
            _state.unlinked.UnionWith(_state.placed.Map(it => it.placementId));
            _state.unlinked.ExceptWith(cost.placements);
        }

        boardView.Render(_state, _ghost);
        RefreshMessage();
    }

    private void RefreshMessage() {
        if (editor.Draft.board.glyphs.Count == 0) {
            SetMessage(theme.warning, R.Rune("message.empty.title"), R.Rune("message.empty.body"));
        } else if (!string.IsNullOrEmpty(_buildError)) {
            SetMessage(theme.error, R.Rune("message.error.title"), _buildError);
        } else if (editor.Draft.SplitWords().Length == 0) {
            SetMessage(theme.warning, R.Rune("message.words.title"), R.Rune("message.words.body"));
        } else if (_state.unlinked.Count > 0) {
            var names = _state.unlinked.Map(it => $"\"{GetPlacedGlyphName(it)}\"").Distinct();
            SetMessage(
                theme.warning,
                R.Rune("message.unlinked.title", _state.unlinked.Count.ToString()),
                R.Rune("message.unlinked.body", string.Join(", ", names))
            );
        } else {
            SetMessage(theme.selected, R.Rune("message.ready.title"), R.Rune("message.ready.body"));
        }
    }

    private void SetMessage(Color color, string title, string body) {
        messageBorder.color = color;
        messageFill.color = Color.Lerp(theme.card, color, 0.12f);
        messageTitle.color = color;
        messageTitle.text = title;
        messageBody.text = body;
    }

    private void BuildGlyphCache() {
        _glyphById.Clear();
        for (var i = 0; i < editor.GlyphCatalog.Count; i++) {
            var glyph = editor.GlyphCatalog[i];
            if (glyph == null || string.IsNullOrWhiteSpace(glyph.glyphId))
                continue;
            _glyphById[glyph.glyphId] = glyph;
        }
    }

    /**
     * Клетка выделенной руны: под курсором, затем та, по которой щелкнули, затем опорная.
     * При повороте она остается на месте, поэтому шесть поворотов возвращают руну обратно
     */
    private HexCoord GetRotationPivot() {
        if (_dragActive)
            return _heldCell;
        if (TryGetCursorCell(out var cursorCell) && IsSelectedCell(cursorCell))
            return cursorCell;
        if (IsSelectedCell(_heldCell))
            return _heldCell;
        return editor.GetVisibleGlyphs().Find(it => it.placementId == editor.Selection[0]).anchor;
    }

    private bool IsSelectedCell(HexCoord cell) {
        return _state.occupied.TryGetValue(cell, out var placementId) && editor.Selection.Contains(placementId);
    }

    private void CopySelection() {
        if (_dragActive)
            return;

        if (editor.Selection.Count == 0 || !TryGetCopyPivotCell(out var pivot)) {
            SetStatus(R.Rune("status.nothingSelected"));
            return;
        }

        _clipboard.Clear();
        foreach (var glyph in editor.GetVisibleGlyphs()) {
            if (!editor.Selection.Contains(glyph.placementId))
                continue;
            _clipboard.Add(new ClipboardGlyph {
                glyphId = glyph.glyphId,
                rotation = glyph.rotation,
                relativeAnchor = new HexCoord(glyph.anchor.q - pivot.q, glyph.anchor.r - pivot.r)
            });
        }

        SetStatus(R.Rune("status.copied"));
    }

    private void PasteClipboard() {
        if (_dragActive)
            return;

        if (_clipboard.Count == 0) {
            SetStatus(R.Rune("status.clipboardEmpty"));
            return;
        }

        if (!TryGetCursorCell(out var pivot)) {
            SetStatus(R.Rune("status.cursorOutside"));
            return;
        }

        var inputs = _clipboard.Map(entry => new RuneCraftEditor.RuneGlyphPlacementInput {
            GlyphId = entry.glyphId,
            Rotation = entry.rotation,
            Anchor = pivot + entry.relativeAnchor
        }).ToList();

        if (!editor.TryPasteGlyphs(inputs)) {
            SetStatus(R.Rune("status.cannotPlace"));
            return;
        }

        RefreshBoard();
        SetStatus(R.Rune("status.pasted"));
    }

    /** Клетка под курсором, а если он мимо поля, то последняя, с которой работал игрок */
    private bool TryGetCursorCell(out HexCoord coord) {
        if (boardView.TryGetCell(Input.mousePosition, out coord)) {
            RememberPointerCell(coord);
            return true;
        }

        coord = _lastPointerCell;
        return _hasLastPointerCell;
    }

    private void RememberPointerCell(HexCoord cell) {
        _lastPointerCell = cell;
        _hasLastPointerCell = true;
    }

    /** Ближайшая к курсору клетка выделенных рун */
    private bool TryGetCopyPivotCell(out HexCoord pivot) {
        pivot = new HexCoord(0, 0);
        if (!TryGetCursorCell(out var cursorCell))
            return false;

        var bestDistance = int.MaxValue;
        foreach (var pair in _state.occupied) {
            var distance = HexDistance(cursorCell, pair.Key);
            if (distance >= bestDistance || !editor.Selection.Contains(pair.Value))
                continue;
            bestDistance = distance;
            pivot = pair.Key;
        }

        return bestDistance < int.MaxValue;
    }

    private static int HexDistance(HexCoord a, HexCoord b) {
        var dq = Mathf.Abs(a.q - b.q);
        var dr = Mathf.Abs(a.r - b.r);
        var ds = Mathf.Abs(a.s - b.s);
        return Mathf.Max(dq, Mathf.Max(dr, ds));
    }

    private void ToggleShapeEditor() {
        var panel = glyphShapeEditor.gameObject;
        var glyph = GetGlyphToDescribe();
        panel.SetActive(!panel.activeSelf);
        if (panel.activeSelf && glyph != null)
            glyphShapeEditor.BindGlyph(glyph);
    }

    private void SaveGlyphShape() {
        glyphShapeEditor.ApplyToGlyph();
        BuildGlyphCache();
        // Форма руны могла измениться, а с ней и связи
        _validatedBoardVersion = -1;
        SetStatus(R.Rune("status.shapeSaved"));
    }

    private static bool IsShiftHeld() {
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    }

    private void SetStatus(string text) {
        statusText.text = text;
    }
}
