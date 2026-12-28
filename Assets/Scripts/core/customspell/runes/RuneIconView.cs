using TMPro;
using UnityEngine;
using UnityEngine.UI;

/** Цветной шестиугольник руны со значком, а пока значка нет - с первыми буквами имени */
public class RuneIconView : MonoBehaviour {
    [SerializeField] private RuneUiTheme theme;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text letters;

    public void Bind(RuneGlyphDefinition glyph) {
        background.color = theme.GetColor(glyph);
        icon.enabled = glyph.icon != null;
        icon.sprite = glyph.icon;
        letters.enabled = glyph.icon == null;
        letters.text = RuneText.Letters(glyph);
    }
}
