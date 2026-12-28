using UnityEngine;

public abstract class ElementGlyphBase : RuneGlyphDefinition {
    [Header("Damage")]
    public float projectileDamage = 45f;

    public float areaDamage = 35f;
    public float areaDamageTickInterval = 1f;

    protected virtual void ApplyBase(RuneGlyphContext ctx) {
    }

    protected virtual void ApplyProjectile(RuneGlyphContext ctx) {
        ctx.workingSpell.damage.amount = projectileDamage;
    }

    protected virtual void ApplyArea(RuneGlyphContext ctx) {
    }

    protected virtual void ApplyExplosion(RuneGlyphContext ctx) {
        ctx.workingSpell.damage.amount = areaDamage;
        ctx.workingSpell.damage.tickInterval = areaDamageTickInterval;
    }

    protected virtual void ApplyCloud(RuneGlyphContext ctx) {
        ctx.workingSpell.damage.amount = areaDamage * areaDamageTickInterval;
        ctx.workingSpell.damage.tickInterval = areaDamageTickInterval;
    }

    protected virtual void ApplyPulse(RuneGlyphContext ctx) {
        ctx.workingSpell.damage.amount = areaDamage;
        ctx.workingSpell.damage.tickInterval = areaDamageTickInterval;
    }

    /** Бафф, который стихия дает заклинателю при касте на себя */
    protected abstract void ApplySelf(RuneGlyphContext ctx);

    /** Добавляет эффект к уже наложенным, чтобы в одном касте на себя сочетались разные стихии */
    protected static T AddBuff<T>(
        RuneGlyphContext ctx, StatusEffectType type, string effectName, float duration, Color color,
        StatType stat = default
    ) where T : StatusEffectData {
        var buff = CreateInstance<T>();
        buff.effectName = effectName;
        buff.duration = duration;
        buff.color = color;

        var effect = CreateInstance<EffectDefinition>();
        effect.effect = buff;
        effect.oneShot = true;
        effect.target = EffectTarget.Self;
        effect.type = type;
        effect.stat = stat;
        ctx.workingSpell.effects.Add(effect);
        return buff;
    }

    public override bool Apply(RuneGlyphContext ctx) {
        if (ctx.IsSelf()) {
            ApplySelf(ctx);
            return true;
        }

        ApplyBase(ctx);

        if (ctx.IsProjectile()) {
            ApplyProjectile(ctx);
            return true;
        }

        if (ctx.IsArea()) {
            if (ctx.coreGlyph is GlyphExplosion) {
                ApplyExplosion(ctx);
            } else if (ctx.coreGlyph is GlyphCloud) {
                ApplyCloud(ctx);
            } else if (ctx.coreGlyph is GlyphPulse) {
                ApplyPulse(ctx);
            } else {
                return false;
            }

            ApplyArea(ctx);

            return true;
        }

        return false;
    }
}