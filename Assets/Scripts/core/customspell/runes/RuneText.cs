/**
 * Названия рун для игрока. Все строки лежат в таблице локализации Runes
 */
public static class RuneText {
    public static string Name(RuneGlyphDefinition glyph) {
        if (R.TryRune("rune.name." + glyph.glyphId, out var name))
            return name;
        return string.IsNullOrWhiteSpace(glyph.displayName) ? glyph.glyphId : glyph.displayName;
    }

    /** Пустая строка, пока описания нет в таблице */
    public static string Description(RuneGlyphDefinition glyph) {
        return R.TryRune("rune.description." + glyph.glyphId, out var description) ? description : string.Empty;
    }

    public static string Type(RuneGlyphType type) {
        return R.Rune("rune.type." + type);
    }

    public static string Group(RuneGlyphType type) {
        return R.Rune("rune.group." + type);
    }

    public static string Tag(SpellTag tag) {
        return R.TryRune("rune.tag." + tag.name, out var name) ? name : tag.name;
    }

    /** Замена значку, пока он не нарисован */
    public static string Letters(RuneGlyphDefinition glyph) {
        var name = Name(glyph).Trim();
        // Иначе все "В конце ..." выглядели бы одинаково
        var lastWord = name.LastIndexOf(' ') + 1;
        if (lastWord > 0)
            return $"{name[0]}{name[lastWord]}";
        return name.Length <= 2 ? name : name.Substring(0, 2);
    }
}
