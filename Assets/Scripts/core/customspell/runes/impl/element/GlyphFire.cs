using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Fire", menuName = "Glyphs/Element/Fire")]
public class GlyphFire : ElementGlyphBase {
    [Header("Properties")]
    public float burnDamage = 10f;

    public float burnDuration = 2f;
    public float tickInterval = 0.5f;

    [Header("Self")]
    public float selfDamageMultiplier = 1.5f;
    public float selfDuration = 8f;

    protected override void ApplyBase(RuneGlyphContext ctx) {
        var effect = CreateInstance<EffectDefinition>();
        var burn = CreateInstance<DamageOverTimeEffect>();
        burn.effectName = "GlyphFire Burn";
        burn.dps = burnDamage;
        burn.tickInterval = tickInterval;
        burn.duration = burnDuration;
        burn.damageSound = DamageKind.Fire;
        burn.resourceTarget = DamageResourceTarget.Health;
        burn.canSelfDamage = false;
        effect.effect = burn;
        effect.oneShot = false;
        effect.target = EffectTarget.Enemies;
        effect.type = StatusEffectType.DamageOverTime;
        ctx.workingSpell.effects = new List<EffectDefinition> { effect };
    }

    protected override void ApplySelf(RuneGlyphContext ctx) {
        AddBuff<DamageMultiplierEffect>(
            ctx, StatusEffectType.StatMultiplier, "GlyphFire Buff", selfDuration, new Color(1f, 0.35f, 0f, 1f), StatType.SpellDamage
        ).multiplier = selfDamageMultiplier;
    }
}
