using UnityEngine;

/**
 * Призыв. Принимает на вход другое ядро: собранное из него заклинание призванное существо кастует само
 */
public abstract class SummonGlyphBase : RuneGlyphDefinition {
    [Header("Spell")]
    public float lifetime = 10f;
    public float scale = 1f;

    [Header("Spawn")]
    public LayerMask groundMask;
    public float raycastMaxDistance = 15f;
    public float arcAngleStep = 30f;
    public int instanceLimit = 3;

    public override bool RequiresSpellInput => true;

    protected abstract SummonBrain Brain { get; }
    protected abstract SummonMotion Motion { get; }

    /** Где появляется область, если для нее не задана руна появления */
    protected abstract SpawnMode ZoneSpawnMode { get; }

    protected virtual void Configure(SummonDefinition summon) {
    }

    public override bool Apply(RuneGlyphContext ctx) {
        if (ctx.nestedSpell == null) {
            ctx.AddError(R.Rune("error.needsInput", RuneText.Name(this)));
            return false;
        }

        if (ctx.nestedSpell.coreType == CoreType.Self) {
            // Баффы ложатся на заклинателя, а у призванного существа они ни на что не влияют
            ctx.AddError(R.Rune("error.noSelfInput", RuneText.Name(this)));
            return false;
        }

        var spell = ctx.workingSpell;
        spell.coreType = CoreType.Summon;
        spell.lifetime = lifetime;
        spell.scale = scale;
        spell.defaultRaycast = groundMask;

        spell.spawn.spawnMode = SpawnMode.GroundPointArc;
        spell.spawn.preview = Preview.GroundPoint;
        spell.spawn.raycastMaxDistance = raycastMaxDistance;
        spell.spawn.arcAngleStep = arcAngleStep;
        spell.spawn.multiInstanceDelay = 0f;
        spell.spawn.instanceLimit = instanceLimit;

        PrepareInput(ctx.nestedSpell);

        var summon = CreateInstance<SummonDefinition>();
        summon.mainSpell = ctx.nestedSpell;
        summon.brain = Brain;
        summon.motion = Motion;
        summon.sensors = SummonSensor.None;
        Configure(summon);
        spell.summon = summon;
        return true;
    }

    private void PrepareInput(SpellDefinition input) {
        if (input.coreType != CoreType.Zone)
            return;

        // Иначе призыв разрушит себя своей же областью
        input.damage.canHitAllies = false;

        if (input.spawn.spawnMode != SpawnMode.Direct)
            return;
        input.spawn.spawnMode = ZoneSpawnMode;
        input.spawn.raycastMask = groundMask;
        input.defaultRaycast = groundMask;
    }
}
