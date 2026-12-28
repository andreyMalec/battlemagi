using UnityEngine;

[CreateAssetMenu(fileName = "RainSpawn", menuName = "Glyphs/Spawn/RainSpawn")]
public class GlyphRainSpawn : RuneGlyphDefinition {
    [Header("Properties")]
    public LayerMask raycastMask;

    public float circleRadius = 2f;
    public float circleHeight = 2f;
    public float multiInstanceDelay = 0.5f;

    public override bool Apply(RuneGlyphContext ctx) {
        ctx.workingSpell.spawn.spawnMode = SpawnMode.GroundPointDiskUp;
        ctx.workingSpell.spawn.circleRadius = circleRadius;
        ctx.workingSpell.spawn.circleHeight = circleHeight;
        ctx.workingSpell.spawn.preview = Preview.Disk;
        ctx.workingSpell.spawn.raycastMask = raycastMask;
        ctx.workingSpell.spawn.multiInstanceDelay = multiInstanceDelay;
        ctx.workingSpell.spawn.delayOrigin = DelayOrigin.First;

        return true;
    }
}