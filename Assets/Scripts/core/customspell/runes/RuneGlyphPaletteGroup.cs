using TMPro;
using UnityEngine;

/** Раздел палитры: заголовок и карточки рун одного типа */
public class RuneGlyphPaletteGroup : MonoBehaviour {
    [SerializeField] private TMP_Text title;
    [SerializeField] private RectTransform items;

    public RectTransform Items => items;

    public void SetTitle(string text) {
        title.text = text;
    }
}
