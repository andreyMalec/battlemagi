using UnityEngine;

/**
 * Срабатывает, когда область уничтожила вражеское заклинание
 */
[CreateAssetMenu(fileName = "OnSpellDestroyed", menuName = "Glyphs/Trigger/OnSpellDestroyed")]
public class GlyphOnSpellDestroyed : TriggerGlyphBase {
    protected override bool ApplyZone(RuneGlyphContext ctx, ZoneDefinition zone) {
        if (!zone.destroyIncomingSpells) {
            ctx.AddError(R.Rune("error.needsForce", RuneText.Name(this)));
            return false;
        }

        return TrySet(ctx, ref zone.onEnemySpellDestroyedSpawn);
    }
}
