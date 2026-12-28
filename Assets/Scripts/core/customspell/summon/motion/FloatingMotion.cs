using UnityEngine;

public class FloatingMotion : ILocomotion {
    private const float GroundProbeOffset = 0.5f;
    private const float CeilingOffset = 0.5f;

    private readonly float _speed;
    private readonly float _minDistance;
    private readonly float _groundHeight;
    private readonly LayerMask _groundMask;
    private readonly float _raycastDistance;

    public FloatingMotion(
        float speed,
        float minDistance = 0f,
        float groundHeight = 0f,
        LayerMask groundMask = default,
        float raycastDistance = 100f
    ) {
        _speed = speed;
        _minDistance = minDistance;
        _groundHeight = groundHeight;
        _groundMask = groundMask == default ? ~0 : groundMask;
        _raycastDistance = raycastDistance;
    }

    public void Move(AIContext ctx, Vector3 target) {
        var pos = ctx.Self.position;
        var planar = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
        var dist = planar.magnitude;
        var maxStep = _speed * Time.deltaTime * ctx.Stats.GetFinal(StatType.MoveSpeed);
        if (maxStep <= 0f) return;

        var moving = dist > _minDistance;
        var nextPos = pos;
        if (moving)
            nextPos += planar / dist * Mathf.Min(dist - _minDistance, maxStep);
        // Высоту меняем и стоя на месте: цель может подняться или спуститься
        if (_groundHeight > 0f && TryGetHeight(nextPos, target.y, out var height))
            nextPos.y = Mathf.MoveTowards(pos.y, height, maxStep);
        ctx.Self.position = nextPos;

        var look = planar;
        if (!moving) {
            if (ctx.ActiveTarget == null) return;
            look = ctx.ActiveTarget.Position - nextPos;
            look.y = 0f;
        }

        if (look.sqrMagnitude > 0f)
            ctx.Self.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
    }

    private bool TryGetHeight(Vector3 pos, float targetY, out float height) {
        height = pos.y;

        // Землю ищем с уровня цели, иначе в помещении существо поднимется на крышу
        if (!RaycastGround(new Vector3(pos.x, targetY + GroundProbeOffset, pos.z), out var ground) &&
            !RaycastGround(pos + Vector3.up * _raycastDistance, out ground))
            return false;

        height = ground.point.y + _groundHeight;
        if (Physics.Raycast(ground.point + Vector3.up * 0.1f, Vector3.up, out var ceiling,
                _groundHeight + CeilingOffset, _groundMask, QueryTriggerInteraction.Ignore))
            height = Mathf.Max(ground.point.y, Mathf.Min(height, ceiling.point.y - CeilingOffset));

        return true;
    }

    private bool RaycastGround(Vector3 origin, out RaycastHit hit) {
        return Physics.Raycast(origin, Vector3.down, out hit, _raycastDistance * 2f, _groundMask,
            QueryTriggerInteraction.Ignore);
    }

    public void Stop() {
    }
}
