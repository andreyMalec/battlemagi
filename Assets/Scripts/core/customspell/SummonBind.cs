using System;
using System.Collections.Generic;

public class SummonBind<TContext> : ISpellBind
    where TContext : SummonContext {
    private readonly ISpellCore<TContext> _core;
    private readonly TContext _context;

    private readonly AIContext _ai;
    private readonly IBrain _brain;
    private readonly IAICommands _commands;
    private readonly IEnumerable<ISensor> _sensors;

    ISpellContext ISpellBind.Context => _context;

    public SummonBind(
        ISpellCore<TContext> core,
        SpellView view,
        TContext context,
        ILocomotion move,
        SpellCaster caster,
        IBrain brain,
        IEnumerable<ISensor> sensors
    ) {
        _core = core;
        _context = context;
        _brain = brain;
        _sensors = sensors;
        _commands = new SummonCommands(move, caster);
        _ai = new AIContext {
            Spell = context.Spell.summon.mainSpell,
            TargetFilter = context.Spell.summon.targetFilter,
            CanTargetAllies = context.Spell.summon.canTargetAllies,
            Caster = caster,
            OwnerId = context.OwnerId,
            Stats = view.Stats.System,
            // Двигаем корень, а не визуал: по сети синхронизируется только он
            Self = view.transform.parent,
            HomePosition = view.transform.parent.position,
            Commands = _commands,
            World = new UnityWorldQuery()
        };
    }

    public void Tick(float deltaTime) {
        using var _ = SpellMetrics.Measure(SpellMetricSection.SummonBindTick);
        _core.Tick(deltaTime);

        try {
            _ai.HomePosition = _context.Caster != null ? _context.Caster.Origin : _ai.Self.position;
        } catch (Exception) {
            _ai.HomePosition = _ai.Self.position;
        }

        using (SpellMetrics.Measure(SpellMetricSection.SummonSensorsTick)) {
            foreach (var sensor in _sensors)
                sensor.Sense(_ai);
        }

        using (SpellMetrics.Measure(SpellMetricSection.SummonBrainTick))
            _brain.Tick(_ai);
        using (SpellMetrics.Measure(SpellMetricSection.SummonCommandsTick))
            _commands.Tick(_ai);
    }
}