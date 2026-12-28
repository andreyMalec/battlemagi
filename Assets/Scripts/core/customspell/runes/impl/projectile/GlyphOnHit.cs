using UnityEngine;

[CreateAssetMenu(fileName = "OnHit", menuName = "Glyphs/Projectile/OnHit")]
public class GlyphOnHit : RuneGlyphDefinition {
    public override bool Apply(RuneGlyphContext ctx) {
        if (ctx.workingSpell.coreType == CoreType.Projectile) {
            if (ctx.nestedSpell == null) {
                ctx.AddError(R.Rune("error.needsInput", RuneText.Name(this)));
                return false;
            }

            ctx.workingSpell.projectile.onHitSpawn = ctx.nestedSpell;
            return true;
        }

        return false;
    }
}