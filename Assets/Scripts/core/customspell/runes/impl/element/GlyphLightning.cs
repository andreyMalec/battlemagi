using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Lightning", menuName = "Glyphs/Element/Lightning")]
public class GlyphLightning : ElementGlyphBase {
    [Header("Properties")]
    public float electrifiedDuration = 5f;
    public float electrifiedDamage = 10f;

    public float slowMultiplier = 0.4f;
    public float slowDuration = 0.2f;

    protected override void ApplyBase(RuneGlyphContext ctx) {
        var effectElectrified = CreateInstance<EffectDefinition>();
        var electrified = CreateInstance<ElectrifiedEffect>();
        electrified.effectName = "GlyphLightning Electrified";
        electrified.duration = electrifiedDuration;
        electrified.damageSound = DamageKind.Lightning;
        electrified.canSelfDamage = false;
        electrified.damagePerProc = electrifiedDamage;
        var slow = CreateInstance<SpeedMultiplierEffect>();
        slow.effectName = "GlyphLightning Electrified Slow";
        slow.duration = slowDuration;
        slow.multiplier = slowMultiplier;
        electrified.nestedEffect = slow;
        effectElectrified.effect = electrified;
        effectElectrified.oneShot = true;
        effectElectrified.target = EffectTarget.Enemies;
        effectElectrified.type = StatusEffectType.Electrified;

        ctx.workingSpell.effects = new List<EffectDefinition> { effectElectrified };
    }
}