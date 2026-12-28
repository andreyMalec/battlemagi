using System.Collections.Generic;
using UnityEngine;

public class LineProjectileShape : IShape {
    private const int MaxHits = 16;
    private const float SpellBroadphasePadding = 8f;

    private ISpellContext _context;
    private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
    private readonly List<SpellInstance> _spellCandidates = new();

    public void Init(ISpellContext context) {
        _context = context;
    }

    public IEnumerable<ShapeHit> Query() {
        using (SpellMetrics.Measure(SpellMetricSection.LineProjectileShapeQuery)) {
            var origin = _context.Movement.Transform.position;
            var newPos = _context.Movement.Sample(_context.DeltaTime);
            var delta = newPos - origin;
            var distance = delta.magnitude;
            if (distance <= 0.001f)
                yield break;

            var direction = delta / distance;
            var bestDistance = float.MaxValue;

            var hasSolidHit = false;
            RaycastHit hit = default;
            var hitCount = Physics.RaycastNonAlloc(
                origin,
                direction,
                _hits,
                distance,
                _context.Spell.defaultRaycast,
                QueryTriggerInteraction.Ignore
            );
            for (var i = 0; i < hitCount; i++) {
                var candidate = _hits[i];
                var collider = candidate.collider;
                if (collider == null)
                    continue;
                if (IsCasterCollider(collider))
                    continue;
                if (candidate.distance >= bestDistance)
                    continue;

                bestDistance = candidate.distance;
                hit = candidate;
                hasSolidHit = true;
            }

            Draggable bestDraggable = null;
            RaycastHit bestDraggableHit = default;
            var ray = new Ray(origin, direction);
            var draggables = Draggable.Active;
            for (var i = 0; i < draggables.Count; i++) {
                var draggable = draggables[i];
                if (draggable == null)
                    continue;
                // check layer of object in raycast layers
                if ((_context.Spell.defaultRaycast & (1 << draggable.gameObject.layer)) == 0)
                    continue;
                if (!draggable.TryRaycast(ray, distance, out var draggableHit))
                    continue;
                if (draggableHit.distance >= bestDistance)
                    continue;

                bestDistance = draggableHit.distance;
                bestDraggable = draggable;
                bestDraggableHit = draggableHit;
            }

            SpellInstance bestSpell = null;
            Vector3 bestSpellPoint = default;
            Vector3 bestSpellNormal = default;
            if (_context.Spell.projectile.destroyIncomingSpells) {
                TryGetClosestZoneSpellHit(_context, origin, newPos, direction, distance, ref bestDistance,
                    ref bestSpell, ref bestSpellPoint, ref bestSpellNormal);
            }

            if (bestDraggable != null) {
                yield return new ShapeHit {
                    Target = bestDraggable.gameObject,
                    Point = bestDraggableHit.point,
                    Normal = bestDraggableHit.normal
                };
                yield break;
            }

            if (bestSpell != null) {
                yield return new ShapeHit {
                    Target = bestSpell.gameObject,
                    Point = bestSpellPoint,
                    Normal = bestSpellNormal
                };
                yield break;
            }

            if (hasSolidHit) {
                yield return new ShapeHit { Target = hit.collider.gameObject, Point = hit.point, Normal = hit.normal };
            }
        }
    }

    private void TryGetClosestZoneSpellHit(
        ISpellContext context,
        Vector3 origin,
        Vector3 newPos,
        Vector3 direction,
        float maxDistance,
        ref float bestDistance,
        ref SpellInstance bestSpell,
        ref Vector3 bestPoint,
        ref Vector3 bestNormal
    ) {
        var min = Vector3.Min(origin, newPos) - Vector3.one * SpellBroadphasePadding;
        var max = Vector3.Max(origin, newPos) + Vector3.one * SpellBroadphasePadding;
        WorldTargetIndex.GetSpellsInBounds(min, max, _spellCandidates);

        for (var i = 0; i < _spellCandidates.Count; i++) {
            var inst = _spellCandidates[i];
            if (inst == null)
                continue;
            if (inst.Bind == null)
                continue;

            var targetContext = inst.Bind.Context;
            if (targetContext == null)
                continue;
            if (targetContext == _context)
                continue;
            if (!targetContext.View.IsAlive)
                continue;
            if (targetContext.Spell.zone == null)
                continue;
            if (DamageRelationship.AreAllies(context, inst.OwnerId))
                continue;

            if (!TriggerZoneShapeBase.TryIntersectZone(targetContext, origin, direction, maxDistance,
                    out var hitDistance, out var hitPoint, out var hitNormal))
                continue;
            if (hitDistance >= bestDistance)
                continue;

            bestDistance = hitDistance;
            bestSpell = inst;
            bestPoint = hitPoint;
            bestNormal = hitNormal;
        }
    }

    private bool IsCasterCollider(Collider collider) {
        if (DamageUtils.TryGetOwnerFromCollider(collider, out var dam, out ParticipantId owner) && !dam.IsStructure)
            return owner == _context.OwnerId;

        return false;
    }
}