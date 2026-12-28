using UnityEngine;

/**
 * Срабатывает один раз, когда прошла половина времени жизни
 */
[CreateAssetMenu(fileName = "OnLifetimeHalf", menuName = "Glyphs/Trigger/OnLifetimeHalf")]
public class GlyphOnLifetimeHalf : TriggerGlyphBase {
    protected override bool ApplyProjectile(RuneGlyphContext ctx, ProjectileDefinition projectile) {
        return TrySet(ctx, ref projectile.onLifetimeHalfSpawn);
    }

    protected override bool ApplyZone(RuneGlyphContext ctx, ZoneDefinition zone) {
        return TrySet(ctx, ref zone.onLifetimeHalfSpawn);
    }
}
