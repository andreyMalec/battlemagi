using System.Collections.Generic;
using UnityEngine;

/**
 * Каст на себя
 * Накладывает на заклинателя баффы стихий, без стихии не собирается
 */
[CreateAssetMenu(fileName = "Self", menuName = "Glyphs/Self/Self")]
public class GlyphSelf : RuneGlyphDefinition {
    [Header("Properties")]
    [Tooltip("Время жизни самого заклинания, длительность баффов задают стихии")]
    public float lifetime = 2f;

    public override bool Apply(RuneGlyphContext ctx) {
        var spell = ctx.workingSpell;
        spell.coreType = CoreType.Self;
        spell.lifetime = lifetime;
        spell.self = CreateInstance<SelfDefinition>();
        spell.damage = null;
        spell.knockback = null;
        spell.effects = new List<EffectDefinition>();

        spell.spawn.spawnMode = SpawnMode.Direct;
        spell.spawn.preview = Preview.None;
        spell.spawn.instanceCount = 1;
        spell.spawn.disableInstanceMultiplier = true;
        spell.spawn.multiInstanceDelay = 0f;
        return true;
    }
}
