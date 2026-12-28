using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public struct RuneLoadoutEntry {
    public string title;
    public string details;
    public bool broken;
    public bool current;
    public Action onOpen;
    public Action onRemove;
}

/** Набор в бой: все места видны сразу, рядом с редактором */
public class RuneLoadoutView : MonoBehaviour {
    [SerializeField] private TMP_Text countText;
    [SerializeField] private List<RuneLoadoutSlotView> slots = new List<RuneLoadoutSlotView>();

    /** onAdd - действие первого свободного места, null, если добавить нечего */
    public void Show(IReadOnlyList<RuneLoadoutEntry> entries, Action onAdd) {
        countText.text = R.Rune("craft.loadout.count", entries.Count.ToString(), slots.Count.ToString());
        for (var i = 0; i < slots.Count; i++) {
            if (i < entries.Count) {
                var entry = entries[i];
                slots[i].ShowSpell(entry.title, entry.details, entry.broken, entry.current, entry.onOpen, entry.onRemove);
                continue;
            }

            var canAdd = i == entries.Count && onAdd != null;
            slots[i].ShowEmpty(R.Rune(canAdd ? "craft.loadout.add" : "craft.loadout.empty"), canAdd ? onAdd : null);
        }
    }
}
