using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Ice", menuName = "Glyphs/Element/Ice")]
public class GlyphIce : ElementGlyphBase {
    [Header("Properties")]
    public float slowDuration = 1f;

    public float slowMultiplier = 0.5f;
    public float freezeDuration = 2f;

    protected override void ApplyBase(RuneGlyphContext ctx) {
        var effectSlow = CreateInstance<EffectDefinition>();
        var slow = CreateInstance<SpeedMultiplierEffect>();
        slow.effectName = "GlyphIce Slow";
        slow.duration = slowDuration;
        slow.multiplier = slowMultiplier;
        effectSlow.effect = slow;
        effectSlow.oneShot = false;
        effectSlow.target = EffectTarget.Enemies;
        effectSlow.type = StatusEffectType.StatMultiplier;

        var effectChill = CreateInstance<EffectDefinition>();
        var chill = CreateInstance<ChillEffect>();
        chill.effectName = "GlyphIce Chill";
        chill.duration = slowDuration;
        var freeze = CreateInstance<FreezeEffect>();
        freeze.effectName = "GlyphIce Freeze";
        freeze.duration = freezeDuration;
        chill.freeze = freeze;
        effectChill.effect = chill;
        effectChill.target = EffectTarget.Enemies;
        effectChill.type = StatusEffectType.Chill;

        ctx.workingSpell.effects = new List<EffectDefinition> { effectSlow, effectChill };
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
}