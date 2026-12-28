using UnityEngine;

/**
 * Ограничивает путь заклинания и срабатывает в его конце.
 * Снаряд там исчезает, область останавливается и живет до конца своего времени
 */
[CreateAssetMenu(fileName = "OnMaxDistance", menuName = "Glyphs/Trigger/OnMaxDistance")]
public class GlyphOnMaxDistance : TriggerGlyphBase {
    [Header("Properties")]
    [Min(1f)] public float maxDistance = 20f;

    protected override bool ApplyProjectile(RuneGlyphContext ctx, ProjectileDefinition projectile) {
        if (!RequireMovement(ctx, projectile.moveType, projectile.moveSpeed))
            return false;
        projectile.enableMaxDistance = true;
        projectile.maxDistance = maxDistance;
        projectile.destroyAtMaxDistance = true;
        return TrySet(ctx, ref projectile.atMaxDistanceSpawn);
    }

    protected override bool ApplyZone(RuneGlyphContext ctx, ZoneDefinition zone) {
        if (!RequireMovement(ctx, zone.moveType, zone.moveSpeed))
            return false;
        zone.enableMaxDistance = true;
        zone.maxDistance = maxDistance;
        return TrySet(ctx, ref zone.atMaxDistanceSpawn);
    }
}
