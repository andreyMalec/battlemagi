using System.Collections.Generic;
using UnityEngine;

public class PlayerEffectUI_NEW : MonoBehaviour {
    [SerializeField] private PlayerEffectPopupView effectPrefab;
    [SerializeField] private RectTransform placementArea;
    [SerializeField] private Vector2 effectSize = new(360f, 96f);
    [SerializeField] private Vector2 spacing = new(16f, 12f);
    [SerializeField] private Vector2 randomRotation = new(-6f, 6f);
    [SerializeField] private int maxPlacementAttempts = 24;
    [SerializeField] private float duration = 5f;

    private readonly Queue<QueuedEffect> _queue = new();
    private readonly List<ActiveEffect> _active = new();

    private struct QueuedEffect {
        public string effectName;
        public string description;
        public Color color;
    }

    private class ActiveEffect {
        public PlayerEffectPopupView view;
        public Rect occupiedRect;
        public float endTime;
        public float duration;
    }

    public void Show(string effectName, string _description, Color _color) {
        _queue.Enqueue(new QueuedEffect {
            effectName = effectName,
            description = _description,
            color = _color,
        });
    }

    private void Update() {
        var now = Time.unscaledTime;
        for (int i = _active.Count - 1; i >= 0; i--) {
            var effect = _active[i];
            var remains = effect.endTime - now;
            if (remains <= 0f) {
                Destroy(effect.view.gameObject);
                _active.RemoveAt(i);
                continue;
            }

            var progress = remains / effect.duration;
            effect.view.SetProgress(progress);
        }

        while (_queue.Count > 0) {
            var queued = _queue.Peek();
            if (!TryFindPlacement(out var position, out var occupiedRect)) {
                break;
            }

            var view = Instantiate(effectPrefab, placementArea);
            view.RectTransform.anchoredPosition = position;
            view.RectTransform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(randomRotation.x, randomRotation.y));
            view.Set(queued.effectName, queued.description, queued.color);
            view.SetProgress(1f);

            _active.Add(new ActiveEffect {
                view = view,
                occupiedRect = occupiedRect,
                endTime = now + duration,
                duration = duration,
            });

            _queue.Dequeue();
        }
    }

    private bool TryFindPlacement(out Vector2 position, out Rect occupiedRect) {
        var area = placementArea.rect;
        var halfWidth = effectSize.x * 0.5f + spacing.x;
        var halfHeight = effectSize.y * 0.5f + spacing.y;
        var minX = area.xMin + halfWidth;
        var maxX = area.xMax - halfWidth;
        var minY = area.yMin + halfHeight;
        var maxY = area.yMax - halfHeight;

        if (maxX <= minX || maxY <= minY) {
            position = Vector2.zero;
            occupiedRect = default;
            return false;
        }

        for (int i = 0; i < maxPlacementAttempts; i++) {
            var candidate = new Vector2(
                UnityEngine.Random.Range(minX, maxX),
                UnityEngine.Random.Range(minY, maxY)
            );
            var rect = BuildOccupiedRect(candidate);
            if (!IntersectsAny(rect)) {
                position = candidate;
                occupiedRect = rect;
                return true;
            }
        }

        var stepX = Mathf.Max(8f, effectSize.x + spacing.x);
        var stepY = Mathf.Max(8f, effectSize.y + spacing.y);
        for (var y = maxY; y >= minY; y -= stepY) {
            for (var x = minX; x <= maxX; x += stepX) {
                var candidate = new Vector2(x, y);
                var rect = BuildOccupiedRect(candidate);
                if (!IntersectsAny(rect)) {
                    position = candidate;
                    occupiedRect = rect;
                    return true;
                }
            }
        }

        position = Vector2.zero;
        occupiedRect = default;
        return false;
    }

    private Rect BuildOccupiedRect(Vector2 center) {
        var width = effectSize.x + spacing.x * 2f;
        var height = effectSize.y + spacing.y * 2f;
        return new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
    }

    private bool IntersectsAny(Rect rect) {
        for (int i = 0; i < _active.Count; i++) {
            if (_active[i].occupiedRect.Overlaps(rect)) {
                return true;
            }
        }

        return false;
    }
}