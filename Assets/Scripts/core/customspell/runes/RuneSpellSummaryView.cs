using System.Collections.Generic;
using UnityEngine;

public class RuneSpellSummaryView : MonoBehaviour {
    [SerializeField] private RectTransform rowsRoot;
    [SerializeField] private RuneSummaryRow rowPrefab;
    [Tooltip("Строки сжимаются по высоте, больше стольких уже не прочитать")]
    [SerializeField] private int maxRows = 8;

    private readonly List<RuneSummaryRow> _rows = new List<RuneSummaryRow>();

    /** null - заклинание пока не собирается */
    public void Show(SpellDefinition spell) {
        var lines = spell == null ? new List<RuneSummaryLine>() : RuneSpellSummary.Describe(spell);
        if (lines.Count == 0)
            lines.Add(new RuneSummaryLine { text = R.Rune("summary.empty") });
        if (lines.Count > maxRows) {
            lines.RemoveRange(maxRows - 1, lines.Count - maxRows + 1);
            lines.Add(new RuneSummaryLine { text = "..." });
        }

        while (_rows.Count < lines.Count) {
            _rows.Add(Instantiate(rowPrefab, rowsRoot));
        }

        for (var i = 0; i < _rows.Count; i++) {
            _rows[i].gameObject.SetActive(i < lines.Count);
            if (i < lines.Count)
                _rows[i].Bind(lines[i]);
        }
    }
}
