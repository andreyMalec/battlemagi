using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RuneCraftUiController : MonoBehaviour {
    [SerializeField] private RuneCraftEditor editor;
    [SerializeField] private RuneCraftBoardView boardView;
    [SerializeField] private RuneGlyphPaletteView paletteView;
    [SerializeField] private RuneGlyphShapeEditorView glyphShapeEditor;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text selectedText;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private TMP_Text validationText;
    [SerializeField] private Color validColor = new Color(0.5f, 0.94f, 0.75f, 1f);
    [SerializeField] private Color warningColor = new Color(1f, 0.72f, 0.3f, 1f);
    [SerializeField] private Color errorColor = new Color(1f, 0.42f, 0.38f, 1f);
    [SerializeField] private TMP_InputField spellNameInput;
    [SerializeField] private TMP_InputField spellWordsInput;
    [SerializeField] private Button saveGlyph;
    [SerializeField] private Button craftSpell;
    [SerializeField] private Button saveSpell;
    [SerializeField] private Button saveSpellAs;
    [SerializeField] private Button openListSaves;
    [SerializeField] private Button closeListSaves;
    [SerializeField] private Button refreshSaves;
    [SerializeField] private Button makeNewSave;
    [SerializeField] private RuneSpellSaveListView savesListView;
    [SerializeField] private SpellDefinition craftedSpell;

    public bool InputFocused => paletteView.SearchFocused || spellNameInput.isFocused || spellWordsInput.isFocused;

    private const string DefaultSpellName = "NewSpell";
    private const string OpenedSaveKey = "DraftSaveFile";

    private readonly Dictionary<string, RuneGlyphDefinition> _glyphById = new Dictionary<string, RuneGlyphDefinition>();
    private readonly Dictionary<HexCoord, string> _occupiedCells = new Dictionary<HexCoord, string>();
    private readonly Dictionary<HexCoord, int> _outputByCell = new Dictionary<HexCoord, int>();

    private string _activePaletteGlyphId = string.Empty;
    private bool _dragActive;
    private bool _suppressNextClick;
    private HexCoord _dragCurrentCell;
    private HexCoord _heldCell;
    private readonly List<ClipboardGlyph> _clipboard = new List<ClipboardGlyph>();
    private bool _clipboardHasData;
    private HexCoord _lastPointerCell;
    private bool _hasLastPointerCell;
    private readonly RuneSpellLocalStorage _localStorage = new RuneSpellLocalStorage();
    private string _openedSaveFileName = string.Empty;
    // Имя, замену которого игрок подтвердит повторным нажатием. Живет, пока вопрос виден в статусе
    private string _replaceConfirmName = string.Empty;
    private int _validatedBoardVersion = -1;
    private string _buildError = string.Empty;
    private string _failedPlacementId = string.Empty;

    private struct ClipboardGlyph {
        public string glyphId;
        public HexCoord relativeAnchor;
        public int rotation;
    }

    private void Start() {
        BuildGlyphCache();
        paletteView.Bind(editor.GlyphCatalog);
        paletteView.GlyphClicked += HandlePaletteGlyphClicked;
        saveGlyph.gameObject.SetActive(glyphShapeEditor.canEditShape);
        saveGlyph.onClick.AddListener(SaveGlyphShape);
        saveSpell.onClick.AddListener(SaveCurrentSpellDraft);
        saveSpellAs.onClick.AddListener(SaveSpellDraftAs);
        makeNewSave.onClick.AddListener(MakeNewSave);
        refreshSaves.onClick.AddListener(RefreshSavedSpells);
        openListSaves.onClick.AddListener(() => { savesListView.gameObject.SetActive(true); });
        closeListSaves.onClick.AddListener(() => { savesListView.gameObject.SetActive(false); });
        if (spellNameInput != null)
            spellNameInput.onEndEdit.AddListener(HandleSpellNameEdited);
        spellWordsInput.onEndEdit.AddListener(HandleSpellWordsEdited);

        if (Ctx.Lobby.State == LobbyManager.PlayerState.InGame) {
            craftSpell.gameObject.SetActive(true);
            saveSpell.gameObject.SetActive(false);
            saveSpellAs.gameObject.SetActive(false);
        } else {
            craftSpell.gameObject.SetActive(false);
            saveSpell.gameObject.SetActive(true);
            saveSpellAs.gameObject.SetActive(true);
        }

        craftSpell.onClick.AddListener(CraftSpell);

        boardView?.BuildGrid(editor.Draft.board.radius);
        if (boardView != null) {
            boardView.CellClicked += HandleBoardCellClick;
            boardView.CellDragStarted += HandleBoardDragStart;
            boardView.CellDragged += HandleBoardDrag;
            boardView.CellDragEnded += HandleBoardDragEnd;
        }

        RestoreOpenedSave();
        RefreshBoard();
        SyncSpellNameInput();
        RefreshSavedSpells();
        SetStatus("Ready");
    }

    private void CraftSpell() {
        if (editor.Draft.SplitWords().Length == 0) {
            SetStatus("Enter power words first");
            return;
        }

        if (!editor.TryBuildSpell(out var spell, out _, out _)) {
            // Причина уже написана рядом с ценой
            SetStatus("This spell doesn't work yet");
            return;
        }

        craftedSpell = spell;
        // В бою не до вопросов: если имя занято, оставляем оба сохранения и берем свободное имя
        var spellName = GetDesiredSpellName();
        var sourceFileName = _openedSaveFileName;
        if (_localStorage.IsNameTaken(spellName, sourceFileName)) {
            spellName = _localStorage.GetFreeName(spellName);
            sourceFileName = string.Empty;
        }

        var saved = SaveSpellToLocal(spellName, sourceFileName, false, out var saveError);
        var error = AddToLoadout();
        if (!string.IsNullOrEmpty(error)) {
            SetStatus("Not accepted: " + error);
            return;
        }

        var loadout = string.Join(", ", Ctx.Players.GetApprovedRuntimeSpellsForClient(Ctx.LocalClientId)
            .Map(it => it.spellName));
        SetStatus(saved ? "In battle: " + loadout : $"In battle: {loadout}. Save failed: {saveError}");
    }

    /** Возвращает причину отказа или пустую строку */
    private string AddToLoadout() {
        if (!RuneSpellCompiler.TryToPayload(editor.Draft, out var payload, out var error))
            return error;

        // Редактор в матче открывается только у хоста, поэтому ответ приходит сразу
        Ctx.Players.RuneSpellsError = string.Empty;
        Ctx.Players.AddRuneSpellToLoadoutServerRpc(payload);
        if (!string.IsNullOrEmpty(Ctx.Players.RuneSpellsError))
            return Ctx.Players.RuneSpellsError;

        var casters = FindObjectsByType<LexiconOfPower>();
        foreach (var caster in casters) {
            caster.ReInitialize();
        }

        return string.Empty;
    }

    private void OnDisable() {
        SaveGlyphShape();
    }

    private void Update() {
        if (paletteView.SearchFocused)
            return;
        if (spellNameInput.isFocused || spellWordsInput.isFocused)
            return;

        if (Input.GetKeyDown(KeyCode.E)) {
            RotateSelectionClockwise();
        }

        if (Input.GetKeyDown(KeyCode.Q)) {
            RotateSelectionCounterClockwise();
        }

        var control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        var shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        if (control && Input.GetKeyDown(KeyCode.C)) {
            CopySelection();
        }

        if (control && Input.GetKeyDown(KeyCode.V)) {
            PasteClipboard();
        }

        if (Input.GetKeyDown(KeyCode.Delete)) {
            DeleteSelection();
        }

        if (control && Input.GetKeyDown(KeyCode.Z)) {
            if (shift)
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
            SetStatus("Selected all");
        }
    }

    private void LateUpdate() {
        // Во время перетаскивания поле меняется на каждой клетке, проверяем, когда руну отпустят
        if (_dragActive || _validatedBoardVersion == editor.BoardVersion)
            return;

        _validatedBoardVersion = editor.BoardVersion;
        editor.TryBuildSpell(out _, out _buildError, out _failedPlacementId);
        RefreshBoard();
    }

    /**
     * Return true if handled internally
     */
    public bool OnBackClicked() {
        if (savesListView.gameObject.activeSelf) {
            savesListView.gameObject.SetActive(false);
            return true;
        }

        return false;
    }

    public void Undo() {
        if (editor.Undo()) {
            RefreshBoard();
            SetStatus("Undo");
        }
    }

    public void Redo() {
        if (editor.Redo()) {
            RefreshBoard();
            SetStatus("Redo");
        }
    }

    public void DeleteSelection() {
        if (editor.DeleteSelection()) {
            RefreshBoard();
            SetStatus("Deleted");
            UpdateSelectedGlyphName(string.Empty);
        }
    }

    public void RotateSelectionClockwise() {
        RotateSelection(-1);
    }

    public void RotateSelectionCounterClockwise() {
        RotateSelection(1);
    }

    private void RotateSelection(int steps) {
        if (editor.Selection.Count == 0)
            return;

        RebuildOccupiedLookup();
        RotateSelection(steps, GetRotationPivot());
    }

    private void RotateSelection(int steps, HexCoord pivot) {
        if (editor.TryRotateSelection(steps, pivot, out var blockingPlacementId)) {
            RefreshBoard();
            SetStatus("Rotated");
            return;
        }

        // Мешающая руна подсвечена до следующего действия
        RefreshBoard(blockingPlacementId);
        SetStatus(string.IsNullOrEmpty(blockingPlacementId)
            ? "Cannot rotate: the board edge is in the way"
            : $"Cannot rotate: {GetPlacedGlyphName(blockingPlacementId)} is in the way");
    }

    public void MoveSelectionSide(int side) {
        if (editor.Selection.Count == 0)
            return;

        var delta = SideToDelta(side);
        if (editor.TryMoveSelection(delta)) {
            RefreshBoard();
            SetStatus("Moved");
        }
    }

    public void SaveGlyphShape() {
        glyphShapeEditor?.ApplyToGlyph();
        BuildGlyphCache();
        // Форма руны могла измениться, а с ней и связи
        _validatedBoardVersion = -1;
        RefreshBoard();
        SetStatus("Glyph saved");
    }

    private void HandlePaletteGlyphClicked(RuneGlyphDefinition glyph) {
        SelectPaletteGlyph(glyph);
        SetStatus("Glyph selected");
        selectedText.text = glyph.displayName;
    }

    private void SelectPaletteGlyph(RuneGlyphDefinition glyph) {
        _activePaletteGlyphId = glyph.glyphId;
        paletteView.SetSelectedGlyph(_activePaletteGlyphId);
        glyphShapeEditor?.BindGlyph(glyph);
    }

    private void UnselectPaletteGlyph() {
        _activePaletteGlyphId = string.Empty;
        paletteView.SetSelectedGlyph(_activePaletteGlyphId);
    }

    private void UpdateSelectedGlyphName(string placementId) {
        selectedText.text = GetPlacedGlyphName(placementId);
    }

    private string GetPlacedGlyphName(string placementId) {
        var glyph = editor.Draft.board.glyphs.Find(it => it.placementId == placementId);
        return glyph != null && _glyphById.TryGetValue(glyph.glyphId, out var definition)
            ? definition.displayName
            : string.Empty;
    }

    private void HandleBoardCellClick(HexCoord cell, PointerEventData eventData) {
        _lastPointerCell = cell;
        _hasLastPointerCell = true;
        RebuildOccupiedLookup();
        var hasPlacement = _occupiedCells.TryGetValue(cell, out var placementId);

        if (eventData.button == PointerEventData.InputButton.Right) {
            if (_dragActive) {
                RotateSelection(1, _heldCell);
                return;
            }

            if (!hasPlacement)
                return;

            if (!editor.Selection.Contains(placementId)) {
                editor.SetSelection(new[] { placementId });
                UpdateSelectedGlyphName(placementId);
                RefreshBoard();
            }

            _heldCell = cell;
            RotateSelection(1, cell);
            return;
        }

        if (!hasPlacement) {
            if (!string.IsNullOrWhiteSpace(_activePaletteGlyphId)) {
                if (editor.TryAddGlyph(_activePaletteGlyphId, cell)) {
                    _heldCell = cell;
                    RefreshBoard();
                    SetStatus("Placed");
                    UnselectPaletteGlyph();
                } else {
                    editor.SetSelection(System.Array.Empty<string>());
                    RefreshBoard();
                    SetStatus("Cannot place");
                }

                return;
            }

            editor.SetSelection(System.Array.Empty<string>());
            UpdateSelectedGlyphName(null);
            RefreshBoard();
            return;
        }

        _heldCell = cell;
        if (Input.GetKey(KeyCode.LeftShift)) {
            editor.SetSelection(editor.Selection.Contains(placementId)
                ? editor.Selection.Where(id => id != placementId).ToArray()
                : editor.Selection.Concat(new[] { placementId }).ToArray());
        } else if (editor.Selection.Count == 0 || !editor.Selection.Contains(placementId)) {
            editor.SetSelection(new[] { placementId });
        }

        RefreshBoard();
        SetStatus("Selected");
        UpdateSelectedGlyphName(placementId);
    }

    private void HandleBoardDragStart(HexCoord cell, PointerEventData eventData) {
        _lastPointerCell = cell;
        _hasLastPointerCell = true;
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        RebuildOccupiedLookup();
        if (!_occupiedCells.TryGetValue(cell, out var placementId))
            return;

        if (editor.Selection.Count == 0 || (editor.Selection.Count == 1 && editor.Selection[0] != placementId)) {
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

        HexCoord nextCell;
        if (!TryGetCellFromPointer(eventData, out nextCell)) {
            nextCell = cell;
        }

        if (nextCell.q == _dragCurrentCell.q && nextCell.r == _dragCurrentCell.r)
            return;

        var stepDelta = new HexCoord(nextCell.q - _dragCurrentCell.q, nextCell.r - _dragCurrentCell.r);
        if (editor.TryMoveSelection(stepDelta)) {
            _dragCurrentCell = nextCell;
            _heldCell = nextCell;
            _lastPointerCell = nextCell;
            _hasLastPointerCell = true;
            RefreshBoard();
            SetStatus("Moved");
        }
    }

    private void HandleBoardDragEnd(HexCoord cell, PointerEventData eventData) {
        if (!_dragActive)
            return;

        editor.EndSelectionDragMove();
        _dragActive = false;
        RefreshBoard();
    }

    private void RefreshBoard(string blockingPlacementId = null) {
        RebuildOccupiedLookup();
        var selected = new HashSet<string>();
        for (var i = 0; i < editor.Selection.Count; i++) {
            selected.Add(editor.Selection[i]);
        }

        boardView?.Render(_occupiedCells, selected, _outputByCell, editor.Draft.board.glyphs, _glyphById,
            string.IsNullOrEmpty(blockingPlacementId) ? _failedPlacementId : blockingPlacementId);
        RefreshCostText();
        RefreshValidationText();
    }

    private void RefreshCostText() {
        if (costText == null)
            return;

        if (editor.TryCalculateSpellCost(out var cost, out _)) {
            costText.text = $"{cost.totalCost:0.##}";
            return;
        }

        costText.text = "-";
    }

    private void RefreshValidationText() {
        if (editor.Draft.board.glyphs.Count == 0) {
            SetValidation("Place a core rune to start", warningColor);
        } else if (!string.IsNullOrEmpty(_buildError)) {
            SetValidation(_buildError, errorColor);
        } else if (editor.Draft.SplitWords().Length == 0) {
            SetValidation("Add power words to cast this spell", warningColor);
        } else {
            SetValidation("Spell is ready", validColor);
        }
    }

    private void SetValidation(string text, Color color) {
        validationText.text = text;
        validationText.color = color;
    }

    private void RebuildOccupiedLookup() {
        _occupiedCells.Clear();
        _outputByCell.Clear();
        var placed = editor.Draft.board.glyphs;
        for (var i = 0; i < placed.Count; i++) {
            var glyph = placed[i];
            if (!_glyphById.TryGetValue(glyph.glyphId, out var definition))
                continue;

            for (var c = 0; c < definition.shape.Count; c++) {
                var local = definition.shape[c].ToCoord();
                var rotated = HexCoord.Rotate(local, glyph.rotation);
                _occupiedCells[glyph.anchor + rotated] = glyph.placementId;
            }

            if (definition.shape.Count > 0) {
                var outputLocal = definition.shape[0].ToCoord();
                var outputCoord = glyph.anchor + HexCoord.Rotate(outputLocal, glyph.rotation);
                var outputSide = RuneGlyphRenderUtils.NormalizeSide(definition.outputSide - glyph.rotation);
                _outputByCell[outputCoord] = outputSide;
            }
        }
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
        return GetAnchorByPlacement(editor.Selection[0]);
    }

    private bool IsSelectedCell(HexCoord cell) {
        return _occupiedCells.TryGetValue(cell, out var placementId) && editor.Selection.Contains(placementId);
    }

    private HexCoord GetAnchorByPlacement(string placementId) {
        var list = editor.Draft.board.glyphs;
        for (var i = 0; i < list.Count; i++) {
            if (list[i].placementId == placementId)
                return list[i].anchor;
        }

        return new HexCoord(0, 0);
    }

    private static HexCoord SideToDelta(int side) {
        var normalized = ((side % 6) + 6) % 6;
        switch (normalized) {
            case 0: return new HexCoord(1, 0);
            case 1: return new HexCoord(1, -1);
            case 2: return new HexCoord(0, -1);
            case 3: return new HexCoord(-1, 0);
            case 4: return new HexCoord(-1, 1);
            default: return new HexCoord(0, 1);
        }
    }

    private static bool TryGetCellFromPointer(PointerEventData eventData, out HexCoord coord) {
        var target = eventData.pointerCurrentRaycast.gameObject;
        if (target == null)
            target = eventData.pointerEnter;

        if (target != null) {
            var cell = target.GetComponentInParent<RuneHexCellButton>();
            if (cell != null) {
                coord = cell.coord;
                return true;
            }
        }

        coord = new HexCoord(0, 0);
        return false;
    }

    private void CopySelection() {
        if (_dragActive)
            return;

        if (editor.Selection.Count == 0) {
            SetStatus("Nothing selected");
            return;
        }

        RebuildOccupiedLookup();
        if (!TryGetCopyPivotCell(out var pivot)) {
            SetStatus("No filled cells for copy pivot");
            return;
        }

        _clipboard.Clear();
        var placed = editor.Draft.board.glyphs;
        for (var i = 0; i < editor.Selection.Count; i++) {
            var placementId = editor.Selection[i];
            for (var g = 0; g < placed.Count; g++) {
                if (placed[g].placementId != placementId)
                    continue;

                var glyph = placed[g];
                _clipboard.Add(new ClipboardGlyph {
                    glyphId = glyph.glyphId,
                    rotation = glyph.rotation,
                    relativeAnchor = new HexCoord(glyph.anchor.q - pivot.q, glyph.anchor.r - pivot.r)
                });
                break;
            }
        }

        _clipboardHasData = _clipboard.Count > 0;
        SetStatus(_clipboardHasData ? "Copied" : "Nothing selected");
    }

    private void PasteClipboard() {
        if (_dragActive)
            return;

        if (!_clipboardHasData || _clipboard.Count == 0) {
            SetStatus("Clipboard is empty");
            return;
        }

        if (!TryGetCursorCell(out var pivot)) {
            SetStatus("Cursor is outside board");
            return;
        }

        var inputs = new List<RuneCraftEditor.RuneGlyphPlacementInput>(_clipboard.Count);
        for (var i = 0; i < _clipboard.Count; i++) {
            var entry = _clipboard[i];
            inputs.Add(new RuneCraftEditor.RuneGlyphPlacementInput {
                GlyphId = entry.glyphId,
                Rotation = entry.rotation,
                Anchor = pivot + entry.relativeAnchor
            });
        }

        if (!editor.TryPasteGlyphs(inputs)) {
            SetStatus("Cannot paste");
            return;
        }

        RefreshBoard();
        SetStatus("Pasted");
    }

    private bool TryGetCursorCell(out HexCoord coord) {
        var eventData = new PointerEventData(EventSystem.current) {
            position = Input.mousePosition
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, hits);
        for (var i = 0; i < hits.Count; i++) {
            var hitCell = hits[i].gameObject.GetComponentInParent<RuneHexCellButton>();
            if (hitCell == null)
                continue;
            coord = hitCell.coord;
            _lastPointerCell = coord;
            _hasLastPointerCell = true;
            return true;
        }

        if (_hasLastPointerCell) {
            coord = _lastPointerCell;
            return true;
        }

        coord = new HexCoord(0, 0);
        return false;
    }

    private bool TryGetCopyPivotCell(out HexCoord pivot) {
        if (!TryGetCursorCell(out var cursorCell)) {
            pivot = new HexCoord(0, 0);
            return false;
        }

        var selectedPlacements = new HashSet<string>(editor.Selection);
        var bestSelectedCell = new HexCoord(0, 0);
        var bestSelectedDistance = int.MaxValue;
        var foundSelected = false;

        var bestAnyCell = new HexCoord(0, 0);
        var bestAnyDistance = int.MaxValue;
        var foundAny = false;

        foreach (var pair in _occupiedCells) {
            var distance = HexDistance(cursorCell, pair.Key);
            if (distance < bestAnyDistance) {
                bestAnyDistance = distance;
                bestAnyCell = pair.Key;
                foundAny = true;
            }

            if (!selectedPlacements.Contains(pair.Value))
                continue;

            if (distance < bestSelectedDistance) {
                bestSelectedDistance = distance;
                bestSelectedCell = pair.Key;
                foundSelected = true;
            }
        }

        if (foundSelected) {
            pivot = bestSelectedCell;
            return true;
        }

        if (foundAny) {
            pivot = bestAnyCell;
            return true;
        }

        pivot = new HexCoord(0, 0);
        return false;
    }

    private static int HexDistance(HexCoord a, HexCoord b) {
        var dq = Mathf.Abs(a.q - b.q);
        var dr = Mathf.Abs(a.r - b.r);
        var ds = Mathf.Abs(a.s - b.s);
        return Mathf.Max(dq, Mathf.Max(dr, ds));
    }

    public void SaveCurrentSpellDraft() {
        var spellName = GetDesiredSpellName();
        var replaceExisting = spellName == _replaceConfirmName;
        if (!replaceExisting && _localStorage.IsNameTaken(spellName, _openedSaveFileName)) {
            SetStatus($"{spellName} already exists. Press Save again to replace it");
            _replaceConfirmName = spellName;
            return;
        }

        if (SaveSpellToLocal(spellName, _openedSaveFileName, replaceExisting, out var error)) {
            SetStatus("Saved: " + _openedSaveFileName);
        } else {
            SetStatus("Save failed: " + error);
        }
    }

    /** Всегда новое сохранение: открытое остается каким было */
    public void SaveSpellDraftAs() {
        var spellName = _localStorage.GetFreeName(GetDesiredSpellName());
        if (SaveSpellToLocal(spellName, string.Empty, false, out var error)) {
            SetStatus("Saved as: " + _openedSaveFileName);
        } else {
            SetStatus("Save failed: " + error);
        }
    }

    public void RefreshSavedSpells() {
        var saves = _localStorage.List();
        savesListView.Bind(saves, OpenSavedSpell, HandleLoadoutSelectionChanged);
    }

    public void OpenSavedSpell(string fileName) {
        if (!_localStorage.TryLoad(fileName, out var loadedDraft, out var error)) {
            SetStatus("Open failed: " + error);
            return;
        }

        editor.LoadDraft(loadedDraft);
        SetOpenedSave(fileName);
        SyncSpellNameInput();
        RefreshBoard();
        savesListView.gameObject.SetActive(false);
        SetStatus("Opened: " + fileName);
    }

    public void MakeNewSave() {
        editor.LoadDraft(null);
        editor.Draft.name = _localStorage.GetFreeName(DefaultSpellName);
        SetOpenedSave(string.Empty);
        SyncSpellNameInput();
        RefreshBoard();
        SetStatus("Opened: New save");
    }

    private bool SaveSpellToLocal(string spellName, string sourceFileName, bool replaceExisting, out string error) {
        editor.Draft.name = spellName;
        if (_localStorage.Save(spellName, editor.Draft, sourceFileName, replaceExisting, out var savedName, out error)) {
            SetOpenedSave(savedName);
            editor.Draft.name = savedName;
            SyncSpellNameInput();
            RefreshSavedSpells();
            return true;
        }

        return false;
    }

    private string GetDesiredSpellName() {
        if (spellNameInput != null && !string.IsNullOrWhiteSpace(spellNameInput.text))
            return spellNameInput.text.Trim();
        if (!string.IsNullOrWhiteSpace(editor.Draft.name))
            return editor.Draft.name.Trim();
        return DefaultSpellName;
    }

    private void SetOpenedSave(string fileName) {
        _openedSaveFileName = fileName;
        PlayerPrefs.SetString(OpenedSaveKey, fileName);
    }

    /** Черновик переживает перезапуск, поэтому помним и сохранение, из которого он открыт */
    private void RestoreOpenedSave() {
        var fileName = PlayerPrefs.GetString(OpenedSaveKey, string.Empty);
        // Черновик пишется раз в несколько секунд и мог отстать от открытого сохранения
        if (!string.IsNullOrEmpty(fileName) && fileName == editor.Draft.name)
            _openedSaveFileName = fileName;
        else if (string.IsNullOrWhiteSpace(editor.Draft.name))
            editor.Draft.name = _localStorage.GetFreeName(DefaultSpellName);
    }

    private void HandleSpellNameEdited(string value) {
        if (string.IsNullOrWhiteSpace(value)) {
            // Без имени нельзя, возвращаем прежнее
            SyncSpellNameInput();
            return;
        }

        editor.Draft.name = value.Trim();
    }

    private void HandleSpellWordsEdited(string value) {
        editor.Draft.words = value.Trim();
        RefreshValidationText();
    }

    private void SyncSpellNameInput() {
        var value = string.IsNullOrWhiteSpace(editor.Draft.name) ? DefaultSpellName : editor.Draft.name;
        editor.Draft.name = value;
        if (spellNameInput != null)
            spellNameInput.text = value;
        spellWordsInput.text = editor.Draft.words;
    }

    private void SetStatus(string text) {
        _replaceConfirmName = string.Empty;
        statusText.text = text;
    }

    private void HandleLoadoutSelectionChanged(string fileName, bool isSelectedForLoadout) {
        if (_localStorage.SetSelectedForLoadout(fileName, isSelectedForLoadout, out var error)) {
            RefreshSavedSpells();
            SetStatus(isSelectedForLoadout ? "Added to loadout" : "Removed from loadout");
            return;
        }

        SetStatus("Loadout mark failed: " + error);
    }
}