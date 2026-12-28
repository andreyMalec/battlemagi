/**
 * Триггер снаряда или области: по событию появляется заклинание, подключенное ко входу руны
 */
public abstract class TriggerGlyphBase : RuneGlyphDefinition {
    protected virtual bool ApplyProjectile(RuneGlyphContext ctx, ProjectileDefinition projectile) {
        ctx.AddError(R.Rune("error.onlyAreas", RuneText.Name(this)));
        return false;
    }

    protected virtual bool ApplyZone(RuneGlyphContext ctx, ZoneDefinition zone) {
        ctx.AddError(R.Rune("error.onlyProjectiles", RuneText.Name(this)));
        return false;
    }

    public override bool Apply(RuneGlyphContext ctx) {
        if (ctx.nestedSpell == null) {
            ctx.AddError(R.Rune("error.needsInput", RuneText.Name(this)));
            return false;
        }

        switch (ctx.workingSpell.coreType) {
            case CoreType.Projectile:
                return ApplyProjectile(ctx, ctx.workingSpell.projectile);
            case CoreType.Zone:
                return ApplyZone(ctx, ctx.workingSpell.zone);
            default:
                ctx.AddError(R.Rune("error.onlyProjectilesAndAreas", RuneText.Name(this)));
                return false;
        }
    }

    /** У события одно заклинание, вторая такая же руна молча заменила бы первую */
    protected bool TrySet(RuneGlyphContext ctx, ref SpellDefinition slot) {
        if (slot != null) {
            ctx.AddError(R.Rune("error.triggerUsed", RuneText.Name(this)));
            return false;
        }

        slot = ctx.nestedSpell;
        return true;
    }

    protected bool RequireMovement(RuneGlyphContext ctx, SpellMovement moveType, float moveSpeed) {
        var moves = moveType switch {
            SpellMovement.Static => false,
            // Область идет за игроком сама, а снаряд с этим движением стоит на месте
            SpellMovement.FollowCaster => ctx.workingSpell.coreType == CoreType.Zone,
            _ => moveSpeed > 0f
        };
        if (!moves)
            ctx.AddError(R.Rune("error.needsMovement", RuneText.Name(this)));
        return moves;
    }
}
