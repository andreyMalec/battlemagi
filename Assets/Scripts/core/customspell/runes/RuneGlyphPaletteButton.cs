using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RuneGlyphPaletteButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler {
    [SerializeField] private RuneUiTheme theme;
    [SerializeField] private Button button;
    [SerializeField] private Image border;
    [SerializeField] private RuneIconView icon;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text manaCost;

    private RuneGlyphPaletteView _palette;

    public RuneGlyphDefinition Glyph { get; private set; }

    public void Setup(RuneGlyphDefinition glyph, RuneGlyphPaletteView palette) {
        Glyph = glyph;
        _palette = palette;
        title.text = RuneText.Name(glyph);
        manaCost.text = $"{glyph.baseCost:0.##}";
        icon.Bind(glyph);
        button.onClick.AddListener(() => _palette.Click(Glyph));
        SetSelected(false);
    }

    public void SetSelected(bool selected) {
        border.color = selected ? theme.selected : theme.cardBorder;
    }

    public void OnPointerEnter(PointerEventData eventData) {
        _palette.SetHovered(Glyph);
    }

    public void OnPointerExit(PointerEventData eventData) {
        _palette.ClearHovered(Glyph);
    }

    public void OnBeginDrag(PointerEventData eventData) {
        // Иначе руна, которую отпустили над своей же карточкой, получит еще и щелчок
        eventData.eligibleForClick = false;
        _palette.BeginDrag(Glyph);
    }

    public void OnDrag(PointerEventData eventData) {
    }

    public void OnEndDrag(PointerEventData eventData) {
        _palette.EndDrag(Glyph);
    }
}
