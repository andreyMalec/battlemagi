using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Frost", menuName = "Glyphs/Element/Frost")]
public class GlyphFrost : ElementGlyphBase {
    [Header("Properties")]
    public float slowDuration = 3f;

    public float slowMultiplier = 0.7f;

    [Header("Self")]
    public float selfReflectMultiplier = 0.5f;
    public float selfDuration = 8f;

    protected override void ApplyBase(RuneGlyphContext ctx) {
        var effectSlow = CreateInstance<EffectDefinition>();
        var slow = CreateInstance<SpeedMultiplierEffect>();
        slow.effectName = "GlyphFrost Slow";
        slow.duration = slowDuration;
        slow.multiplier = slowMultiplier;
        effectSlow.effect = slow;
        effectSlow.oneShot = false;
        effectSlow.target = EffectTarget.Enemies;
        effectSlow.type = StatusEffectType.StatMultiplier;

        var effectRegen = CreateInstance<EffectDefinition>();
        var regen = CreateInstance<HealthRegenMultiplierEffect>();
        regen.effectName = "GlyphFrost Regen";
        regen.duration = slowDuration;
        regen.multiplier = 0;
        effectRegen.effect = regen;
        effectRegen.oneShot = false;
        effectRegen.target = EffectTarget.Enemies;
        effectRegen.type = StatusEffectType.StatMultiplier;

        ctx.workingSpell.effects = new List<EffectDefinition> { effectSlow, effectRegen };

        ctx.workingSpell.damage.resourceTarget = DamageResourceTarget.Mana;
    }

    protected override void ApplySelf(RuneGlyphContext ctx) {
        // Отражение урона включается по имени эффекта, см. StatusableNetworkBridge.HandleHit
        AddBuff<ReflectMultiplierEffect>(
            ctx, StatusEffectType.StatMultiplier, "Pain Mirror", selfDuration, new Color(0.7f, 0.7f, 0.7f, 1f), StatType.DamageReflection
        ).multiplier = selfReflectMultiplier;
    }
}
