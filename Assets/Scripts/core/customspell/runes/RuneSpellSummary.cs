using System.Collections.Generic;

/** Строка сводки: значок руны, отступ вложенного заклинания и текст */
public struct RuneSummaryLine {
    public RuneGlyphDefinition glyph;
    public int depth;
    public string text;
}

/** Рассказывает словами, что делает собранное заклинание */
public static class RuneSpellSummary {
    public static List<RuneSummaryLine> Describe(SpellDefinition spell) {
        var lines = new List<RuneSummaryLine>();
        Describe(spell, 0, lines);
        return lines;
    }

    private static void Describe(SpellDefinition spell, int depth, List<RuneSummaryLine> lines) {
        if (spell == null || spell.glyphs == null || spell.glyphs.Count == 0)
            return;

        Add(lines, spell.glyphs[0], depth, DescribeCore(spell));

        var element = spell.glyphs.FindLast(it => it.glyphType == RuneGlyphType.Element);
        for (var i = 0; i < spell.effects.Count; i++) {
            Add(lines, element, depth, DescribeEffect(spell.effects[i].effect));
        }

        if (spell.knockback != null)
            Add(lines, element, depth, R.Rune("summary.knockback"));
        if (DestroysSpells(spell))
            Add(lines, element, depth, R.Rune("summary.destroysSpells"));
        Add(lines, null, depth, DescribeProperties(spell));

        if (spell.summon != null) {
            Add(lines, null, depth, R.Rune("summary.casts"));
            Describe(spell.summon.mainSpell, depth + 1, lines);
        }

        for (var i = 0; i < spell.glyphs.Count; i++) {
            var glyph = spell.glyphs[i];
            if (glyph.glyphType != RuneGlyphType.Trigger)
                continue;
            Add(lines, glyph, depth, RuneText.Name(glyph) + ":");
            Describe(GetTriggered(spell, glyph), depth + 1, lines);
        }
    }

    private static void Add(List<RuneSummaryLine> lines, RuneGlyphDefinition glyph, int depth, string text) {
        if (!string.IsNullOrEmpty(text))
            lines.Add(new RuneSummaryLine { glyph = glyph, depth = depth, text = text });
    }

    private static string DescribeCore(SpellDefinition spell) {
        var parts = new List<string> { RuneText.Name(spell.glyphs[0]) };
        if (spell.damage != null && spell.damage.amount > 0f) {
            var mana = spell.damage.resourceTarget == DamageResourceTarget.Mana ? ".mana" : string.Empty;
            parts.Add(spell.damage.mode == SpellDamageMode.OverTime
                ? R.Rune("summary.damageOverTime" + mana, Number(spell.damage.amount), Number(spell.damage.tickInterval))
                : R.Rune("summary.damage" + mana, Number(spell.damage.amount)));
        }

        if (spell.zone != null)
            parts.Add(R.Rune("summary.size", Number(spell.scale)));
        if (spell.spawn != null && spell.spawn.instanceCount > 1)
            parts.Add(R.Rune("summary.count", spell.spawn.instanceCount.ToString()));
        return string.Join(", ", parts);
    }

    private static string DescribeProperties(SpellDefinition spell) {
        var parts = new List<string>();
        if (spell.projectile != null) {
            if (spell.projectile.maxPierces > 0)
                parts.Add(R.Rune("summary.pierces", spell.projectile.maxPierces.ToString()));
            if (spell.projectile.maxBounces > 0)
                parts.Add(R.Rune("summary.bounces", spell.projectile.maxBounces.ToString()));
            if (spell.projectile.forkCount > 0)
                parts.Add(R.Rune("summary.forks", spell.projectile.forkCount.ToString()));
        }

        if (spell.echoCount > 0)
            parts.Add(R.Rune("summary.echo", spell.echoCount.ToString()));
        return string.Join(", ", parts);
    }

    private static string DescribeEffect(StatusEffectData effect) {
        if (effect == null)
            return string.Empty;

        switch (effect) {
            case DamageOverTimeEffect dot:
                return R.Rune("summary.dot", Number(dot.dps), Number(dot.tickInterval), Number(dot.duration));
            case ArmorEffect armor:
                return R.Rune("summary.armor", Number(armor.amount));
            case StatMultiplierEffect stat:
                // Отражение задается долей полученного урона, остальное - множителем к обычному значению
                var percent = stat.statType() == StatType.DamageReflection
                    ? stat.multiplier * 100f
                    : (stat.multiplier - 1f) * 100f;
                var value = percent > 0f ? "+" + Number(percent) : Number(percent);
                return WithDuration($"{R.Rune("summary.stat." + stat.statType())} {value}%", effect.duration);
            default:
                return WithDuration(R.Rune("summary.effect." + effect.GetType().Name), effect.duration);
        }
    }

    private static string WithDuration(string text, float duration) {
        return duration > 0f ? R.Rune("summary.withDuration", text, Number(duration)) : text;
    }

    private static bool DestroysSpells(SpellDefinition spell) {
        return spell.projectile != null && spell.projectile.destroyIncomingSpells ||
               spell.zone != null && spell.zone.destroyIncomingSpells;
    }

    private static SpellDefinition GetTriggered(SpellDefinition spell, RuneGlyphDefinition trigger) {
        var projectile = spell.projectile;
        var zone = spell.zone;
        return trigger switch {
            GlyphOnHit => projectile?.onHitSpawn,
            GlyphOnStep => projectile != null ? projectile.atStepDistanceSpawn : zone?.atStepDistanceSpawn,
            GlyphOnMaxDistance => projectile != null ? projectile.atMaxDistanceSpawn : zone?.atMaxDistanceSpawn,
            GlyphOnLifetimeHalf => projectile != null ? projectile.onLifetimeHalfSpawn : zone?.onLifetimeHalfSpawn,
            GlyphOnLifetimeEnd => projectile != null ? projectile.onLifetimeEndSpawn : zone?.onLifetimeEndSpawn,
            GlyphOnSpellDestroyed => zone?.onEnemySpellDestroyedSpawn,
            _ => null
        };
    }

    private static string Number(float value) {
        return value.ToString("0.##");
    }
}
