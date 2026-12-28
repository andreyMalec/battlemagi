public class KillAtMaxDistanceAction : ISpellAction {
    public override void Apply(ISpellContext context, SpellEvent evt) {
        base.Apply(context, evt);
        context.View.Kill(context);
    }
}
