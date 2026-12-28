using System;
using System.Collections.Generic;
using UnityEngine;

public class RuneCraftEditor : MonoBehaviour {
    [SerializeField] private RuneGlyphList glyphCatalog;
    [SerializeField] private SpellDefinition baseSpellTemplate;

    [SerializeField] private RuneSpellDraft draft = new RuneSpellDraft {
        name = "New Rune Spell",
        version = 1,
        board = new RuneBoardData(),
        updatedAtUtc = "",
    };

    private readonly List<string> _selection = new List<string>();
    private readonly Stack<RuneBoardData> _undo = new Stack<RuneBoardData>();
    private readonly Stack<RuneBoardData> _redo = new Stack<RuneBoardData>();
    private RuneBoardService _boardService;
    private RuneSpellAssembler _spellAssembler;
    private RuneSpellCompiler _spellCompiler;
    private bool _selectionDragMoveActive;
    private bool _selectionDragMoveSnapshotPushed;

    public struct RuneGlyphPlacementInput {
        public string GlyphId;
        public HexCoord Anchor;
        public int Rotation;
    }

    public RuneSpellDraft Draft => draft;
    public IReadOnlyList<RuneGlyphDefinition> GlyphCatalog => glyphCatalog.items;
    public IReadOnlyList<string> Selection => _selection;

    /** Растет при каждом изменении рун на поле */
    public int BoardVersion { get; private set; }

    private void Awake() {
        draft.board.radius = glyphCatalog.boardRadius;
        _boardService = new RuneBoardService(glyphCatalog.items);
        _spellAssembler = new RuneSpellAssembler(glyphCatalog.items);
        _spellCompiler = new RuneSpellCompiler(glyphCatalog, baseSpellTemplate);
        _boardService.RebuildAutoLinks(draft.board);
        StampTime();

        var lastDraft = PlayerPrefs.GetString("Draft", null);
        if (lastDraft != null) {
            LoadDraftJson(lastDraft);
        }
    }

    private float timer;

    private void FixedUpdate() {
        if (timer < 5f) {
            timer += Time.deltaTime;
            return;
        }

        StoreDraft();
        timer = 0f;
    }

    private void OnDisable() {
        // Экран закрыли, последние правки еще могли не записаться
        StoreDraft();
    }

    private void StoreDraft() {
        PlayerPrefs.SetString("Draft", SaveDraftJson(false));
    }

    public bool TryAddGlyph(string glyphId, HexCoord anchor, int rotation = 0) {
        var before = draft.board.Clone();
        if (!_boardService.TryPlaceGlyph(draft.board, glyphId, anchor, rotation, out var placementId))
            return false;

        PushSnapshot(before);
        _selection.Clear();
        _selection.Add(placementId);
        CommitBoard();
        return true;
    }

    public bool CanAddGlyph(string glyphId, HexCoord anchor, int rotation) {
        return _boardService.CanPlaceGlyph(draft.board, glyphId, anchor, rotation);
    }

    public bool TryPasteGlyphs(IReadOnlyList<RuneGlyphPlacementInput> glyphsToPlace) {
        if (glyphsToPlace == null || glyphsToPlace.Count == 0)
            return false;

        var before = draft.board.Clone();
        var placedIds = new List<string>(glyphsToPlace.Count);
        for (var i = 0; i < glyphsToPlace.Count; i++) {
            var input = glyphsToPlace[i];
            if (!_boardService.TryPlaceGlyph(draft.board, input.GlyphId, input.Anchor, input.Rotation,
                    out var placementId)) {
                // Часть рун уже могла встать на поле
                draft.board = before;
                return false;
            }

            placedIds.Add(placementId);
        }

        PushSnapshot(before);
        _selection.Clear();
        for (var i = 0; i < placedIds.Count; i++) {
            _selection.Add(placedIds[i]);
        }

        CommitBoard();
        return true;
    }

    public bool TryMoveSelection(HexCoord delta) {
        if (_selection.Count == 0)
            return false;

        var before = draft.board.Clone();
        if (!_boardService.TryMoveGroup(draft.board, _selection, delta))
            return false;

        PushSelectionSnapshot(before);
        CommitBoard();
        return true;
    }

    public void BeginSelectionDragMove() {
        _selectionDragMoveActive = true;
        _selectionDragMoveSnapshotPushed = false;
    }

    public void EndSelectionDragMove() {
        _selectionDragMoveActive = false;
        _selectionDragMoveSnapshotPushed = false;
    }

    /** При отказе blockingPlacementId - руна, которая мешает, или пусто, если не хватает поля */
    public bool TryRotateSelection(int clockwiseSteps, HexCoord pivot, out string blockingPlacementId) {
        blockingPlacementId = string.Empty;
        if (_selection.Count == 0)
            return false;

        var before = draft.board.Clone();
        if (!_boardService.TryRotateGroup(draft.board, _selection, pivot, clockwiseSteps, out blockingPlacementId))
            return false;

        PushSelectionSnapshot(before);
        CommitBoard();
        return true;
    }

