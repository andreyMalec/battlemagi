using System.Collections.Generic;
using UnityEngine;

public abstract class TriggerZoneShapeBase : IShape {
    private readonly HashSet<GameObject> _inside = new();
    private readonly HashSet<GameObject> _current = new();
    private readonly List<GameObject> _exited = new();
    private readonly Dictionary<GameObject, Vector3> _points = new();
    private readonly List<SpellInstance> _spellCandidates = new();
    private readonly List<Damageable> _damageableCandidates = new();
    private readonly List<ShapeHit> _hits = new();

    private const float PlateHeightFactor = 0.2f;
    private const float ParallelEpsilon = 0.0001f;

    protected ISpellContext Context { get; private set; }

    public void Init(ISpellContext context) {
        Context = context;
        InitShape(context);
    }

    protected virtual void InitShape(ISpellContext context) {
    }

    public IEnumerable<ShapeHit> Query() {
        Query(_hits);
        return _hits;
    }

    public void Query(List<ShapeHit> results) {
        results.Clear();
        using (SpellMetrics.Measure(SpellMetricSection.TriggerSphereQuery)) {
            var center = Context.Movement.Transform.position;
            var bounds = GetBroadphaseBounds(center);
            var logsEnabled = GameConfig.SpellDebugLogsEnabled;

            _current.Clear();
            _points.Clear();

            if (Context.Spell.zone.destroyIncomingSpells) {
                using (SpellMetrics.Measure(SpellMetricSection.TriggerSphereSpellScan)) {
                    WorldTargetIndex.GetSpellsInBounds(bounds.min, bounds.max, _spellCandidates);
                    for (var i = 0; i < _spellCandidates.Count; i++) {
                        var inst = _spellCandidates[i];
                        if (inst == null) continue;
                        if (inst.Bind == null) continue;
                        if (inst.Bind.Context == Context) continue;
                        if (!inst.Bind.Context.View.IsAlive) continue;
                        if (DamageRelationship.AreAllies(Context, inst.OwnerId)) continue;

                        var targetGo = inst.Bind.Context.View.gameObject;
                        var point = targetGo.transform.position;
                        if (!ContainsPoint(point)) continue;

                        _current.Add(targetGo);
                        _points[targetGo] = point;
                        if (_inside.Add(targetGo)) {
                            if (logsEnabled)
                                SpellLog.Log($"[{Context.View.name}] OnZoneEnterEvent {targetGo}");
                            Context.SendEvent(new OnZoneEnterEvent(targetGo));
                        }
                    }
                }
            }

            using (SpellMetrics.Measure(SpellMetricSection.TriggerSphereDamageableScan)) {
                WorldTargetIndex.GetDamageablesInBounds(bounds.min, bounds.max, _damageableCandidates);
                for (var i = 0; i < _damageableCandidates.Count; i++) {
                    var inst = _damageableCandidates[i];
                    if (inst == null) continue;
                    if (inst.IsDead) continue;

                    var targetGo = inst.gameObject;
                    if (!TryGetDamageablePoint(inst, out var point)) continue;

                    _current.Add(targetGo);
                    _points[targetGo] = point;
                    if (_inside.Add(targetGo))
                        Context.SendEvent(new OnZoneEnterEvent(targetGo));
                }
            }

            if (_inside.Count != _current.Count) {
                _exited.Clear();
                foreach (var go in _inside) {
                    if (_current.Contains(go)) continue;
                    _exited.Add(go);
                }

                foreach (var go in _exited) {
                    _inside.Remove(go);
                    _points.Remove(go);
                    if (logsEnabled)
                        SpellLog.Log($"[{Context.View.name}] OnZoneExitEvent {go}");
                    Context.SendEvent(new OnZoneExitEvent(go));
                }
            }

            using (SpellMetrics.Measure(SpellMetricSection.TriggerSphereYieldHits)) {
                foreach (var go in _inside) {
                    if (go == null) continue;
                    results.Add(new ShapeHit {
                        Target = go,
                        Point = _points.TryGetValue(go, out var point) ? point : go.transform.position
                    });
                }
            }

#if UNITY_EDITOR
            DrawDebug(center);
#endif
        }
    }

    protected abstract Bounds GetBroadphaseBounds(Vector3 center);

    protected abstract bool ContainsPoint(Vector3 point);

    protected abstract bool TryGetStructurePoint(DamageableCollider collider, out Vector3 point);

    protected virtual void DrawDebug(Vector3 center) {
    }

    private bool TryGetDamageablePoint(Damageable damageable, out Vector3 point) {
        point = damageable.transform.position;
        if (damageable.IsStructure && damageable.Collider.type is DamageableColliderType.Box)
            return TryGetStructurePoint(damageable.Collider, out point);
        return ContainsPoint(point);
    }

