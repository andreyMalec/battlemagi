using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RuneHexCellButton : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler {
    [SerializeField] private Image background;
    [Tooltip("Линия сетки вокруг клетки")]
    [SerializeField] private Image frame;
    [Tooltip("Стороны контура. Лежат отдельно, чтобы поле могло поднять их над соседними клетками")]
    [SerializeField] private RectTransform contourLayer;
    [Tooltip("Значок руны и стрелка выхода, выше всех контуров")]
    [SerializeField] private RectTransform marksLayer;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text letters;
    [SerializeField] private Sprite dashSprite;
    [SerializeField] private float borderThickness = 3f;
    [SerializeField] private float selectedBorderThickness = 4f;
    [SerializeField] private float outputTriangleSize = 10f;
    [SerializeField] private float jointTriangleSize = 14f;

    private Action<RuneHexCellButton, PointerEventData> _onClick;
    private Action<RuneHexCellButton, PointerEventData> _onPointerDown;
    private Action<RuneHexCellButton, PointerEventData> _onBeginDrag;
    private Action<RuneHexCellButton, PointerEventData> _onDrag;
    private Action<RuneHexCellButton, PointerEventData> _onEndDrag;
    private readonly List<Image> _contourSides = new List<Image>(6);
    private Image _outputTriangle;
    private bool _layersDetached;
    private Color _backdrop;
    private float _opacity = 1f;
    private float _sqrt3_2;

    public HexCoord coord;

    private void Awake() {
        _sqrt3_2 = Mathf.Sqrt(3f) / 2f;
        BuildVisualLayers();
        SetIcon(null, string.Empty, Color.white);
    }

    public void Setup(
        HexCoord cellCoord,
        Action<RuneHexCellButton, PointerEventData> onClick,
        Action<RuneHexCellButton, PointerEventData> onPointerDown,
        Action<RuneHexCellButton, PointerEventData> onBeginDrag,
        Action<RuneHexCellButton, PointerEventData> onDrag,
        Action<RuneHexCellButton, PointerEventData> onEndDrag
    ) {
        coord = cellCoord;
        _onClick = onClick;
        _onPointerDown = onPointerDown;
        _onBeginDrag = onBeginDrag;
        _onDrag = onDrag;
        _onEndDrag = onEndDrag;
    }

    /** Размер по радиусу клетки, чтобы соседние клетки сходились без щелей */
    public void SetRadius(float radius) {
        ((RectTransform)transform).sizeDelta = new Vector2(radius * 2f, radius * 2f);
    }

    /** Переносит контур и значки в общие слои поля. Вызывать после того, как клетка встала на место */
    public void DetachLayers(RectTransform contours, RectTransform marks) {
        contourLayer.SetParent(contours, true);
        marksLayer.SetParent(marks, true);
        _layersDetached = true;
    }

    /**
     * Клетка бледнеет до цвета фона под ней. Прозрачность не подходит: через заливку видна линия сетки, и рисунок пропадает
     */
    public void Fade(Color backdrop, float opacity) {
        _backdrop = backdrop;
        _opacity = opacity;
        frame.color = Color.Lerp(backdrop, frame.color, opacity);
    }

    public void SetColor(Color color) {
        background.color = Color.Lerp(_backdrop, color, _opacity);
    }

    public void SetSprite(Sprite sprite) {
        background.sprite = sprite;
    }

    public void SetContour(Color color, bool[] sidesVisible, bool selected, bool dashed = false) {
        var rect = (RectTransform)transform;
        var radius = Mathf.Min(rect.rect.width, rect.rect.height) * 0.5f;
        var apothem = radius * _sqrt3_2;
        var highlighted = selected || dashed;
        var thickness = highlighted ? selectedBorderThickness : borderThickness;
        if (_layersDetached) {
            if (highlighted)
                contourLayer.SetAsLastSibling();
        } else {
            rect.SetSiblingIndex(selected ? 1000 : sidesVisible == null ? 0 : 100);
        }

        for (var side = 0; side < _contourSides.Count; side++) {
            var sideImage = _contourSides[side];
            sideImage.enabled = sidesVisible != null && side < sidesVisible.Length && sidesVisible[side];
            if (!sideImage.enabled)
                continue;

            sideImage.color = color;
            sideImage.sprite = dashed ? dashSprite : null;

            var normalAngle = RuneGlyphRenderUtils.GetSideAngleDeg(side);
            var normalRad = normalAngle * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(normalRad), Mathf.Sin(normalRad));
            var sideRect = (RectTransform)sideImage.transform;
            sideRect.anchoredPosition = dir * apothem;
            sideRect.localRotation = Quaternion.Euler(0f, 0f, normalAngle);
            // Чуть длиннее ребра, иначе на углах остаются выемки
            sideRect.sizeDelta = new Vector2(thickness, dashed ? radius : radius + thickness * 0.5f);
        }
    }

    /** joint - выход ведет в соседнюю руну, стрелка лежит прямо на стыке */
    public void SetOutputMarker(bool visible, int side, Color color, Sprite triangleSprite, bool joint = false) {
        _outputTriangle.enabled = visible;
        if (!visible)
            return;

        _outputTriangle.color = color;
        _outputTriangle.sprite = triangleSprite;

        var normalAngle = RuneGlyphRenderUtils.GetSideAngleDeg(side);
        var normalRad = normalAngle * Mathf.Deg2Rad;
        var dir = new Vector2(Mathf.Cos(normalRad), Mathf.Sin(normalRad));

        var rect = (RectTransform)transform;
        var apothem = Mathf.Min(rect.rect.width, rect.rect.height) * 0.5f * _sqrt3_2;
        var size = joint ? jointTriangleSize : outputTriangleSize;
        var triangleRect = (RectTransform)_outputTriangle.transform;
        triangleRect.anchoredPosition = dir * (joint ? apothem : apothem - size * 0.6f);
        triangleRect.localRotation = Quaternion.Euler(0f, 0f, normalAngle - 90f);
        triangleRect.sizeDelta = new Vector2(size, size);
    }

    /** Без значка показывает буквы, а с пустыми буквами прячет и их */
    public void SetIcon(Sprite sprite, string text, Color color) {
        icon.enabled = sprite != null;
        icon.sprite = sprite;
        icon.color = color;
        letters.enabled = sprite == null && !string.IsNullOrEmpty(text);
        letters.text = text;
        letters.color = color;
    }

    public void OnPointerClick(PointerEventData eventData) {
        _onClick?.Invoke(this, eventData);
    }

    public void OnPointerDown(PointerEventData eventData) {
        _onPointerDown?.Invoke(this, eventData);
    }

    public void OnBeginDrag(PointerEventData eventData) {
        _onBeginDrag?.Invoke(this, eventData);
    }

    public void OnDrag(PointerEventData eventData) {
        _onDrag?.Invoke(this, eventData);
    }

    public void OnEndDrag(PointerEventData eventData) {
        _onEndDrag?.Invoke(this, eventData);
    }

    private void BuildVisualLayers() {
        for (var side = 0; side < 6; side++) {
            var edge = CreateImage("Contour_" + side, contourLayer);
            edge.enabled = false;
            _contourSides.Add(edge);
        }

        _outputTriangle = CreateImage("OutputTriangle", marksLayer);
        _outputTriangle.enabled = false;
    }

    private static Image CreateImage(string imageName, RectTransform parent) {
        var go = new GameObject(imageName, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one;

        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }
}
