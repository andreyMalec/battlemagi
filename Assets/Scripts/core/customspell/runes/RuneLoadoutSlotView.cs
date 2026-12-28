using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/** Место в наборе для боя */
public class RuneLoadoutSlotView : MonoBehaviour {
    [SerializeField] private RuneUiTheme theme;
    [SerializeField] private Button button;
    [SerializeField] private Image fill;
    [SerializeField] private Image border;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text details;
    [SerializeField] private Button removeButton;

    public void ShowSpell(string spellName, string detailsText, bool broken, bool current, Action onOpen, Action onRemove) {
        title.text = spellName;
        title.color = theme.text;
        details.text = detailsText;
        details.color = broken ? theme.error : theme.mana;
        fill.color = theme.card;
        border.color = current ? theme.selected : theme.cardBorder;
        SetAction(button, onOpen);
        removeButton.gameObject.SetActive(onRemove != null);
        SetAction(removeButton, onRemove);
    }

    public void ShowEmpty(string text, Action onClick) {
        title.text = text;
        title.color = theme.secondaryText;
        details.text = string.Empty;
        fill.color = Color.clear;
        border.color = theme.cardBorder;
        SetAction(button, onClick);
        removeButton.gameObject.SetActive(false);
    }

    private static void SetAction(Button target, Action action) {
        target.onClick.RemoveAllListeners();
        target.interactable = action != null;
        if (action != null)
            target.onClick.AddListener(() => action());
    }
}
