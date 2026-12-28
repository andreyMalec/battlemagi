using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RuneGlyphPaletteView : MonoBehaviour {
    [Serializable]
    private class Filter {
        [Tooltip("Показывать все типы")] public bool all;
        public RuneGlyphType type;
        public Button button;
        public Image fill;
        public TMP_Text label;
    }

    [SerializeField] private RuneUiTheme theme;
    [SerializeField] private RectTransform itemsRoot;
    [SerializeField] private RuneGlyphPaletteGroup groupPrefab;
    [SerializeField] private RuneGlyphPaletteButton itemPrefab;
    [SerializeField] private TMP_InputField searchInput;
    [SerializeField] private TMP_Text emptyText;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private List<Filter> filters = new List<Filter>();

    private static readonly RuneGlyphType[] GroupOrder = {
        RuneGlyphType.Core,
        RuneGlyphType.Trigger,
        RuneGlyphType.Element,
        RuneGlyphType.Property,
        RuneGlyphType.Movement,
    };

    private readonly List<RuneGlyphPaletteButton> _items = new List<RuneGlyphPaletteButton>();
    private readonly List<RuneGlyphDefinition> _allGlyphs = new List<RuneGlyphDefinition>();
    private string _selectedGlyphId = string.Empty;
    private Filter _filter;

    public event Action<RuneGlyphDefinition> GlyphClicked;
    public event Action<RuneGlyphDefinition> GlyphDragStarted;
    public event Action<RuneGlyphDefinition> GlyphDragEnded;

    /** Руна под курсором или null */
    public RuneGlyphDefinition Hovered { get; private set; }

    public bool SearchFocused => searchInput.isFocused;

    private void Awake() {
        searchInput.onValueChanged.AddListener(_ => RebuildVisibleItems());
        for (var i = 0; i < filters.Count; i++) {
            var filter = filters[i];
            filter.button.onClick.AddListener(() => SelectFilter(filter));
        }

        SelectFilter(filters[0]);
    }

    private void OnDisable() {
        Hovered = null;
    }

    public void Bind(IReadOnlyList<RuneGlyphDefinition> glyphs) {
        _allGlyphs.Clear();
        for (var i = 0; i < glyphs.Count; i++) {
            if (glyphs[i] != null)
                _allGlyphs.Add(glyphs[i]);
        }

        RebuildVisibleItems();
    }

    public void SetSelectedGlyph(string glyphId) {
        _selectedGlyphId = glyphId ?? string.Empty;
        for (var i = 0; i < _items.Count; i++) {
            _items[i].SetSelected(_items[i].Glyph.glyphId == _selectedGlyphId);
        }
    }

    /** Курсор над палитрой: сюда возвращают руны с поля */
    public bool Contains(PointerEventData eventData) {
        return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, eventData.position, eventData.pressEventCamera);
    }

    public void Click(RuneGlyphDefinition glyph) {
        GlyphClicked?.Invoke(glyph);
    }

    public void BeginDrag(RuneGlyphDefinition glyph) {
        GlyphDragStarted?.Invoke(glyph);
    }

    public void EndDrag(RuneGlyphDefinition glyph) {
        GlyphDragEnded?.Invoke(glyph);
    }

    public void SetHovered(RuneGlyphDefinition glyph) {
        Hovered = glyph;
    }

    public void ClearHovered(RuneGlyphDefinition glyph) {
        // На соседнюю карточку курсор мог войти раньше, чем вышел с этой
        if (Hovered == glyph)
            Hovered = null;
    }

    private void SelectFilter(Filter selected) {
        _filter = selected;
        for (var i = 0; i < filters.Count; i++) {
            var active = filters[i] == selected;
            filters[i].fill.color = active ? theme.accent : Color.clear;
            filters[i].label.color = active ? theme.accentText : theme.text;
        }

        RebuildVisibleItems();
    }

    private void RebuildVisibleItems() {
        Hovered = null;
        _items.Clear();
        for (var i = itemsRoot.childCount - 1; i >= 0; i--) {
            Destroy(itemsRoot.GetChild(i).gameObject);
        }

        for (var i = 0; i < GroupOrder.Length; i++) {
            AddGroup(GroupOrder[i]);
        }

        emptyText.gameObject.SetActive(_items.Count == 0 && _allGlyphs.Count > 0);
        scroll.verticalNormalizedPosition = 1f;
        SetSelectedGlyph(_selectedGlyphId);
    }

    private void AddGroup(RuneGlyphType type) {
        if (!_filter.all && _filter.type != type)
            return;

        var glyphs = _allGlyphs.FindAll(it => it.glyphType == type && PassesSearch(it));
        if (glyphs.Count == 0)
            return;

        glyphs.Sort((a, b) => string.Compare(RuneText.Name(a), RuneText.Name(b), StringComparison.OrdinalIgnoreCase));
        var group = Instantiate(groupPrefab, itemsRoot);
        group.SetTitle(RuneText.Group(type));
        for (var i = 0; i < glyphs.Count; i++) {
            var item = Instantiate(itemPrefab, group.Items);
            item.Setup(glyphs[i], this);
            _items.Add(item);
        }
    }

    private bool PassesSearch(RuneGlyphDefinition glyph) {
        var query = searchInput.text.Trim();
        if (query.Length == 0)
            return true;

        // Английские имена остаются рабочими и на русском: их видно в описаниях и в чате
        return Contains(RuneText.Name(glyph), query) || Contains(glyph.displayName, query) ||
               Contains(glyph.glyphId, query) ||
               glyph.glyphTags.Exists(it => Contains(it.name, query) || Contains(RuneText.Tag(it), query));
    }

    private static bool Contains(string text, string query) {
        return !string.IsNullOrEmpty(text) && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
