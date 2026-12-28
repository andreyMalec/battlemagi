/**
 * Триггер снаряда или области: по событию появляется заклинание, подключенное ко входу руны
 */
public abstract class TriggerGlyphBase : RuneGlyphDefinition {
    protected virtual bool ApplyProjectile(RuneGlyphContext ctx, ProjectileDefinition projectile) {
        ctx.AddError($"{glyphId} works only with areas.");
        return false;
    }

    protected virtual bool ApplyZone(RuneGlyphContext ctx, ZoneDefinition zone) {
        ctx.AddError($"{glyphId} works only with projectiles.");
        return false;
    }

    public override bool Apply(RuneGlyphContext ctx) {
        if (ctx.nestedSpell == null) {
            ctx.AddError($"{glyphId} trigger requires a spell linked to its input.");
            return false;
        }

        switch (ctx.workingSpell.coreType) {
            case CoreType.Projectile:
                return ApplyProjectile(ctx, ctx.workingSpell.projectile);
            case CoreType.Zone:
                return ApplyZone(ctx, ctx.workingSpell.zone);
            default:
                ctx.AddError($"{glyphId} works only with projectiles and areas.");
                return false;
        }
    }

    /** У события одно заклинание, вторая такая же руна молча заменила бы первую */
    protected bool TrySet(RuneGlyphContext ctx, ref SpellDefinition slot) {
        if (slot != null) {
            ctx.AddError($"{glyphId} trigger is already used in this spell.");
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
            ctx.AddError($"{glyphId} requires a moving spell: add a movement rune and speed.");
        return moves;
    }
}
