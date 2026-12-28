using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Dirt", menuName = "Glyphs/Element/Dirt")]
public class GlyphDirt : ElementGlyphBase {
    [Header("Properties")]
    public float rootDuration = 3f;

    [Header("Self")]
    public float selfDuration = 6f;

    protected override void ApplyBase(RuneGlyphContext ctx) {
        var effect = CreateInstance<EffectDefinition>();
        var root = CreateInstance<RootEffect>();
        root.effectName = "GlyphDirt Root";
        root.canSelfRoot = false;
        root.duration = rootDuration;
        effect.effect = root;
        effect.oneShot = true;
        effect.target = EffectTarget.Enemies;
        effect.type = StatusEffectType.Rooted;
        ctx.workingSpell.effects = new List<EffectDefinition> { effect };
    }

    protected override void ApplySelf(RuneGlyphContext ctx) {
        AddBuff<ControlImmuneEffect>(
            ctx, StatusEffectType.ControlImmune, "GlyphDirt Buff", selfDuration, new Color(0.6f, 0.4f, 0.2f, 1f)
        );
    }
}
