using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;

/**
 * Черновик -> заклинание. Один код для редактора, лобби, сервера и остальных клиентов,
 * поэтому проверка до отправки совпадает с проверкой на сервере
 */
public class RuneSpellCompiler {
    private readonly RuneBoardService _boardService;
    private readonly RuneSpellAssembler _assembler;
    private readonly SpellDefinition _baseTemplate;
    private readonly int _boardRadius;

    public RuneSpellCompiler(RuneGlyphList catalog, SpellDefinition baseTemplate) {
        _boardService = new RuneBoardService(catalog.items);
        _assembler = new RuneSpellAssembler(catalog.items);
        _baseTemplate = baseTemplate;
        _boardRadius = catalog.boardRadius;
    }

    public bool TryCompile(RuneSpellDraft draft, out SpellDefinition spell, out string error) {
        return TryCompile(draft, out spell, out error, out _);
    }

    /** failedPlacementId - руна, из-за которой заклинание не собралось. Пусто, если дело не в одной руне */
    public bool TryCompile(
        RuneSpellDraft draft, out SpellDefinition spell, out string error, out string failedPlacementId
    ) {
        draft.board.radius = _boardRadius;
        _boardService.RebuildAutoLinks(draft.board);
        if (!_assembler.TryAssemble(draft.board, _baseTemplate, out spell, out error, out failedPlacementId))
            return false;

        if (!string.IsNullOrWhiteSpace(draft.name))
            spell.spellName = draft.name.Trim();
        // Игрок вводит слова один раз, для того языка, на котором говорит
        spell.words = draft.SplitWords();
        spell.wordsRu = spell.words;
        return true;
    }

    public static bool TryToPayload(RuneSpellDraft draft, out FixedString4096Bytes payload, out string error) {
        payload = default;
        error = string.Empty;

        // Связи получатель строит сам, без них в сообщение помещается больше рун
        var board = draft.board.Clone();
        board.links.Clear();
        var json = SpellJsonSerializer.ToJson(new RuneSpellDraft {
            name = draft.name,
            words = draft.words,
            version = draft.version,
            board = board,
            updatedAtUtc = draft.updatedAtUtc,
        });
        if (Encoding.UTF8.GetByteCount(json) > FixedString4096Bytes.UTF8MaxLengthInBytes) {
            error = "Too many runes to use in battle.";
            return false;
        }

        payload = new FixedString4096Bytes(json);
        return true;
    }

    public static bool TryFromPayload(FixedString4096Bytes payload, out RuneSpellDraft draft) {
        draft = null;
        try {
            draft = SpellJsonSerializer.FromJson<RuneSpellDraft>(payload.ToString());
        } catch (Exception) {
            return false;
        }

        if (draft?.board?.glyphs == null || draft.board.glyphs.Exists(g => g?.glyphId == null))
            return false;

        draft.board.links = new List<RuneLink>();
        return true;
    }
}
