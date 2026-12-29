using System.Collections.Generic;
using System.Linq;

public static class GameModeRules {
    public const string ChargedShotSpellName = "CUSTOM Charged Shot";

    public static bool IsChargedShotOnlyMode() {
        return Ctx.Teams.CurrentMode.Value == TeamManager.TeamMode.ChargedShotOnly;
    }

    /** Маги кастуют только заклинания из рун. Без этой настройки руны в матче не участвуют */
    public static bool IsCustomSpellsOnly() {
        return GameProgress.Instance != null && GameProgress.Instance.CustomSpellsOnly.Value && !IsChargedShotOnlyMode();
    }

    /** В обычном матче собранное заклинание все равно нельзя применить */
    public static bool CanCraftInMatch() {
        return GameProgress.Instance == null || GameProgress.IsTestMap || IsCustomSpellsOnly();
    }

    public static bool IsChargedShotSpell(SpellDefinition spell) {
        return spell != null && spell.spellName == ChargedShotSpellName;
    }

    public static float RespawnTime() {
        return IsChargedShotOnlyMode() ? 2f : 5f;
    }

    public static float BotChargePercent() {
        return IsChargedShotOnlyMode() ? 0.1f : 0.9f;
    }

    public static List<SpellDefinition> FilterSpellsForMode(IEnumerable<SpellDefinition> spells) {
        if (!IsChargedShotOnlyMode())
            return spells.ToList();

        var def = Ctx.DefaultSpells.list;
        var list = def.ToList();
        var charged =
            list.FirstOrDefault(s => s != null && s.spell != null && s.spell.spellName == ChargedShotSpellName);
        if (charged == null)
            return new List<SpellDefinition>();

        return new List<SpellDefinition> { charged.spell };
    }

    public static List<DefaultSpell> FilterDefaultSpellsForMode(IEnumerable<DefaultSpell> spells) {
        if (!IsChargedShotOnlyMode())
            return spells.ToList();

        spells = Ctx.DefaultSpells.list;
        var list = spells.ToList();
        var charged =
            list.FirstOrDefault(s => s != null && s.spell != null && s.spell.spellName == ChargedShotSpellName);
        if (charged == null)
            return new List<DefaultSpell>();

        return new List<DefaultSpell> { charged };
    }
}