using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Toxic", menuName = "Glyphs/Element/Toxic")]
public class GlyphToxic : ElementGlyphBase {
    [Header("Properties")]
    public float dotDuration = 15f;

    public float dotDamage = 5f;
    public float dotInterval = 1f;

    public float resistDuration = 3f;
    public float resistMultiplier = 1.25f;

    [Header("Self")]
    public float selfRegenMultiplier = 4f;
    public float selfDuration = 8f;

    protected override void ApplyBase(RuneGlyphContext ctx) {
        var effectResist = CreateInstance<EffectDefinition>();
        var resist = CreateInstance<ResistMultiplierEffect>();
        resist.effectName = "GlyphToxic Resist";
        resist.duration = resistDuration;
        resist.multiplier = resistMultiplier;
        effectResist.effect = resist;
        effectResist.oneShot = true;
        effectResist.target = EffectTarget.Enemies;
        effectResist.type = StatusEffectType.StatMultiplier;

        var effectDot = CreateInstance<EffectDefinition>();
        var dot = CreateInstance<DamageOverTimeEffect>();
        dot.effectName = "GlyphToxic DoT";
        dot.duration = dotDuration;
        dot.dps = dotDamage;
        dot.tickInterval = dotInterval;
        dot.canKill = false;
        dot.canSelfDamage = true;
        dot.damageSound = DamageKind.Poison;
        effectDot.effect = dot;
        effectDot.target = EffectTarget.Enemies | EffectTarget.Allies;
        effectDot.type = StatusEffectType.DamageOverTime;

        ctx.workingSpell.effects = new List<EffectDefinition> { effectResist, effectDot };
    }

    protected override void ApplySelf(RuneGlyphContext ctx) {
        AddBuff<HealthRegenMultiplierEffect>(
            ctx, StatusEffectType.StatMultiplier, "GlyphToxic Buff", selfDuration, new Color(0.3f, 1f, 0.2f, 1f), StatType.HealthRegen
        ).multiplier = selfRegenMultiplier;
    }
}
