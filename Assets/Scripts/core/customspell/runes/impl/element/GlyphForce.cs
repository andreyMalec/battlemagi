using UnityEngine;

[CreateAssetMenu(fileName = "Force", menuName = "Glyphs/Element/Force")]
public class GlyphForce : ElementGlyphBase {
    [Header("Self")]
    public float selfDuration = 3f;

    protected override void ApplyProjectile(RuneGlyphContext ctx) {
        base.ApplyProjectile(ctx);
        ctx.workingSpell.projectile.destroyIncomingSpells = true;
    }

    protected override void ApplyArea(RuneGlyphContext ctx) {
        base.ApplyArea(ctx);
        ctx.workingSpell.zone.destroyIncomingSpells = true;
        ctx.workingSpell.zone.impassableForEnemies = true;
    }

    protected override void ApplySelf(RuneGlyphContext ctx) {
        AddBuff<StatusImmuneEffect>(
            ctx, StatusEffectType.StatusImmune, "GlyphForce Buff", selfDuration, new Color(1f, 1f, 1f, 1f)
        );
    }
}
