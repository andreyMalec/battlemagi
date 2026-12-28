using UnityEngine;

/**
 * Тотем
 * Стоит на месте и всегда атакует
 */
[CreateAssetMenu(fileName = "Totem", menuName = "Glyphs/Summon/Totem")]
public class GlyphTotem : SummonGlyphBase {
    protected override SummonBrain Brain => SummonBrain.AlwaysAttack;
    protected override SummonMotion Motion => SummonMotion.NoMotion;
    protected override SpawnMode ZoneSpawnMode => SpawnMode.DirectDown;
}
