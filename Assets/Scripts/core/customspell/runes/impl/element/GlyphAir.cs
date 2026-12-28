using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Air", menuName = "Glyphs/Element/Air")]
public class GlyphAir : ElementGlyphBase {
    [Header("Properties")]
    public float projectileImpulse = 12f;

    public float areaImpulse = 10f;
    public float areaForce = 100f;
    public float bulletSlowMultiplier = 0.25f;

    [Header("Self")]
    public float selfSpeedMultiplier = 1.4f;
    public float selfDuration = 8f;

    protected override void ApplyProjectile(RuneGlyphContext ctx) {
        base.ApplyProjectile(ctx);
        var knockback = CreateInstance<KnockbackDefinition>();
        knockback.mode = SpellKnockbackMode.Impulse;
        knockback.impulse = projectileImpulse;
        knockback.canHitAllies = false;
        knockback.vectorMode = SpellKnockbackVectorMode.AwayFromPoint;
        ctx.workingSpell.knockback = knockback;
    }

    protected override void ApplyArea(RuneGlyphContext ctx) {
        var effect = CreateInstance<EffectDefinition>();
        var bulletSlow = CreateInstance<ProjectileSpeedMultiplierEffect>();
        bulletSlow.effectName = "GlyphAir Projectile Slow";
        bulletSlow.multiplier = bulletSlowMultiplier;
        bulletSlow.duration = 0.1f;
        effect.effect = bulletSlow;
        effect.oneShot = false;
        effect.target = EffectTarget.Enemies;
        effect.type = StatusEffectType.StatMultiplier;
        effect.stat = StatType.ProjectileSpeed;
        ctx.workingSpell.effects = new List<EffectDefinition> { effect };
    }

    protected override void ApplyExplosion(RuneGlyphContext ctx) {
        base.ApplyExplosion(ctx);
        var knockback = CreateInstance<KnockbackDefinition>();
        knockback.mode = SpellKnockbackMode.Impulse;
        knockback.canHitAllies = true;
        knockback.impulse = areaImpulse;
        knockback.vectorMode = SpellKnockbackVectorMode.AwayFromPoint;
        ctx.workingSpell.knockback = knockback;
    }

    protected override void ApplyCloud(RuneGlyphContext ctx) {
        base.ApplyCloud(ctx);
        var knockback = CreateInstance<KnockbackDefinition>();
        knockback.mode = SpellKnockbackMode.Continuous;
        knockback.canHitAllies = false;
        knockback.forcePerSecond = areaForce;
        knockback.duration = 0.2f;
        knockback.vectorMode = SpellKnockbackVectorMode.TowardPointAndUp;
        ctx.workingSpell.knockback = knockback;
    }

    protected override void ApplyPulse(RuneGlyphContext ctx) {
        base.ApplyPulse(ctx);
        var knockback = CreateInstance<KnockbackDefinition>();
        knockback.mode = SpellKnockbackMode.Impulse;
        knockback.canHitAllies = false;
        knockback.impulse = areaImpulse;
        knockback.vectorMode = SpellKnockbackVectorMode.TowardPoint;
        ctx.workingSpell.knockback = knockback;
    }

    protected override void ApplySelf(RuneGlyphContext ctx) {
        AddBuff<SpeedMultiplierEffect>(
            ctx, StatusEffectType.StatMultiplier, "GlyphAir Buff", selfDuration, new Color(0.8f, 1f, 0.9f, 1f), StatType.MoveSpeed
        ).multiplier = selfSpeedMultiplier;
    }
}