    public static bool TryIntersectZone(
        ISpellContext zoneContext,
        Vector3 origin,
        Vector3 direction,
        float maxDistance,
        out float hitDistance,
        out Vector3 hitPoint,
        out Vector3 hitNormal
    ) {
        var zone = zoneContext.Spell.zone;
        var scale = zoneContext.Spell.scale * zoneContext.Stats.GetFinal(StatType.Scale);
        if (zone.shapeType is ZoneShapeType.Plate) {
            var side = scale * 2f;
            var halfExtents = new Vector3(side * 0.5f, side * PlateHeightFactor * 0.5f, side * 0.5f);
            return TryIntersectOrientedBox(
                zoneContext.Movement.Transform.position,
                zoneContext.Movement.Transform.rotation,
                halfExtents,
                origin,
                direction,
                maxDistance,
                out hitDistance,
                out hitPoint,
                out hitNormal
            );
        }

        return TryIntersectSphere(
            zoneContext.Movement.Transform.position,
            scale,
            origin,
            direction,
            maxDistance,
            out hitDistance,
            out hitPoint,
            out hitNormal
        );
    }

    private static bool TryIntersectSphere(
        Vector3 center,
        float radius,
        Vector3 origin,
        Vector3 direction,
        float maxDistance,
        out float hitDistance,
        out Vector3 hitPoint,
        out Vector3 hitNormal
    ) {
        var toOrigin = origin - center;
        var radiusSqr = radius * radius;
        var originInside = toOrigin.sqrMagnitude <= radiusSqr;
        if (originInside) {
            hitDistance = 0f;
            hitPoint = origin;
            hitNormal = toOrigin.sqrMagnitude > ParallelEpsilon ? toOrigin.normalized : -direction;
            return true;
        }

        var b = Vector3.Dot(toOrigin, direction);
        var c = toOrigin.sqrMagnitude - radiusSqr;
        var discriminant = b * b - c;
        if (discriminant < 0f) {
            hitDistance = 0f;
            hitPoint = default;
            hitNormal = default;
            return false;
        }

        var t = -b - Mathf.Sqrt(discriminant);
        if (t < 0f || t > maxDistance) {
            hitDistance = 0f;
            hitPoint = default;
            hitNormal = default;
            return false;
        }

        hitDistance = t;
        hitPoint = origin + direction * t;
        hitNormal = (hitPoint - center).normalized;
        return true;
    }

    private static bool TryIntersectOrientedBox(
        Vector3 boxCenter,
        Quaternion boxRotation,
        Vector3 halfExtents,
        Vector3 origin,
        Vector3 direction,
        float maxDistance,
        out float hitDistance,
        out Vector3 hitPoint,
        out Vector3 hitNormal
    ) {
        var invRotation = Quaternion.Inverse(boxRotation);
        var localOrigin = invRotation * (origin - boxCenter);
        var localDirection = invRotation * direction;

        var tMin = 0f;
        var tMax = maxDistance;
        var hitAxis = -1;
        var hitSign = 0f;

        for (var axis = 0; axis < 3; axis++) {
            var originAxis = localOrigin[axis];
            var directionAxis = localDirection[axis];
            var extent = halfExtents[axis];

            if (Mathf.Abs(directionAxis) <= ParallelEpsilon) {
                if (originAxis < -extent || originAxis > extent) {
                    hitDistance = 0f;
                    hitPoint = default;
                    hitNormal = default;
                    return false;
                }

                continue;
            }

            var t1 = (-extent - originAxis) / directionAxis;
            var t2 = (extent - originAxis) / directionAxis;
            var n1 = -1f;
            if (t1 > t2) {
                (t1, t2) = (t2, t1);
                n1 = 1f;
            }

            if (t1 > tMin) {
                tMin = t1;
                hitAxis = axis;
                hitSign = n1;
            }

            if (t2 < tMax)
                tMax = t2;

            if (tMin > tMax) {
                hitDistance = 0f;
                hitPoint = default;
                hitNormal = default;
                return false;
            }
        }

        if (tMin < 0f || tMin > maxDistance) {
            hitDistance = 0f;
            hitPoint = default;
            hitNormal = default;
            return false;
        }

        hitDistance = tMin;
        hitPoint = origin + direction * tMin;
        if (hitAxis < 0) {
            hitNormal = -direction;
            return true;
        }

        var localNormal = Vector3.zero;
        localNormal[hitAxis] = hitSign;
        hitNormal = boxRotation * localNormal;
        return true;
    }
}