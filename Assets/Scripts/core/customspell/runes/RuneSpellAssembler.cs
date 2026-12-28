using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class RuneSpellAssembler {
    private readonly Dictionary<string, RuneGlyphDefinition> _glyphCatalog;

    public RuneSpellAssembler(IEnumerable<RuneGlyphDefinition> glyphCatalog) {
        _glyphCatalog = new Dictionary<string, RuneGlyphDefinition>();
        foreach (var glyph in glyphCatalog) {
            if (glyph == null || string.IsNullOrWhiteSpace(glyph.glyphId))
                continue;
            _glyphCatalog[glyph.glyphId] = glyph;
        }
    }

    public bool TryAssemble(
        RuneBoardData board,
        SpellDefinition baseTemplate, 
        out SpellDefinition spell,
        out string error
    ) {
        return TryAssemble(board, baseTemplate, out spell, out error, out _);
    }

    /** failedPlacementId - руна, из-за которой заклинание не собралось. Пусто, если дело не в одной руне */
    public bool TryAssemble(
        RuneBoardData board,
        SpellDefinition baseTemplate,
        out SpellDefinition spell,
        out string error,
        out string failedPlacementId
    ) {
        spell = null;
        error = string.Empty;
        failedPlacementId = string.Empty;

        if (board == null) {
            error = R.Rune("error.emptyBoard");
            return false;
        }

        if (baseTemplate == null) {
            error = R.Rune("error.noTemplate");
            return false;
        }

        if (board.glyphs == null || board.glyphs.Count == 0) {
            error = R.Rune("error.emptyBoard");
            return false;
        }

        var placedById = BuildPlacedMap(board);
        var glyphByPlacementId = ResolveGlyphs(placedById, out error);
        if (glyphByPlacementId == null)
            return false;

        var outgoing = BuildOutgoing(board, placedById);
        var incoming = BuildIncoming(board, placedById);

        var triggerId = SelectTrigger(glyphByPlacementId, outgoing);
        var coreId = SelectCore(glyphByPlacementId, triggerId, outgoing);
        coreId = FollowToSpellReceiver(coreId, glyphByPlacementId, outgoing);
        if (string.IsNullOrWhiteSpace(coreId)) {
            error = R.Rune("error.noCore");
            return false;
        }

        var activeBranches = new HashSet<string>();
        var assembled = TryAssembleBranch(
            coreId,
            triggerId,
            baseTemplate,
            placedById,
            glyphByPlacementId,
            outgoing,
            incoming,
            activeBranches,
            out spell,
            out error,
            out failedPlacementId
        );
        if (!assembled)
            return false;

        if (!TryCalculateMainChainCost(board, out var result, out error))
            return false;

        spell.manaCost = result.totalCost;
        return true;
    }

    public bool TryCalculateMainChainCost(RuneBoardData board, out RuneSpellCostResult result, out string error) {
        result = new RuneSpellCostResult();
        error = string.Empty;

        if (board == null) {
            error = R.Rune("error.emptyBoard");
            return false;
        }

        if (board.glyphs == null || board.glyphs.Count == 0) {
            error = R.Rune("error.emptyBoard");
            return false;
        }

        var placedById = BuildPlacedMap(board);
        var glyphByPlacementId = ResolveGlyphs(placedById, out error);
        if (glyphByPlacementId == null)
            return false;

        var outgoing = BuildOutgoing(board, placedById);
        var incoming = BuildIncoming(board, placedById);

        var triggerId = SelectTrigger(glyphByPlacementId, outgoing);
        var coreId = SelectCore(glyphByPlacementId, triggerId, outgoing);
        coreId = FollowToSpellReceiver(coreId, glyphByPlacementId, outgoing);
        if (string.IsNullOrWhiteSpace(coreId)) {
            error = R.Rune("error.noCore");
            return false;
        }

        var mainChain = new List<string>();
        var addedPlacements = new HashSet<string>();
        var activeBranches = new HashSet<string>();
        if (!TryCollectCostPlacementsRecursive(
                coreId,
                triggerId,
                glyphByPlacementId,
                outgoing,
                incoming,
                activeBranches,
                addedPlacements,
                mainChain,
                out error
            )) {
            return false;
        }

        var copiesByGlyphId = new Dictionary<string, int>();
        var lineIndexByGlyphId = new Dictionary<string, int>();

        for (var i = 0; i < mainChain.Count; i++) {
            var placementId = mainChain[i];
            var glyph = glyphByPlacementId[placementId];
            var glyphId = glyph.glyphId;

            copiesByGlyphId.TryGetValue(glyphId, out var copyIndex);
            var multiplier = Mathf.Pow(1f + glyph.repeatCostPercent * 0.01f, copyIndex);
            var itemCost = glyph.baseCost * multiplier;

            result.totalCost += itemCost;
            result.placements.Add(placementId);

            if (!lineIndexByGlyphId.TryGetValue(glyphId, out var lineIndex)) {
                lineIndex = result.lines.Count;
                lineIndexByGlyphId[glyphId] = lineIndex;
                result.lines.Add(new RuneSpellCostLine {
                    glyphId = glyphId,
                    count = 1,
                    totalCost = itemCost,
                });
            } else {
                var line = result.lines[lineIndex];
                line.count += 1;
                line.totalCost += itemCost;
                result.lines[lineIndex] = line;
            }

            copiesByGlyphId[glyphId] = copyIndex + 1;
        }

        return true;
    }

    public static SpellDefinition CloneSpell(SpellDefinition source) {
        var json = SpellJsonSerializer.ToJson(source);
        return SpellJsonSerializer.FromJson<SpellDefinition>(json);
    }

    private static Dictionary<string, RunePlacedGlyph> BuildPlacedMap(RuneBoardData board) {
        var map = new Dictionary<string, RunePlacedGlyph>(board.glyphs.Count);
        for (var i = 0; i < board.glyphs.Count; i++) {
            var placed = board.glyphs[i];
            if (string.IsNullOrWhiteSpace(placed.placementId))
                continue;
            map[placed.placementId] = placed;
        }

        return map;
    }

    private Dictionary<string, RuneGlyphDefinition> ResolveGlyphs(
        Dictionary<string, RunePlacedGlyph> placedById, out string error
    ) {
        error = string.Empty;
        var map = new Dictionary<string, RuneGlyphDefinition>(placedById.Count);

        foreach (var pair in placedById) {
            var glyphId = pair.Value.glyphId;
            if (!_glyphCatalog.TryGetValue(glyphId, out var glyph)) {
                error = R.Rune("error.unknownRune", glyphId);
                return null;
            }

            map[pair.Key] = glyph;
        }

        return map;
    }

    private static Dictionary<string, List<RuneLink>> BuildOutgoing(
        RuneBoardData board, Dictionary<string, RunePlacedGlyph> placedById
    ) {
        var map = new Dictionary<string, List<RuneLink>>(placedById.Count);
        foreach (var placementId in placedById.Keys) {
            map[placementId] = new List<RuneLink>();
        }

        if (board.links == null)
            return map;

        for (var i = 0; i < board.links.Count; i++) {
            var link = board.links[i];
            if (!placedById.ContainsKey(link.fromPlacementId) || !placedById.ContainsKey(link.toPlacementId))
                continue;
            map[link.fromPlacementId].Add(link);
        }

        return map;
    }

    private static Dictionary<string, List<RuneLink>> BuildIncoming(
        RuneBoardData board, Dictionary<string, RunePlacedGlyph> placedById
    ) {
        var map = new Dictionary<string, List<RuneLink>>(placedById.Count);
        foreach (var placementId in placedById.Keys) {
            map[placementId] = new List<RuneLink>();
        }

        if (board.links == null)
            return map;

        for (var i = 0; i < board.links.Count; i++) {
            var link = board.links[i];
            if (!placedById.ContainsKey(link.fromPlacementId) || !placedById.ContainsKey(link.toPlacementId))
                continue;
            map[link.toPlacementId].Add(link);
        }

        return map;
    }

    private static string SelectTrigger(
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> outgoing
    ) {
        var bestId = string.Empty;
        var bestScore = int.MinValue;

        foreach (var pair in glyphByPlacementId) {
            if (pair.Value.glyphType != RuneGlyphType.Trigger)
                continue;

            var score = 0;
            if (outgoing.TryGetValue(pair.Key, out var links))
                score += links.Count;
            if (score > bestScore || (score == bestScore && string.CompareOrdinal(pair.Key, bestId) < 0)) {
                bestScore = score;
                bestId = pair.Key;
            }
        }

        return bestId;
    }

    private static string SelectCore(
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId, string triggerId,
        IReadOnlyDictionary<string, List<RuneLink>> outgoing
    ) {
        if (!string.IsNullOrWhiteSpace(triggerId) && outgoing.TryGetValue(triggerId, out var triggerLinks)) {
            for (var i = 0; i < triggerLinks.Count; i++) {
                var targetId = triggerLinks[i].toPlacementId;
                if (!glyphByPlacementId.TryGetValue(targetId, out var target))
                    continue;
                if (target.glyphType == RuneGlyphType.Core)
                    return targetId;
            }
        }

        var bestId = string.Empty;
        foreach (var pair in glyphByPlacementId) {
            if (pair.Value.glyphType != RuneGlyphType.Core)
                continue;
            if (string.IsNullOrWhiteSpace(bestId) || string.CompareOrdinal(pair.Key, bestId) < 0)
                bestId = pair.Key;
        }

        return bestId;
    }

    /**
     * Если выбранное ядро само служит входом для призыва, то основное заклинание - призыв
     */
    private static string FollowToSpellReceiver(
        string coreId,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> outgoing
    ) {
        if (string.IsNullOrWhiteSpace(coreId))
            return coreId;

        var result = coreId;
        var current = coreId;
        var throughTrigger = false;
        var seen = new HashSet<string> { coreId };

        // У руны только один выход, поэтому путь не ветвится
        while (outgoing.TryGetValue(current, out var links) && links.Count > 0) {
            current = links[0].toPlacementId;
            if (!seen.Add(current) || !glyphByPlacementId.TryGetValue(current, out var glyph))
                break;

            if (glyph.glyphType == RuneGlyphType.Trigger) {
                throughTrigger = true;
                continue;
            }

            if (glyph.glyphType != RuneGlyphType.Core)
                continue;
            // Призыв, подключенный к ядру без триггера, доходит до сборки и дает там понятную ошибку
            if (!throughTrigger && !glyph.RequiresSpellInput && !glyphByPlacementId[result].RequiresSpellInput)
                break;

            result = current;
            throughTrigger = false;
        }

        return result;
    }

    /**
     * Ядро, которое подключено ко входу призыва. Для остальных ядер inputCoreId пустой
     */
    private static bool TrySelectInputCore(
        string coreId,
        IReadOnlyList<string> executionOrder,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> incoming,
        out string inputCoreId,
        out string error,
        out string failedPlacementId
    ) {
        inputCoreId = string.Empty;
        error = string.Empty;
        failedPlacementId = string.Empty;
        var core = glyphByPlacementId[coreId];

        if (!core.RequiresSpellInput) {
            for (var i = 0; i < executionOrder.Count; i++) {
                var glyph = glyphByPlacementId[executionOrder[i]];
                if (!glyph.RequiresSpellInput)
                    continue;
                error = R.Rune("error.onlyThroughTrigger", RuneText.Name(glyph), RuneText.Name(core));
                failedPlacementId = executionOrder[i];
                return false;
            }

            return true;
        }

        for (var i = 0; i < executionOrder.Count; i++) {
            var links = incoming[executionOrder[i]];
            for (var l = 0; l < links.Count; l++) {
                var sourceId = links[l].fromPlacementId;
                if (glyphByPlacementId[sourceId].glyphType != RuneGlyphType.Core)
                    continue;
                if (!string.IsNullOrEmpty(inputCoreId)) {
                    error = R.Rune("error.oneInput", RuneText.Name(core));
                    failedPlacementId = sourceId;
                    return false;
                }

                inputCoreId = sourceId;
            }
        }

        if (string.IsNullOrEmpty(inputCoreId)) {
            error = R.Rune("error.needsInput", RuneText.Name(core));
            failedPlacementId = coreId;
            return false;
        }

        return true;
    }

    private static string SelectCoreIncoming(
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId, string triggerId,
        IReadOnlyDictionary<string, List<RuneLink>> incoming
    ) {
        if (!string.IsNullOrWhiteSpace(triggerId) && incoming.TryGetValue(triggerId, out var triggerLinks)) {
            for (var i = 0; i < triggerLinks.Count; i++) {
                var targetId = triggerLinks[i].fromPlacementId;
                if (!glyphByPlacementId.TryGetValue(targetId, out var target))
                    continue;
                if (target.glyphType == RuneGlyphType.Core)
                    return targetId;
            }
        }

        var bestId = string.Empty;
        foreach (var pair in glyphByPlacementId) {
            if (pair.Value.glyphType != RuneGlyphType.Core)
                continue;
            if (string.IsNullOrWhiteSpace(bestId) || string.CompareOrdinal(pair.Key, bestId) < 0)
                bestId = pair.Key;
        }

        return bestId;
    }

    private bool TryAssembleBranch(
        string coreId,
        string sourceTriggerId,
        SpellDefinition baseTemplate,
        IReadOnlyDictionary<string, RunePlacedGlyph> placedById,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> outgoing,
        IReadOnlyDictionary<string, List<RuneLink>> incoming,
        HashSet<string> activeBranches,
        out SpellDefinition spell,
        out string error,
        out string failedPlacementId
    ) {
        spell = null;
        error = string.Empty;
        failedPlacementId = string.Empty;

        var branchKey = string.IsNullOrWhiteSpace(sourceTriggerId)
            ? $"root:{coreId}"
            : $"{sourceTriggerId}->{coreId}";
        if (!activeBranches.Add(branchKey)) {
            error = DescribeRepeatedBranch(sourceTriggerId, glyphByPlacementId);
            failedPlacementId = string.IsNullOrWhiteSpace(sourceTriggerId) ? coreId : sourceTriggerId;
            return false;
        }

        try {
            var executionOrder = BuildExecutionOrder(coreId, glyphByPlacementId, outgoing, incoming);
            if (executionOrder.Count == 0) {
                error = R.Rune("error.noCore");
                return false;
            }

            if (!TrySelectInputCore(coreId, executionOrder, glyphByPlacementId, incoming, out var inputCoreId, out error,
                    out failedPlacementId))
                return false;

            SpellDefinition inputSpell = null;
            if (!string.IsNullOrEmpty(inputCoreId) && !TryAssembleBranch(
                    inputCoreId,
                    string.Empty,
                    baseTemplate,
                    placedById,
                    glyphByPlacementId,
                    outgoing,
                    incoming,
                    activeBranches,
                    out inputSpell,
                    out error,
                    out failedPlacementId
                )) {
                return false;
            }

            spell = CloneSpell(baseTemplate);
            var coreGlyph = glyphByPlacementId[coreId];
            spell.glyphs = new List<RuneGlyphDefinition>();
            spell.spellName = $"Crafted_{coreGlyph.glyphId}_{coreId}_{executionOrder.GetHashCode()}";
            var context = new RuneGlyphContext {
                baseSpell = baseTemplate,
                workingSpell = spell,
                glyphByPlacementId = glyphByPlacementId,
                placedById = placedById,
                outgoingLinks = outgoing,
                incomingLinks = incoming,
                triggerGlyph = !string.IsNullOrWhiteSpace(sourceTriggerId) &&
                               glyphByPlacementId.ContainsKey(sourceTriggerId)
                    ? glyphByPlacementId[sourceTriggerId]
                    : null,
                coreGlyph = coreGlyph,
            };

            for (var i = 0; i < executionOrder.Count; i++) {
                var placementId = executionOrder[i];
                var glyph = glyphByPlacementId[placementId];
                context.currentPlacedGlyph = placedById[placementId];
                context.currentGlyph = glyph;
                context.nestedSpell = placementId == coreId ? inputSpell : null;
                if (glyph.glyphType == RuneGlyphType.Core)
                    context.coreGlyph = glyph;

                if (!ValidateGlyphTags(context, glyph) || !glyph.Apply(context)) {
                    error = DescribeFailure(context, glyph);
                    failedPlacementId = placementId;
                    return false;
                }

                AddGlyphTags(context, glyph);

                context.appliedPlacements.Add(placementId);
                spell.glyphs.Add(glyph);
            }

            if (context.coreGlyph == null) {
                error = R.Rune("error.noCore");
                return false;
            }

            if (context.errors.Count > 0) {
                error = context.errors[0];
                failedPlacementId = coreId;
                return false;
            }

            var childTriggers = CollectChildTriggers(executionOrder, glyphByPlacementId, incoming);
            for (var i = 0; i < childTriggers.Count; i++) {
                var childTriggerId = childTriggers[i];
                var childCoreId = SelectCoreIncoming(glyphByPlacementId, childTriggerId, incoming);
                if (string.IsNullOrWhiteSpace(childCoreId)) {
                    error = R.Rune("error.needsInput", RuneText.Name(glyphByPlacementId[childTriggerId]));
                    return false;
                }

                if (!TryAssembleBranch(
                        childCoreId,
                        childTriggerId,
                        baseTemplate,
                        placedById,
                        glyphByPlacementId,
                        outgoing,
                        incoming,
                        activeBranches,
                        out var nestedSpell,
                        out error,
                        out failedPlacementId
                    )) {
                    return false;
                }

                var triggerGlyph = glyphByPlacementId[childTriggerId];
                context.currentPlacedGlyph = placedById[childTriggerId];
                context.currentGlyph = triggerGlyph;
                context.triggerGlyph = triggerGlyph;
                context.nestedSpell = nestedSpell;

                if (!ValidateGlyphTags(context, triggerGlyph) || !triggerGlyph.Apply(context)) {
                    error = DescribeFailure(context, triggerGlyph);
                    failedPlacementId = childTriggerId;
                    return false;
                }

                AddGlyphTags(context, triggerGlyph);

                context.appliedPlacements.Add(childTriggerId);
                spell.glyphs.Add(triggerGlyph);
            }

            if (context.IsSelf() && spell.effects.Count == 0) {
                error = R.Rune("error.needsElement", RuneText.Name(coreGlyph));
                failedPlacementId = coreId;
                return false;
            }

            if (context.IsSelf() && spell.effects.Exists(it => it.effect.BlocksIncomingStatuses) &&
                spell.effects.Exists(it => !it.effect.BlocksIncomingStatuses)) {
                // Иммунитет снял бы остальные баффы или не пустил бы их, смотря что наложилось раньше
                error = R.Rune("error.immunityAlone");
                failedPlacementId = coreId;
                return false;
            }

            spell.Validate();
            if (!HasValidCorePayload(spell)) {
                error = R.Rune("error.badCore", RuneText.Name(coreGlyph));
                failedPlacementId = coreId;
                return false;
            }
            spell.tags = context.activeTags.ToArray();

            return true;
        } finally {
            activeBranches.Remove(branchKey);
        }
    }

    private static bool TryCollectCostPlacementsRecursive(
        string coreId,
        string sourceTriggerId,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> outgoing,
        IReadOnlyDictionary<string, List<RuneLink>> incoming,
        HashSet<string> activeBranches,
        HashSet<string> addedPlacements,
        List<string> collectedPlacements,
        out string error
    ) {
        error = string.Empty;

        var branchKey = string.IsNullOrWhiteSpace(sourceTriggerId)
            ? $"root:{coreId}"
            : $"{sourceTriggerId}->{coreId}";
        if (!activeBranches.Add(branchKey)) {
            error = DescribeRepeatedBranch(sourceTriggerId, glyphByPlacementId);
            return false;
        }

        try {
            var executionOrder = BuildExecutionOrder(coreId, glyphByPlacementId, outgoing, incoming);
            if (executionOrder.Count == 0) {
                error = R.Rune("error.noCore");
                return false;
            }

            if (!TrySelectInputCore(coreId, executionOrder, glyphByPlacementId, incoming, out var inputCoreId, out error, out _))
                return false;

            for (var i = 0; i < executionOrder.Count; i++) {
                var placementId = executionOrder[i];
                if (addedPlacements.Add(placementId))
                    collectedPlacements.Add(placementId);
            }

            if (!string.IsNullOrEmpty(inputCoreId) && !TryCollectCostPlacementsRecursive(
                    inputCoreId,
                    string.Empty,
                    glyphByPlacementId,
                    outgoing,
                    incoming,
                    activeBranches,
                    addedPlacements,
                    collectedPlacements,
                    out error
                )) {
                return false;
            }

            var childTriggers = CollectChildTriggers(executionOrder, glyphByPlacementId, incoming);
            for (var i = 0; i < childTriggers.Count; i++) {
                var childTriggerId = childTriggers[i];
                if (addedPlacements.Add(childTriggerId))
                    collectedPlacements.Add(childTriggerId);

                var childCoreId = SelectCoreIncoming(glyphByPlacementId, childTriggerId, incoming);
                if (string.IsNullOrWhiteSpace(childCoreId)) {
                    error = R.Rune("error.needsInput", RuneText.Name(glyphByPlacementId[childTriggerId]));
                    return false;
                }

                if (!TryCollectCostPlacementsRecursive(
                        childCoreId,
                        childTriggerId,
                        glyphByPlacementId,
                        outgoing,
                        incoming,
                        activeBranches,
                        addedPlacements,
                        collectedPlacements,
                        out error
                    )) {
                    return false;
                }
            }

            return true;
        } finally {
            activeBranches.Remove(branchKey);
        }
    }

    private static List<string> BuildExecutionOrder(
        string coreId,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> outgoing,
        IReadOnlyDictionary<string, List<RuneLink>> incoming
    ) {
        var sequence = new List<string>(glyphByPlacementId.Count);
        if (string.IsNullOrWhiteSpace(coreId) || !glyphByPlacementId.ContainsKey(coreId))
            return sequence;

        var reachable = CollectReachableWithoutTriggers(coreId, glyphByPlacementId, outgoing);
        var reachable2 = CollectReachableWithoutTriggersIncoming(coreId, glyphByPlacementId, incoming);
        for (var i = 0; i < reachable2.Count; i++) {
            var node = reachable2[i];
            if (!glyphByPlacementId.ContainsKey(node))
                continue;
            if (glyphByPlacementId[node].glyphType == RuneGlyphType.Trigger)
                continue;
            sequence.Add(node);
        }

        sequence.Sort((left, right) => {
            var leftType = (int)glyphByPlacementId[left].glyphType;
            var rightType = (int)glyphByPlacementId[right].glyphType;
            if (leftType != rightType)
                return leftType.CompareTo(rightType);
            return 0;
        });

        return sequence;
    }

    private static List<string> CollectReachableWithoutTriggers(
        string startId,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> outgoing
    ) {
        var ordered = new List<string>();
        if (string.IsNullOrWhiteSpace(startId) || !outgoing.ContainsKey(startId))
            return ordered;

        var queue = new Queue<string>();
        var seen = new HashSet<string> { startId };
        queue.Enqueue(startId);

        while (queue.Count > 0) {
            var current = queue.Dequeue();
            ordered.Add(current);
            var links = outgoing[current];
            for (var i = 0; i < links.Count; i++) {
                var next = links[i].toPlacementId;
                if (string.IsNullOrWhiteSpace(next))
                    continue;
                if (!outgoing.ContainsKey(next))
                    continue;
                if (!glyphByPlacementId.ContainsKey(next))
                    continue;
                if (glyphByPlacementId[next].glyphType == RuneGlyphType.Trigger)
                    continue;
                if (!seen.Add(next))
                    continue;
                queue.Enqueue(next);
            }
        }

        return ordered;
    }

    private static List<string> CollectReachableWithoutTriggersIncoming(
        string startId,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> incoming
    ) {
        var ordered = new List<string>();
        if (string.IsNullOrWhiteSpace(startId) || !incoming.ContainsKey(startId))
            return ordered;

        // Ядро на входе призыва - отдельное заклинание со своими рунами
        var stopAtCores = glyphByPlacementId[startId].RequiresSpellInput;
        var queue = new Queue<string>();
        var seen = new HashSet<string> { startId };
        queue.Enqueue(startId);

        while (queue.Count > 0) {
            var current = queue.Dequeue();
            ordered.Add(current);
            var links = incoming[current];
            for (var i = 0; i < links.Count; i++) {
                var next = links[i].fromPlacementId;
                if (string.IsNullOrWhiteSpace(next))
                    continue;
                if (!incoming.ContainsKey(next))
                    continue;
                if (!glyphByPlacementId.ContainsKey(next))
                    continue;
                if (glyphByPlacementId[next].glyphType == RuneGlyphType.Trigger)
                    continue;
                if (stopAtCores && glyphByPlacementId[next].glyphType == RuneGlyphType.Core)
                    continue;
                if (!seen.Add(next))
                    continue;
                queue.Enqueue(next);
            }
        }

        return ordered;
    }

    private static List<string> CollectChildTriggers(
        IReadOnlyList<string> parentExecutionOrder,
        IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId,
        IReadOnlyDictionary<string, List<RuneLink>> incoming
    ) {
        var list = new List<string>();
        var added = new HashSet<string>();

        for (var i = 0; i < parentExecutionOrder.Count; i++) {
            var sourceId = parentExecutionOrder[i];
            if (!incoming.TryGetValue(sourceId, out var links))
                continue;

            for (var l = 0; l < links.Count; l++) {
                var triggerId = links[l].fromPlacementId;
                if (!glyphByPlacementId.TryGetValue(triggerId, out var triggerGlyph))
                    continue;
                if (triggerGlyph.glyphType != RuneGlyphType.Trigger)
                    continue;
                if (added.Add(triggerId))
                    list.Add(triggerId);
            }
        }

        list.Sort(string.CompareOrdinal);
        return list;
    }

    private static bool HasValidCorePayload(SpellDefinition spell) {
        if (spell == null)
            return false;

        switch (spell.coreType) {
            case CoreType.Projectile:
                return spell.projectile != null;
            case CoreType.Zone:
                return spell.zone != null;
            case CoreType.Beam:
                return spell.beam != null;
            case CoreType.Summon:
                return spell.summon != null;
            case CoreType.Self:
                return spell.self != null;
            default:
                return false;
        }
    }

    private static bool ValidateGlyphTags(RuneGlyphContext context, RuneGlyphDefinition glyph) {
        var hasError = false;
        for (var i = 0; i < glyph.requiredTags.Count; i++) {
            var required = glyph.requiredTags[i];
            if (context.HasTag(required))
                continue;
            context.AddError(R.Rune("error.requiresTag", RuneText.Name(glyph), RuneText.Tag(required)));
            hasError = true;
        }

        for (var i = 0; i < glyph.forbiddenTags.Count; i++) {
            var forbidden = glyph.forbiddenTags[i];
            if (!context.HasTag(forbidden))
                continue;
            context.AddError(R.Rune("error.forbiddenTag", RuneText.Name(glyph), RuneText.Tag(forbidden)));
            hasError = true;
        }

        return !hasError;
    }

    private static string DescribeFailure(RuneGlyphContext context, RuneGlyphDefinition glyph) {
        return context.errors.Count > 0
            ? string.Join("\n", context.errors)
            : R.Rune("error.notApplicable", RuneText.Name(glyph));
    }

    /** Связи не образуют кольца, поэтому в ту же ветку приводит только триггер без своего заклинания */
    private static string DescribeRepeatedBranch(
        string sourceTriggerId, IReadOnlyDictionary<string, RuneGlyphDefinition> glyphByPlacementId
    ) {
        return !string.IsNullOrWhiteSpace(sourceTriggerId) &&
               glyphByPlacementId.TryGetValue(sourceTriggerId, out var trigger)
            ? R.Rune("error.needsInput", RuneText.Name(trigger))
            : R.Rune("error.loop");
    }

    private static void AddGlyphTags(RuneGlyphContext context, RuneGlyphDefinition glyph) {
        var tags = glyph.glyphTags;
        for (var i = 0; i < tags.Count; i++) {
            context.AddTag(tags[i]);
        }
    }
}

[System.Serializable]
public struct RuneSpellCostLine {
    public string glyphId;
    public int count;
    public float totalCost;
}

[System.Serializable]
public class RuneSpellCostResult {
    public float totalCost;
    public List<string> placements = new List<string>();
    public List<RuneSpellCostLine> lines = new List<RuneSpellCostLine>();
}