using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Shadow", menuName = "Glyphs/Element/Shadow")]
public class GlyphShadow : ElementGlyphBase {
    [Header("Properties")]
    public float darknessDuration = 5f;

    public float damageDuration = 3f;
    public float damageMultiplier = 0.6f;

    [Header("Self")]
    public float selfIncomingDamageMultiplier = 0.6f;
    public float selfDuration = 8f;

    protected override void ApplyBase(RuneGlyphContext ctx) {
        var effectDamage = CreateInstance<EffectDefinition>();
        var damage = CreateInstance<DamageMultiplierEffect>();
        damage.effectName = "GlyphShadow Damage";
        damage.duration = damageDuration;
        damage.multiplier = damageMultiplier;
        effectDamage.effect = damage;
        effectDamage.oneShot = true;
        effectDamage.target = EffectTarget.Enemies;
        effectDamage.type = StatusEffectType.StatMultiplier;

        var effectDarkness = CreateInstance<EffectDefinition>();
        var darkness = CreateInstance<DarknessEffect>();
        darkness.effectName = "GlyphShadow Darkness";
        darkness.duration = darknessDuration;
        darkness.canSelfDarkness = false;
        effectDarkness.effect = darkness;
        effectDarkness.target = EffectTarget.Enemies;
        effectDarkness.type = StatusEffectType.Darkness;

        ctx.workingSpell.effects = new List<EffectDefinition> { effectDamage, effectDarkness };
    }

    protected override void ApplyProjectile(RuneGlyphContext ctx) {
        base.ApplyProjectile(ctx);
        var effect = ctx.workingSpell.effects[1];
        effect.oneShot = true;
        effect.effect.compare = EffectCompare.Add;
    }

    protected override void ApplyExplosion(RuneGlyphContext ctx) {
        base.ApplyExplosion(ctx);
        var effect = ctx.workingSpell.effects[1];
        effect.oneShot = true;
        effect.effect.compare = EffectCompare.Add;
    }

    protected override void ApplyPulse(RuneGlyphContext ctx) {
        base.ApplyPulse(ctx);
        var effect = ctx.workingSpell.effects[1];
        effect.oneShot = true;
        effect.effect.compare = EffectCompare.Add;
    }

    protected override void ApplyCloud(RuneGlyphContext ctx) {
        base.ApplyCloud(ctx);
        var effect = ctx.workingSpell.effects[1];
        effect.oneShot = false;
        effect.effect.compare = EffectCompare.ResetTime;
    }

    protected override void ApplySelf(RuneGlyphContext ctx) {
        AddBuff<ResistMultiplierEffect>(
            ctx, StatusEffectType.StatMultiplier, "GlyphShadow Buff", selfDuration, new Color(0.4f, 0.1f, 0.7f, 1f), StatType.DamageReduction
        ).multiplier = selfIncomingDamageMultiplier;
    }
}
