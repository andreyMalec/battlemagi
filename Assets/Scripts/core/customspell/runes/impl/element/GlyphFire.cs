using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Fire", menuName = "Glyphs/Element/Fire")]
public class GlyphFire : ElementGlyphBase {
    [Header("Properties")]
    public float burnDamage = 10f;

    public float burnDuration = 2f;
    public float tickInterval = 0.5f;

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
}