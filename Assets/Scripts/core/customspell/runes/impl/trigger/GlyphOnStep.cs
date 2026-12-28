using UnityEngine;

/**
 * Срабатывает каждые step метров пути
 */
[CreateAssetMenu(fileName = "OnStep", menuName = "Glyphs/Trigger/OnStep")]
public class GlyphOnStep : TriggerGlyphBase {
    [Header("Properties")]
    [Min(1f)] public float step = 10f;

    protected override bool ApplyProjectile(RuneGlyphContext ctx, ProjectileDefinition projectile) {
        if (!RequireMovement(ctx, projectile.moveType, projectile.moveSpeed))
            return false;
        projectile.spawnStep = step;
        projectile.spawnStepAxes = StepDistanceAxes.All;
        return TrySet(ctx, ref projectile.atStepDistanceSpawn);
    }

    protected override bool ApplyZone(RuneGlyphContext ctx, ZoneDefinition zone) {
        if (!RequireMovement(ctx, zone.moveType, zone.moveSpeed))
            return false;
        zone.spawnStep = step;
        zone.spawnStepAxes = StepDistanceAxes.All;
        return TrySet(ctx, ref zone.atStepDistanceSpawn);
    }
}