    public bool DeleteSelection() {
        if (_selection.Count == 0)
            return false;

        var before = draft.board.Clone();
        var removedAny = false;
        for (var i = 0; i < _selection.Count; i++) {
            removedAny |= _boardService.RemoveGlyph(draft.board, _selection[i]);
        }

        if (!removedAny)
            return false;

        // Если руну донесли до палитры, отмена сразу вернет ее туда, откуда взяли
        PushSelectionSnapshot(before);
        _selection.Clear();
        CommitBoard();
        return true;
    }

    public void SetSelection(IReadOnlyList<string> placementIds) {
        _selection.Clear();
        for (var i = 0; i < placementIds.Count; i++) {
            _selection.Add(placementIds[i]);
        }
    }

    public bool Undo() {
        if (_undo.Count == 0)
            return false;

        EndSelectionDragMove();

        _redo.Push(draft.board.Clone());
        draft.board = _undo.Pop();
        _selection.Clear();
        CommitBoard();
        return true;
    }

    public bool Redo() {
        if (_redo.Count == 0)
            return false;

        EndSelectionDragMove();

        _undo.Push(draft.board.Clone());
        draft.board = _redo.Pop();
        _selection.Clear();
        CommitBoard();
        return true;
    }

    public string SaveDraftJson(bool pretty = true) {
        StampTime();
        return SpellJsonSerializer.ToJson(draft, pretty);
    }

    public void LoadDraft(RuneSpellDraft loadedDraft) {
        draft = loadedDraft ?? new RuneSpellDraft();
        if (draft.board == null) {
            draft.board = new RuneBoardData();
        }
        draft.board.radius = glyphCatalog.boardRadius;
        ValidateAndSanitizeBoard(draft.board);
        _undo.Clear();
        _redo.Clear();
        EndSelectionDragMove();
        _selection.Clear();
        CommitBoard();
    }

    public void LoadDraftJson(string json) {
        var loaded = SpellJsonSerializer.FromJson<RuneSpellDraft>(json);
        LoadDraft(loaded);
    }

    public bool ValidateGraph() {
        return !_boardService.HasCycle(draft.board);
    }

    /** Собирает сохраненное заклинание, не открывая его на поле */
    public bool TryBuildDraft(RuneSpellDraft other, out SpellDefinition spell, out string error) {
        return _spellCompiler.TryCompile(other, out spell, out error) &&
               RuneSpellCompiler.TryToPayload(other, out _, out error);
    }

    public bool TryBuildSpell(out SpellDefinition spell, out string error, out string failedPlacementId) {
        if (!_spellCompiler.TryCompile(draft, out spell, out error, out failedPlacementId))
            return false;

        return RuneSpellCompiler.TryToPayload(draft, out _, out error);
    }

    public bool TryCalculateSpellCost(out RuneSpellCostResult cost, out string error) {
        _boardService.RebuildAutoLinks(draft.board);
        return _spellAssembler.TryCalculateMainChainCost(draft.board, out cost, out error);
    }

    /** Вызывать только после удачного действия, иначе отказ сотрет историю повтора */
    private void PushSnapshot(RuneBoardData before) {
        _undo.Push(before);
        _redo.Clear();
    }

    /** Одно перетаскивание - один шаг отмены */
    private void PushSelectionSnapshot(RuneBoardData before) {
        if (_selectionDragMoveActive && _selectionDragMoveSnapshotPushed)
            return;

        PushSnapshot(before);
        _selectionDragMoveSnapshotPushed = _selectionDragMoveActive;
    }

    private void CommitBoard() {
        _boardService.RebuildAutoLinks(draft.board);
        BoardVersion++;
        StampTime();
    }

    private void ValidateAndSanitizeBoard(RuneBoardData board) {
        var validGlyphs = new List<RunePlacedGlyph>();
        var occupied = new HashSet<HexCoord>();

        for (var i = 0; i < board.glyphs.Count; i++) {
            var glyph = board.glyphs[i];
            if (!glyphCatalog.items.Exists(g => g != null && g.enabled && g.glyphId == glyph.glyphId))
                continue;

            var cells = new List<HexCoord>(_boardService.OccupiedCells(glyph));

            var outOfBounds = false;
            foreach (var cell in cells) {
                var aq = Math.Abs(cell.q);
                var ar = Math.Abs(cell.r);
                var as_ = Math.Abs(cell.s);
                if (Math.Max(aq, Math.Max(ar, as_)) > board.radius) {
                    outOfBounds = true;
                    break;
                }
            }

            if (outOfBounds)
                continue;

            var overlaps = false;
            foreach (var cell in cells) {
                if (occupied.Contains(cell)) {
                    overlaps = true;
                    break;
                }
            }

            if (overlaps)
                continue;

            foreach (var cell in cells)
                occupied.Add(cell);

            validGlyphs.Add(glyph);
        }

        board.glyphs = validGlyphs;
        board.links.Clear();
    }

    private void StampTime() {
        draft.updatedAtUtc = DateTime.UtcNow.ToString("dd MMMM yy HH:mm");
    }
}