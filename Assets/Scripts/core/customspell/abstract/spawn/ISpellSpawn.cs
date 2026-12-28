using System;
using System.Collections;
using System.Collections.Generic;
using JetBrains.Annotations;
using UnityEngine;

public interface ISpellSpawn {
    private const float RayLength = 50f;

    IEnumerator Request(SpawnContext context, Action<SpawnContext> spawn);

    IEnumerable<SpawnContext> ShapeCenter(SpawnContext context);

    public static int InstanceCount(SpawnContext context) {
        var instanceMulti = 1f;
        if (!context.spell.spawn.disableInstanceMultiplier) {
            instanceMulti = context.caster.GetComponent<Stats>()?.GetFinal(StatType.ProjectileCount) ?? 1f;
        }

        var instanceCount = (int)Math.Floor(context.spawn.instanceCount * instanceMulti);
        if (context.spawn.instanceLimit > 0 && instanceCount > context.spawn.instanceLimit)
            instanceCount = context.spawn.instanceLimit;
        return instanceCount;
    }

    public static Quaternion RotationFromNormal(Vector3 forwardHint, Vector3 normal) {
        var forwardOnPlane = Vector3.ProjectOnPlane(forwardHint, normal);
        if (forwardOnPlane.sqrMagnitude < 0.0001f)
            forwardOnPlane = Vector3.ProjectOnPlane(Vector3.forward, normal);
        return Quaternion.LookRotation(forwardOnPlane.normalized, normal);
    }

    public static SpawnContext FromHit(SpawnContext context, RaycastHit hit, Vector3 direction) {
        var forward = Vector3.ProjectOnPlane(direction, hit.normal);
        if (forward.sqrMagnitude < 0.0001f)
            forward = direction;

        forward.Normalize();

        return context with {
            position = hit.point + hit.normal * 0.1f,
            rotation = RotationFromNormal(forward, hit.normal),
            forward = forward
        };
    }

    [CanBeNull]
    public static SpawnContext GroundPos(
        SpawnContext context,
        Vector3 direction,
        out RaycastHit hitInfo,
        Vector3 secondDirection = default,
        LayerMask layerMask = default
    ) {
        if (context.branch && context.spawn.spawnMode != SpawnMode.DirectDown) {
            hitInfo = new RaycastHit {
                point = context.position,
                normal = context.forward
            };
            return context;
        }

        var maxDistance = context.spawn.raycastMaxDistance;
        var origin = context.position;
        var mask = layerMask == default ? context.spell.defaultRaycast : layerMask;

        if (Physics.Raycast(origin - direction * 0.1f, direction, out var hit, maxDistance, mask)) {
            if (secondDirection != default) {
                origin = hit.point + hit.normal * 0.1f;
                var second = secondDirection.normalized;
                if (Physics.Raycast(origin - second * 0.1f, second, out var hit2, maxDistance, mask)) {
                    hitInfo = hit2;
                    return FromHit(context, hit2, direction);
                }

                hitInfo = new RaycastHit();
                return null;
            }

            hitInfo = hit;
            return FromHit(context, hit, direction);
        }

        if (context.spawn.spawnMode == SpawnMode.DirectDown) {
            if (context.spawn.allowAtMaxDistance) {
                hitInfo = new RaycastHit {
                    point = origin + direction * maxDistance,
                    normal = Vector3.up
                };
                return context with {
                    position = hitInfo.point,
                    rotation = Quaternion.identity,
                };
            }
            
            hitInfo = new RaycastHit();
            return null;
        }

        if (Physics.Raycast(origin + direction * maxDistance, Vector3.down, out hit, RayLength, mask)) {
            hitInfo = hit;
            return FromHit(context, hit, direction);
        }

        if (Physics.Raycast(origin + Vector3.up, Vector3.down, out hit, RayLength, mask)) {
            hitInfo = hit;
            return FromHit(context, hit, direction);
        }

        hitInfo = new RaycastHit();
        return null;
    }

    public static ISpellSpawn GetMode(SpawnMode mode) {
        return mode switch {
            SpawnMode.Direct => new DirectSpawn(),
            SpawnMode.DirectDown => new DirectDownSpawn(),
            SpawnMode.DirectDownForward => new DirectDownForwardSpawn(),
            SpawnMode.Arc => new ArcSpawn(),
            SpawnMode.GroundPoint => new GroundPointSpawn(),
            SpawnMode.GroundPointArc => new GroundPointArcSpawn(),
            SpawnMode.GroundPointArcDown => new GroundPointArcDownSpawn(),
            SpawnMode.GroundPointForward => new GroundPointForwardSpawn(),
            SpawnMode.GroundPointCircleUp => new GroundPointCircleUpSpawn(),
            SpawnMode.GroundPointDiskUp => new GroundPointDiskUpSpawn(),
            SpawnMode.Cone => new ConeSpawn(),
            SpawnMode.RayCast => new RayCastSpawn(),
            _ => null
        };
    }
}