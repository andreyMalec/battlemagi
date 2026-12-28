using UnityEngine;

/**
 * Уменьшает экран целиком, если места меньше, чем нужно верстке: на широких и на квадратных мониторах
 */
public class FitMinSize : MonoBehaviour {
    [SerializeField] private Vector2 minSize = new Vector2(1600f, 900f);

    private Vector2 _available;

    private void OnEnable() {
        _available = Vector2.zero;
        Fit();
    }

    private void Update() {
        Fit();
    }

    private void Fit() {
        var parent = transform.parent as RectTransform;
        if (parent == null || parent.rect.size == _available)
            return;

        _available = parent.rect.size;
        if (_available.x <= 0f || _available.y <= 0f)
            return;

        var scale = Mathf.Min(1f, _available.x / minSize.x, _available.y / minSize.y);
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.localScale = new Vector3(scale, scale, 1f);
        rect.sizeDelta = _available / scale;
    }
}
