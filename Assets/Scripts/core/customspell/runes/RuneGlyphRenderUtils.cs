using System.Collections.Generic;
using UnityEngine;

public static class RuneGlyphRenderUtils {
    private static readonly HexCoord[] SideDeltas = {
        new HexCoord(1, 0),
        new HexCoord(1, -1),
        new HexCoord(0, -1),
        new HexCoord(-1, 0),
        new HexCoord(-1, 1),
        new HexCoord(0, 1)
    };

    private static readonly float[] SideAnglesDeg = {
        0f,
        -60f,
        -120f,
        180f,
        120f,
        60f
    };

    public static HexCoord GetSideDelta(int side) {
        return SideDeltas[NormalizeSide(side)];
    }

    public static int NormalizeSide(int side) {
        return ((side % 6) + 6) % 6;
    }

    public static float GetSideAngleDeg(int side) {
        return SideAnglesDeg[NormalizeSide(side)];
    }

    public static bool[] BuildContourMask(HexCoord cell, string placementId, Dictionary<HexCoord, string> occupiedToPlacement) {
        var mask = new bool[6];
        for (var side = 0; side < 6; side++) {
            var neighbor = cell + SideDeltas[side];
            if (!occupiedToPlacement.TryGetValue(neighbor, out var neighborPlacement) || neighborPlacement != placementId) {
                mask[side] = true;
            }
        }

        return mask;
    }

    /** Клетки руны на поле, первая - выход */
    public static List<HexCoord> GetCells(RuneGlyphDefinition glyph, HexCoord anchor, int rotation) {
        var cells = new List<HexCoord>(glyph.shape.Count);
        for (var i = 0; i < glyph.shape.Count; i++) {
            cells.Add(anchor + HexCoord.Rotate(glyph.shape[i].ToCoord(), rotation));
        }

        return cells;
    }

    public static int GetOutputSide(RuneGlyphDefinition glyph, int rotation) {
        return NormalizeSide(glyph.outputSide - rotation);
    }

    /** Клетка руны, ближайшая к ее середине: на ней значок, за нее же руну держит курсор */
    public static HexCoord GetCenterCell(RuneGlyphDefinition glyph) {
        var middle = Vector2.zero;
        for (var i = 0; i < glyph.shape.Count; i++) {
            middle += ToPlane(glyph.shape[i].ToCoord()) / glyph.shape.Count;
        }

        var best = new HexCoord(0, 0);
        var bestDistance = float.MaxValue;
        for (var i = 0; i < glyph.shape.Count; i++) {
            var cell = glyph.shape[i].ToCoord();
            var distance = (ToPlane(cell) - middle).sqrMagnitude;
            // Зазор нужен, чтобы из одинаково близких клеток всегда выбиралась первая
            if (distance >= bestDistance - 0.001f)
                continue;
            best = cell;
            bestDistance = distance;
        }

        return best;
    }

    /** Центр клетки на плоскости при радиусе клетки 1 */
    public static Vector2 ToPlane(HexCoord coord) {
        return new Vector2(Mathf.Sqrt(3f) * (coord.q + 0.5f * coord.r), 1.5f * coord.r);
    }

    /** Клетка, в которую попадает точка плоскости при радиусе клетки 1 */
    public static HexCoord FromPlane(Vector2 point) {
        var r = point.y / 1.5f;
        var q = point.x / Mathf.Sqrt(3f) - r * 0.5f;
        var s = -q - r;
        var roundQ = Mathf.RoundToInt(q);
        var roundR = Mathf.RoundToInt(r);
        var roundS = Mathf.RoundToInt(s);
        var errorQ = Mathf.Abs(roundQ - q);
        var errorR = Mathf.Abs(roundR - r);
        var errorS = Mathf.Abs(roundS - s);
        // Сумма координат должна остаться нулевой, поправляем ту, что округлилась сильнее всех
        if (errorQ > errorR && errorQ > errorS)
            roundQ = -roundR - roundS;
        else if (errorR > errorS)
            roundR = -roundQ - roundS;
        return new HexCoord(roundQ, roundR);
    }

    public static bool[] BuildContourMask(HexCoord cell, HashSet<HexCoord> shape) {
        var mask = new bool[6];
        for (var side = 0; side < 6; side++) {
            var neighbor = cell + SideDeltas[side];
            if (!shape.Contains(neighbor))
                mask[side] = true;
        }

        return mask;
    }
}


