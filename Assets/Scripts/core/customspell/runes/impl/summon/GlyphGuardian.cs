using UnityEngine;

/**
 * Страж
 * Ходит за кастером и атакует любые вражеские цели, включая заклинания, в малом радиусе
 */
[CreateAssetMenu(fileName = "Guardian", menuName = "Glyphs/Summon/Guardian")]
public class GlyphGuardian : SummonGlyphBase {
    [Header("Summon")]
    public float sensorRadius = 7f;
    public float moveSpeed = 9f;
    public float groundOffset = 0.05f;

    protected override SummonBrain Brain => SummonBrain.Defensive;
    protected override SummonMotion Motion => SummonMotion.Floating;
    protected override SpawnMode ZoneSpawnMode => SpawnMode.GroundPoint;

    protected override void Configure(SummonDefinition summon) {
        summon.targetFilter = TargetFilter.All;
        summon.sensors = SummonSensor.Radius;
        summon.sensorRadius = sensorRadius;
        summon.moveSpeed = moveSpeed;
        summon.floatingHeight = groundOffset;
    }
}
