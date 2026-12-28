using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public abstract class RuneGlyphDefinition : ScriptableObject {
    public string glyphId;
    public bool enabled = true;
    [Tooltip("Запасное имя. На экране видно имя из таблицы Runes, ключ rune.name.<glyphId>")]
    public string displayName;
    [Tooltip("Белый рисунок на прозрачном фоне. Пока его нет, видны первые буквы имени")]
    public Sprite icon;
    [Tooltip("Свой цвет руны. Если он прозрачный, берется цвет типа из RuneUiTheme")]
    public Color color = Color.clear;
    public RuneGlyphType glyphType;
    [Range(0, 5)] public int outputSide;
    [Min(0f)] public float baseCost = 1f;
    [Min(0f)] public float repeatCostPercent = 0f;
    public List<SpellTag> glyphTags = new();
    public List<SpellTag> requiredTags = new();
    public List<SpellTag> forbiddenTags = new();
    public List<RuneShapeCell> shape = new() { new RuneShapeCell(0, 0) };

    public IReadOnlyList<HexCoord> GetLocalShape() {
        var cells = new List<HexCoord>(shape.Count);
        for (var i = 0; i < shape.Count; i++) {
            cells.Add(shape[i].ToCoord());
        }

        return cells;
    }

    /**
     * Руна ядра, которая принимает на вход другое ядро: собранное из него заклинание приходит в ctx.nestedSpell
     */
    public virtual bool RequiresSpellInput => false;

    public abstract bool Apply(RuneGlyphContext ctx);

#if UNITY_EDITOR
    private void OnValidate() {
        outputSide = ((outputSide % 6) + 6) % 6;
        if (baseCost < 0f)
            baseCost = 0f;
        if (repeatCostPercent < 0f)
            repeatCostPercent = 0f;
    }
#endif
}