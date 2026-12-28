using UnityEngine;

/**
 * Срабатывает, когда время жизни истекло. Снаряд, исчезнувший от попадания, его не вызывает
 */
[CreateAssetMenu(fileName = "OnLifetimeEnd", menuName = "Glyphs/Trigger/OnLifetimeEnd")]
public class GlyphOnLifetimeEnd : TriggerGlyphBase {
    protected override bool ApplyProjectile(RuneGlyphContext ctx, ProjectileDefinition projectile) {
        return TrySet(ctx, ref projectile.onLifetimeEndSpawn);
    }

    protected override bool ApplyZone(RuneGlyphContext ctx, ZoneDefinition zone) {
        return TrySet(ctx, ref zone.onLifetimeEndSpawn);
    }
}
