using UnityEngine;

/**
 * Фамильяр
 * Летает за противниками и атакует их в среднем радиусе
 */
[CreateAssetMenu(fileName = "Familiar", menuName = "Glyphs/Summon/Familiar")]
public class GlyphFamiliar : SummonGlyphBase {
    [Header("Summon")]
    public float sensorRadius = 15f;
    public float moveSpeed = 8f;
    public float floatingHeight = 4f;

    protected override SummonBrain Brain => SummonBrain.Aggressive;
    protected override SummonMotion Motion => SummonMotion.Floating;
    protected override SpawnMode ZoneSpawnMode => SpawnMode.GroundPoint;

    protected override void Configure(SummonDefinition summon) {
        summon.targetFilter = TargetFilter.Player;
        summon.sensors = SummonSensor.Radius;
        summon.sensorRadius = sensorRadius;
        summon.moveSpeed = moveSpeed;
        summon.floatingHeight = floatingHeight;
    }
}
