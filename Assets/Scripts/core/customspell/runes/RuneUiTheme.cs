using System;
using System.Collections.Generic;
using UnityEngine;

/**
 * Цвета экрана рун в одном месте: их берут поле, палитра и карточка руны
 */
[CreateAssetMenu(fileName = "RuneUiTheme", menuName = "Glyphs/UI Theme")]
public class RuneUiTheme : ScriptableObject {
    public List<RuneGlyphColor> typeColors = new List<RuneGlyphColor>();

    [Header("Board")]
    public Color emptyCell = new Color(0.11f, 0.15f, 0.17f, 1f);
    public Color glyphBorder = new Color(0.08f, 0.08f, 0.12f, 1f);
    public Color joint = new Color(0.5f, 0.94f, 0.75f, 1f);
    [Tooltip("Выход руны, который пока никуда не ведет")]
    public Color freeOutput = new Color(1f, 1f, 1f, 0.45f);
    [Range(0f, 1f)] public float unlinkedOpacity = 0.5f;
    [Range(0f, 1f)] public float ghostOpacity = 0.6f;
    [Tooltip("Клетки за пределами поля: над ними руну можно держать и вращать, но не поставить")]
    [Range(0f, 1f)] public float outerCellOpacity = 0.5f;

    [Header("States")]
    public Color selected = new Color(0.5f, 0.94f, 0.75f, 1f);
    public Color warning = new Color(1f, 0.7f, 0.28f, 1f);
    public Color error = new Color(1f, 0.42f, 0.38f, 1f);

    [Header("Panels")]
    [Tooltip("Фон экрана: к нему бледнеют клетки за пределами поля")]
    public Color card = new Color(0.06f, 0.09f, 0.11f, 1f);
    public Color cardBorder = new Color(0.2f, 0.26f, 0.29f, 1f);
    public Color accent = new Color(0.88f, 0.35f, 0.87f, 1f);
    public Color accentText = new Color(0.06f, 0.08f, 0.09f, 1f);
    public Color text = new Color(0.95f, 0.93f, 0.89f, 1f);
    public Color secondaryText = new Color(0.66f, 0.71f, 0.72f, 1f);
    public Color mana = new Color(0.19f, 0.68f, 0.94f, 1f);

    public Color GetColor(RuneGlyphDefinition glyph) {
        if (glyph.color.a > 0f)
            return glyph.color;

        for (var i = 0; i < typeColors.Count; i++) {
            if (typeColors[i].type == glyph.glyphType)
                return typeColors[i].color;
        }

        return Color.gray;
    }
}

[Serializable]
public struct RuneGlyphColor {
    public RuneGlyphType type;
    public Color color;
}
