using UnityEngine;

[CreateAssetMenu(fileName = "Force", menuName = "Glyphs/Element/Force")]
public class GlyphForce : ElementGlyphBase {
    protected override void ApplyProjectile(RuneGlyphContext ctx) {
        base.ApplyProjectile(ctx);
        ctx.workingSpell.projectile.destroyIncomingSpells = true;
    }

    protected override void ApplyArea(RuneGlyphContext ctx) {
        base.ApplyArea(ctx);
        ctx.workingSpell.zone.destroyIncomingSpells = true;
        ctx.workingSpell.zone.impassableForEnemies = true;
    }
}