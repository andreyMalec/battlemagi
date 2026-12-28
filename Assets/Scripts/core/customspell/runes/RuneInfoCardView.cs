using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/** Карточка руны под полем: что это, что делает и с чем сочетается */
public class RuneInfoCardView : MonoBehaviour {
    [SerializeField] private GameObject content;
    [SerializeField] private GameObject emptyText;
    [SerializeField] private RuneIconView icon;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text type;
    [SerializeField] private TMP_Text manaCost;
    [SerializeField] private TMP_Text description;
    [SerializeField] private TMP_Text conditions;

    private RuneGlyphDefinition _glyph;
    private bool _bound;

    /** null - руна не выбрана */
    public void Show(RuneGlyphDefinition glyph) {
        if (_bound && _glyph == glyph)
            return;

        _bound = true;
        _glyph = glyph;
        content.SetActive(glyph != null);
        emptyText.SetActive(glyph == null);
        if (glyph == null)
            return;

        icon.Bind(glyph);
        title.text = RuneText.Name(glyph);
        type.text = DescribeType(glyph);
        manaCost.text = R.Rune("craft.manaCost", $"{glyph.baseCost:0.##}");
        var text = RuneText.Description(glyph);
        description.text = text;
        description.gameObject.SetActive(!string.IsNullOrEmpty(text));
        conditions.text = DescribeConditions(glyph);
    }

    /** Следующий Show обновит карточку, даже если руна та же */
    public void Invalidate() {
        _bound = false;
    }

    private static string DescribeType(RuneGlyphDefinition glyph) {
        // У ядра метки говорят, что это за заклинание, у остальных повторяют имя руны
        if (glyph.glyphType != RuneGlyphType.Core || glyph.glyphTags.Count == 0)
            return RuneText.Type(glyph.glyphType);
        return $"{RuneText.Type(glyph.glyphType)}, {RuneText.Tag(glyph.glyphTags[0]).ToLower()}";
    }

    private static string DescribeConditions(RuneGlyphDefinition glyph) {
        var lines = new List<string>();
        if (glyph.RequiresSpellInput || glyph.glyphType == RuneGlyphType.Trigger)
            lines.Add(R.Rune("craft.needsInput"));
        if (glyph.requiredTags.Count > 0)
            lines.Add(R.Rune("craft.requires", JoinTags(glyph.requiredTags)));
        if (glyph.forbiddenTags.Count > 0)
            lines.Add(R.Rune("craft.forbidden", JoinTags(glyph.forbiddenTags)));
        return lines.Count == 0 ? R.Rune("craft.noConditions") : string.Join(" ", lines);
    }

    private static string JoinTags(List<SpellTag> tags) {
        return string.Join(", ", tags.Select(it => RuneText.Tag(it).ToLower()));
    }
}
