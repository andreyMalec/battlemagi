public class KillOnHitAction : ISpellAction {
    public override void Apply(ISpellContext context, SpellEvent evt) {
        if (evt is not OnHitEvent hit) return;
        if (!hit.ShapeHit.Target.TryGetComponent<SpellInstance>(out var instance)) return;
        base.Apply(context, evt);
        context.SendEvent(new OnEnemySpellKillEvent());
        instance.Bind.Context.View.Kill(context);
    }
}