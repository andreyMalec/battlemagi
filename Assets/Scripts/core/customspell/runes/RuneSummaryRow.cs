using TMPro;
using UnityEngine;

/** Строка сводки "Что получится" */
public class RuneSummaryRow : MonoBehaviour {
    [SerializeField] private RectTransform content;
    [SerializeField] private RuneIconView icon;
    [SerializeField] private TMP_Text label;
    [SerializeField] private float indent = 22f;

    public void Bind(RuneSummaryLine line) {
        content.offsetMin = new Vector2(line.depth * indent, 0f);
        icon.gameObject.SetActive(line.glyph != null);
        if (line.glyph != null)
            icon.Bind(line.glyph);
        label.text = line.text;
    }
}
