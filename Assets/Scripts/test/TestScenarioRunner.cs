using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/**
 * Запускает тестовые сценарии на карте Scenarios.
 * Состояние меняет только сервер, запускать может любой из игроков.
 */
public class TestScenarioRunner : NetworkBehaviour {
    private const float RespawnTimeout = 10f;
    private const float StatePublishInterval = 0.2f;
    private const int MaxLogLines = 14;
    private const float CastDelay = 0.5f;
    private const string DamageSource = "Test";

    /** Владелец заклинаний, собранных из рун сценариев. Не пересекается со Steam id игроков */
    public const ulong RuneOwnerId = 1;

    public static TestScenarioRunner Instance { get; private set; }

    [SerializeField] private TestScenario[] scenarios;
    [SerializeField] private StatusEffectData[] effects;
    [SerializeField] private NavMeshSurface navMesh;
    [SerializeField] private RuneGlyphList runeGlyphCatalog;
    [SerializeField] private SpellDefinition runeBaseSpellTemplate;

    [Tooltip("Участники ставятся на ось Z этой точки симметрично относительно нее")]
    [SerializeField] private Transform center;

    public readonly NetworkVariable<bool> Immortal = new();
    public readonly NetworkVariable<bool> InfiniteMana = new();
    public readonly NetworkVariable<bool> BotsPassive = new(true);
    private readonly NetworkVariable<FixedString512Bytes> _stateA = new();
    private readonly NetworkVariable<FixedString512Bytes> _stateB = new();

    public IReadOnlyList<TestScenario> Scenarios => scenarios;
    public IReadOnlyList<StatusEffectData> Effects => effects;
    public IReadOnlyList<string> LogLines => _log;

    /** Количество ошибок в последнем запуске сценария по его индексу */
    public IReadOnlyDictionary<int, int> Results => _results;

    public string StateA => _stateA.Value.ToString();
    public string StateB => _stateB.Value.ToString();

    private readonly List<string> _log = new();
    private readonly StringBuilder _stateBuilder = new();
    private readonly Dictionary<int, int> _results = new();

    // Состояние запущенного сценария, только на сервере
    private readonly bool?[] _castStarted = new bool?[2];
    private readonly bool[] _rejectExpected = new bool[2];
    private readonly HashSet<SpellInstance> _nestedBefore = new();
    private readonly HashSet<SpellInstance> _nestedSpawned = new();
    private readonly Dictionary<string, string> _runeErrors = new();
    private bool _scenarioActive;
    private int _failures;
    private (bool immortal, bool infiniteMana, bool botsPassive) _savedFlags;
    private Coroutine _running;
    private float _publishTimer;

    private void Awake() {
        Instance = this;
        // Навмеш нужен ботам, строим при загрузке, чтобы не хранить запеченные данные
        if (navMesh != null)
            navMesh.BuildNavMesh();
        RegisterRunes();
    }

    /** Как и заклинания игроков, руны сценариев собирает у себя каждый участник */
    private void RegisterRunes() {
        DefaultSpells.ClearRuntimeSpells(RuneOwnerId);
        var boardService = new RuneBoardService(runeGlyphCatalog.items);
        var assembler = new RuneSpellAssembler(runeGlyphCatalog.items);
        foreach (var scenario in scenarios) {
            foreach (var draft in scenario.runes) {
                var board = draft.board.Clone();
                board.radius = runeGlyphCatalog.boardRadius;
                boardService.RebuildAutoLinks(board);
                if (assembler.TryAssemble(board, runeBaseSpellTemplate, out var spell, out var error)) {
                    spell.spellName = draft.name;
                    DefaultSpells.RegisterRuntimeSpell(RuneOwnerId, draft.name, spell);
                    continue;
                }

                _runeErrors[draft.name] = error;
                Debug.LogError($"[TestScenario] {scenario.title}: руны {draft.name} не собираются: {error}");
            }
        }
    }

    private static SpellDefinition GetRune(string runeName) {
        return DefaultSpells.GetRuntime(DefaultSpells.BuildRuntimeSpellName(RuneOwnerId, runeName));
    }

    public override void OnDestroy() {
        base.OnDestroy();
        if (Instance == this) Instance = null;
    }

    private void FixedUpdate() {
        if (!IsSpawned) return;

        // Клиент сам списывает ману до ответа сервера, поэтому восстанавливаем ее и у владельца
        if (InfiniteMana.Value && Player.local != null)
            RestoreMana(Player.local.gameObject);

        if (!IsServer) return;

        foreach (var participant in FindParticipants()) {
            EnforceFlags(participant);
        }

        _publishTimer -= Time.fixedDeltaTime;
        if (_publishTimer > 0f) return;
        _publishTimer = StatePublishInterval;
        Publish(_stateA, TestRole.A);
        Publish(_stateB, TestRole.B);
    }

    // region Команды панели

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RunScenarioRpc(int index) {
        if (index < 0 || index >= scenarios.Length) return;
        Restart(RunScenario(index));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RunAllRpc() {
        Restart(RunAll());
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ResetRpc(float distance) {
        Restart(ResetArena(distance));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void CastRpc(string spellName, TestRole role) {
        Cast(role, DefaultSpells.Resolve(spellName), false);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ApplyEffectRpc(int index, TestRole target, bool self) {
        if (index < 0 || index >= effects.Length) return;
        ApplyEffect(target, effects[index], self);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SetFlagsRpc(bool immortal, bool infiniteMana, bool botsPassive) {
        Immortal.Value = immortal;
        InfiniteMana.Value = infiniteMana;
        BotsPassive.Value = botsPassive;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void AddBotRpc() {
        var id = Ctx.BotLifecycle.SpawnNewBot(Random.Range(1, 4));
        Log($"Добавлен бот {id.Value}");
    }

    // endregion

    // region Сценарий

    private void Restart(IEnumerator routine) {
        if (_running != null) StopCoroutine(_running);
        EndScenario();
        _running = StartCoroutine(routine);
    }

    private IEnumerator RunAll() {
        var failed = 0;
        for (var i = 0; i < scenarios.Length; i++) {
            yield return RunScenario(i);
            if (_failures > 0) failed++;
        }

        LogResult(failed == 0, $"ВСЕ СЦЕНАРИИ: пройдено {scenarios.Length - failed} из {scenarios.Length}");
    }

    private IEnumerator RunScenario(int index) {
        var scenario = scenarios[index];
        BeginScenario(scenario);
        Log($"Начало: {scenario.title}");
        yield return ResetArena(scenario.distance);

        if (CheckParticipants()) {
            foreach (var step in scenario.steps) {
                if (step.delay > 0f)
                    yield return new WaitForSeconds(step.delay);
                if (!string.IsNullOrWhiteSpace(step.note))
                    Log(step.note);
                yield return RunStep(step);
            }
        }

        var failures = _failures;
        EndScenario();
        LogResult(failures == 0, failures == 0 ? $"ПРОЙДЕН: {scenario.title}" : $"{scenario.title}, ошибок: {failures}");
        ResultRpc(index, failures);
    }

    private void BeginScenario(TestScenario scenario) {
        _savedFlags = (Immortal.Value, InfiniteMana.Value, BotsPassive.Value);
        _scenarioActive = true;
        _failures = 0;
        // Ручные настройки панели исказили бы результаты проверок
        Immortal.Value = scenario.immortal;
        InfiniteMana.Value = false;
        BotsPassive.Value = true;
    }

    private void EndScenario() {
        if (!_scenarioActive) return;
        _scenarioActive = false;
        // У бессмертного могло остаться 0 HP, без восстановления он погибнет сразу после снятия флага
        foreach (var participant in FindParticipants())
            Restore(participant);
        Immortal.Value = _savedFlags.immortal;
        InfiniteMana.Value = _savedFlags.infiniteMana;
        BotsPassive.Value = _savedFlags.botsPassive;
    }

    private bool CheckParticipants() {
        if (!TryGetAlive(TestRole.A, out var a) || !TryGetAlive(TestRole.B, out var b))
            return false;
        if (Ctx.AreEnemies(IdOf(a), IdOf(b)))
            return true;
        Fail("участники - союзники, выберите режим «каждый за себя»");
        return false;
    }

    private IEnumerator RunStep(TestStep step) {
        var before = new[] { Capture(TestRole.A), Capture(TestRole.B) };
        var role = (int)step.target;
        _castStarted[role] = null;
        _rejectExpected[role] = step.checks.Exists(it => it.kind == TestCheckKind.CastRejected);
        _nestedSpawned.Clear();
        _nestedBefore.Clear();
        CollectNested(_nestedBefore);
        Execute(step);
        yield return Verify(step, before);
    }

    private IEnumerator Verify(TestStep step, Snapshot[] before) {
        var pending = step.checks.FindAll(it =>
            !it.BotOnly || before[(int)it.role].participant?.GetComponent<BotCombatController>() != null);
        var elapsed = 0f;
        while (pending.Count > 0) {
            CollectNested(_nestedSpawned);
            for (var i = pending.Count - 1; i >= 0; i--) {
                var check = pending[i];
                var met = IsMet(check, before[(int)check.role]);
                if (met == check.MustHold) continue;
                pending.RemoveAt(i);
                Report(check, met, before[(int)check.role]);
            }

            if (elapsed >= step.window) break;
            yield return null;
            elapsed += Time.deltaTime;
        }

        // Остались либо не дождавшиеся события, либо выполнявшиеся все окно
        foreach (var check in pending)
            Report(check, check.MustHold, before[(int)check.role]);
    }

    // endregion

    // region Проверки

    private struct Snapshot {
        public GameObject participant;
        public GameObject other;
        public float health;
        public float armor;
        public float mana;
        public float speed;
        public float distance;
    }

    private static Snapshot Capture(TestRole role) {
        var snapshot = new Snapshot();
        if (!TryGetParticipant(role, out snapshot.participant)) return snapshot;
        TryGetParticipant(Other(role), out snapshot.other);

        var damageable = snapshot.participant.GetComponent<Damageable>();
        snapshot.health = damageable.Health.Health;
        snapshot.armor = damageable.Armor.Armor;
        snapshot.mana = snapshot.participant.GetComponent<SpellCasterPlayer>().Mana.Mana;
        snapshot.speed = snapshot.participant.GetComponent<Stats>().GetFinal(StatType.MoveSpeed);
        snapshot.distance = Distance(snapshot);
        return snapshot;
    }

    private static float Distance(Snapshot snapshot) {
        return snapshot.participant == null || snapshot.other == null
            ? 0f
            : Vector3.Distance(snapshot.participant.transform.position, snapshot.other.transform.position);
    }

    private bool IsMet(TestCheck check, Snapshot before) {
        var participant = before.participant;
        // Погибшего участника могли уже удалить перед возрождением
        if (participant == null) return check.kind == TestCheckKind.Dead;

        var damageable = participant.GetComponent<Damageable>();
        var mana = participant.GetComponent<SpellCasterPlayer>().Mana;
        var state = participant.GetComponent<StateController>();
        var statusable = participant.GetComponent<Statusable>();
        var healthDrop = before.health - damageable.Health.Health;

        return check.kind switch {
            TestCheckKind.HealthDropped => healthDrop >= check.value,
            TestCheckKind.HealthDropAtMost => healthDrop <= check.value,
            TestCheckKind.HealthAtLeast =>
                damageable.Health.Health >= damageable.Health.maxHealth * check.value / 100f,
            TestCheckKind.ArmorDropped => before.armor - damageable.Armor.Armor >= check.value,
            TestCheckKind.ManaDropped => before.mana - mana.Mana >= check.value,
            TestCheckKind.ManaKept => before.mana - mana.Mana <= 0.5f,
            TestCheckKind.PrimalManaAtLeast => mana.PrimalMana >= check.value,
            TestCheckKind.HasEffect => statusable.HasEffect(check.effect.effectName),
            TestCheckKind.NoEffect => !statusable.HasEffect(check.effect.effectName),
            TestCheckKind.Frozen => participant.GetComponent<DisablePlayer>().Disabled,
            TestCheckKind.NotFrozen => !participant.GetComponent<DisablePlayer>().Disabled,
            TestCheckKind.Rooted => IsRooted(participant),
            TestCheckKind.NotRooted => !IsRooted(participant),
            TestCheckKind.Slowed =>
                participant.GetComponent<Stats>().GetFinal(StatType.MoveSpeed) < before.speed - 0.01f,
            TestCheckKind.ChillAtLeast => state.Chill.Value >= check.value,
            TestCheckKind.DarknessAtLeast => state.Darkness.Value >= check.value,
            TestCheckKind.DarknessAtMost => state.Darkness.Value <= check.value,
            TestCheckKind.BotSpreadAtLeast =>
                participant.GetComponent<BotCombatController>().AimSpread >= check.value,
            TestCheckKind.BotSpreadAtMost =>
                participant.GetComponent<BotCombatController>().AimSpread <= check.value,
            TestCheckKind.Dead => damageable.IsDead,
            TestCheckKind.Alive => damageable.IsAlive,
            TestCheckKind.MovedCloser => before.distance - Distance(before) >= check.value,
            TestCheckKind.MovedAway => Distance(before) - before.distance >= check.value,
            TestCheckKind.CastRejected => _castStarted[(int)check.role] == false,
            TestCheckKind.EchoLeft =>
                participant.GetComponent<SpellCasterPlayer>().EchoCount == Mathf.RoundToInt(check.value),
            TestCheckKind.SpellSpawned => HasSpell(IdOf(participant), check.spell),
            TestCheckKind.TriggerFired => CountNested(IdOf(participant)) >= Mathf.Max(1f, check.value),
            TestCheckKind.TriggerNotFired => CountNested(IdOf(participant)) == 0,
            TestCheckKind.HasRuneBuffs => HasRuneBuffs(statusable, check.rune),
            TestCheckKind.ArmorAtLeast => damageable.Armor.Armor >= check.value,
            TestCheckKind.SpedUp =>
                participant.GetComponent<Stats>().GetFinal(StatType.MoveSpeed) > before.speed + 0.01f,
            _ => false
        };
    }

    private static bool IsRooted(GameObject participant) {
        var root = participant.GetComponentInChildren<Root>(true);
        return root != null && root.gameObject.activeSelf;
    }

    private static bool HasSpell(ParticipantId id, SpellDefinition spell) {
        return SpellInstance.Active.Exists(it =>
            it != null && it.IsAlive && it.OwnerId == id && it.Bind.Context.Spell == spell);
    }

    private static void CollectNested(HashSet<SpellInstance> result) {
        foreach (var spell in SpellInstance.Active) {
            if (spell != null && spell.Bind != null && spell.Bind.Context.Spawned)
                result.Add(spell);
        }
    }

    private int CountNested(ParticipantId id) {
        var count = 0;
        foreach (var spell in _nestedSpawned) {
            // Уже уничтоженные заклинания тоже считаем, поэтому владельца берем из контекста, а не у объекта
            if (!_nestedBefore.Contains(spell) && spell.Bind.Context.OwnerId == id)
                count++;
        }

        return count;
    }

    private static bool HasRuneBuffs(Statusable statusable, string runeName) {
        var spell = GetRune(runeName);
        return spell != null && spell.effects.TrueForAll(it =>
            it.type == StatusEffectType.Armor || statusable.HasEffect(it.effect.effectName));
    }

    private void Report(TestCheck check, bool met, Snapshot before) {
        var expected = $"{check.role}: {Expectation(check)}";
        if (met) {
            Log($"OK {expected}");
            return;
        }

        var actual = "участника нет";
        if (before.participant != null) {
            var damageable = before.participant.GetComponent<Damageable>();
            var mana = before.participant.GetComponent<SpellCasterPlayer>().Mana;
            var state = before.participant.GetComponent<StateController>();
            var echo = before.participant.GetComponent<SpellCasterPlayer>().EchoCount;
            actual = $"HP {before.health:0} → {damageable.Health.Health:0}, " +
                     $"броня {before.armor:0} → {damageable.Armor.Armor:0}, " +
                     $"мана {before.mana:0} → {mana.Mana:0}, " +
                     $"дистанция {before.distance:0.0} → {Distance(before):0.0}, " +
                     $"холод {state.Chill.Value:0}, тьма {state.Darkness.Value:0}, эхо {echo}";
        }

        Fail($"ожидалось {expected} ({actual})");
    }

    private static string Expectation(TestCheck check) {
        return check.kind switch {
            TestCheckKind.HealthDropped => $"урон не меньше {check.value:0.#}",
            TestCheckKind.HealthDropAtMost => $"урон не больше {check.value:0.#}",
            TestCheckKind.HealthAtLeast => $"HP не меньше {check.value:0}%",
            TestCheckKind.ArmorDropped => $"броня снизилась хотя бы на {check.value:0.#}",
            TestCheckKind.ManaDropped => $"мана потрачена, хотя бы {check.value:0.#}",
            TestCheckKind.ManaKept => "мана не потрачена",
            TestCheckKind.PrimalManaAtLeast => $"первородной маны не меньше {check.value:0.#}",
            TestCheckKind.HasEffect => $"есть эффект {check.effect.effectName}",
            TestCheckKind.NoEffect => $"нет эффекта {check.effect.effectName}",
            TestCheckKind.Frozen => "заморожен",
            TestCheckKind.NotFrozen => "не заморожен",
            TestCheckKind.Rooted => "в корнях",
            TestCheckKind.NotRooted => "не в корнях",
            TestCheckKind.Slowed => "скорость снижена",
            TestCheckKind.ChillAtLeast => $"холод не меньше {check.value:0}",
            TestCheckKind.DarknessAtLeast => $"тьма не меньше {check.value:0}",
            TestCheckKind.DarknessAtMost => $"тьма не больше {check.value:0}",
            TestCheckKind.BotSpreadAtLeast => $"разброс бота не меньше x{check.value:0.#}",
            TestCheckKind.BotSpreadAtMost => $"разброс бота не больше x{check.value:0.#}",
            TestCheckKind.Dead => "мертв",
            TestCheckKind.Alive => "жив",
            TestCheckKind.MovedCloser => $"приблизился хотя бы на {check.value:0.#} м",
            TestCheckKind.MovedAway => $"отдалился хотя бы на {check.value:0.#} м",
            TestCheckKind.CastRejected => "каст отклонен",
            TestCheckKind.EchoLeft => $"зарядов эха {check.value:0}",
            TestCheckKind.SpellSpawned => $"появилось заклинание {check.spell.name}",
            TestCheckKind.TriggerFired => $"сработал триггер, хотя бы {Mathf.Max(1f, check.value):0} раз",
            TestCheckKind.TriggerNotFired => "триггер не сработал",
            TestCheckKind.HasRuneBuffs => $"действуют баффы {check.rune}",
            TestCheckKind.ArmorAtLeast => $"брони не меньше {check.value:0}",
            TestCheckKind.SpedUp => "скорость повышена",
            _ => check.kind.ToString()
        };
    }

    private void Fail(string message) {
        if (_scenarioActive) _failures++;
        LogResult(false, message);
    }

    // endregion

    // region Действия

    private void Execute(TestStep step) {
        var spell = step.spell;
        if (!string.IsNullOrEmpty(step.rune)) {
            spell = GetRune(step.rune);
            if (spell == null) {
                Fail($"руны {step.rune} не собраны: {_runeErrors.GetValueOrDefault(step.rune, "нет в сценарии")}");
                return;
            }
        }

        switch (step.action) {
            case TestAction.Note:
                return;
            case TestAction.Cast:
                Cast(step.target, spell, true);
                return;
            case TestAction.CastAway:
                Cast(step.target, spell, true, true);
                return;
            case TestAction.ApplyEffect:
                ApplyEffect(step.target, step.effect, false);
                return;
            case TestAction.ApplyEffectSelf:
                ApplyEffect(step.target, step.effect, true);
                return;
        }

        if (!TryGetAlive(step.target, out var target)) return;
        var damageable = target.GetComponent<Damageable>();
        var mana = target.GetComponent<SpellCasterPlayer>().Mana;

        switch (step.action) {
            case TestAction.SetHealth:
                damageable.Health.SetHealthServer(damageable.Health.maxHealth * step.value / 100f);
                break;
            case TestAction.SetArmor:
                damageable.Armor.SetArmorServer(damageable.Armor.maxArmor * step.value / 100f);
                break;
            case TestAction.SetMana:
                RestoreMana(target);
                mana.SpendManaServer(mana.MaxMana * (1f - Mathf.Clamp01(step.value / 100f)));
                break;
            case TestAction.SetPrimalMana:
                RestoreMana(target);
                mana.SpendManaServer(mana.MaxMana);
                mana.AddPrimalManaServer(Mathf.Clamp(step.value, 0f, mana.MaxMana));
                break;
            case TestAction.Damage:
                damageable.TakeDamage(DamageSource, OtherId(step.target), step.value);
                break;
            case TestAction.Kill:
                damageable.ForceKillServer(new DeathInfo(IdOf(target), OtherId(step.target), DamageSource));
                break;
            case TestAction.Move:
                target.GetComponent<StateController>()
                    .StartForcedMovement(target.transform.position + target.transform.right * step.value, 1.5f);
                break;
            case TestAction.ClearEffects:
                ClearEffects(target);
                break;
        }
    }

    private IEnumerator ResetArena(float distance) {
        yield return WaitForRespawn();

        CancelCastClientRpc();
        KillSpells();
        foreach (var participant in FindParticipants())
            Restore(participant);

        Place(TestRole.A, -distance * 0.5f, center.rotation);
        Place(TestRole.B, distance * 0.5f, center.rotation * Quaternion.Euler(0f, 180f, 0f));

        // Уничтоженные заклинания могли породить вложенные, а те - наложить эффекты, поэтому чистим второй раз
        yield return new WaitForSeconds(0.4f);
        KillSpells();
        foreach (var participant in FindParticipants())
            Restore(participant);
        yield return new WaitForSeconds(0.1f);
    }

    private IEnumerator WaitForRespawn() {
        var elapsed = 0f;
        while (elapsed < RespawnTimeout && HasDeadParticipant()) {
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Сразу после спавна клиент несколько кадров удерживает игрока в точке спавна
        if (elapsed > 0f)
            yield return new WaitForSeconds(0.5f);
    }

    private bool HasDeadParticipant() {
        foreach (var client in Ctx.NetManager.ConnectedClientsList) {
            var player = client.PlayerObject;
            if (player == null || !player.TryGetComponent<Damageable>(out var damageable) || !damageable.IsAlive)
                return true;
        }

        // Место второго игрока занимает бот, ждем и его
        return Ctx.NetManager.ConnectedClientsList.Count < 2 && FindAnyObjectByType<Bot>() != null &&
               !TryGetParticipant(TestRole.B, out _);
    }

    private static void KillSpells() {
        foreach (var spell in new List<SpellInstance>(SpellInstance.Active)) {
            if (spell == null || !spell.IsAlive || spell.Bind == null) continue;
            var context = spell.Bind.Context;
            context.View.Kill(context);
        }
    }

    private void Restore(GameObject participant) {
        ClearEffects(participant);
        var damageable = participant.GetComponent<Damageable>();
        if (!damageable.IsAlive) return;
        damageable.Health.SetHealthServer(damageable.Health.maxHealth);
        damageable.Armor.SetArmorServer(0f);
        RestoreMana(participant);
        Ctx.Players.ResetScore(ParticipantIdentityCodec.Encode(IdOf(participant)));
    }

    private static void RestoreMana(GameObject participant) {
        var mana = participant.GetComponent<SpellCasterPlayer>().Mana;
        mana.RestoreManaServer(mana.MaxMana);
    }

    private static void ClearEffects(GameObject participant) {
        participant.GetComponent<Statusable>().RemoveAllEffectsExcept(null);
        // Накопление холода и тьмы хранится отдельно от эффектов
        var state = participant.GetComponent<StateController>();
        state.Chill.Value = 0f;
        state.Darkness.Value = 0f;
    }

    private void ApplyEffect(TestRole role, StatusEffectData effect, bool self) {
        if (effect == null) {
            Fail("шаг пропущен, не задан эффект");
            return;
        }

        if (!TryGetAlive(role, out var target)) return;
        var ownerId = self ? IdOf(target) : OtherId(role);
        target.GetComponent<Statusable>().AddEffect(new StatusEffectApplyContext(ownerId), effect);
        Log($"{role} ← {effect.name}");
    }

    private void Cast(TestRole role, SpellDefinition spell, bool aim, bool away = false) {
        if (spell == null) {
            Fail("шаг пропущен, заклинание не найдено");
            return;
        }

        if (!TryGetAlive(role, out var participant)) return;

        GameObject target = null;
        if (aim) TryGetParticipant(Other(role), out target);
        var aimPoint = target != null ? target.GetComponent<CharacterController>().bounds.center : Vector3.zero;
        if (target != null && away) {
            // Поворот на 90 градусов от второго участника
            var from = participant.GetComponent<CharacterController>().bounds.center;
            aimPoint = from + Quaternion.Euler(0f, 90f, 0f) * (aimPoint - from);
        }

        // Боты принадлежат серверу, игрок кастует у себя: так проверяется весь путь клиент → сервер → клиент
        var id = IdOf(participant);
        if (id.IsBot)
            StartCoroutine(CastBot(participant, spell, role, target, aimPoint, away));
        else
            CastClientRpc(spell.name, role, target != null, aimPoint, ToClient(id.Value));
    }

    private IEnumerator CastBot(
        GameObject bot, SpellDefinition spell, TestRole role, GameObject target, Vector3 aimPoint,
        bool away
    ) {
        var caster = bot.GetComponent<SpellCasterPlayer>();
        if (target != null) {
            bot.GetComponent<BotMovement>().SetLookDirection(aimPoint - caster.Origin);
            yield return new WaitForSeconds(CastDelay);
            if (bot == null) yield break;
        }

        CastResultRpc(role, spell.name,
            caster.CastScripted(spell, target != null && !away ? target.GetComponent<SpellCasterPlayer>() : null));
    }

    [ClientRpc]
    private void CastClientRpc(
        string spellName, TestRole role, bool aim, Vector3 aimPoint, ClientRpcParams clientRpcParams = default
    ) {
        StartCoroutine(CastOwner(spellName, role, aim, aimPoint));
    }

    private IEnumerator CastOwner(string spellName, TestRole role, bool aim, Vector3 aimPoint) {
        var spell = DefaultSpells.Resolve(spellName);
        if (Player.local != null && spell != null) {
            if (aim) Player.local.GetComponent<FirstPersonLook>().LookAt(aimPoint);

            var caster = Player.local.GetComponent<SpellCasterPlayer>();
            if (caster.enabled && !caster.Channeling && !caster.Charging)
                caster.SelectSpell(spell);

            // Как и при ручном касте, сначала заклинание готовится: анимация некоторых кастов (Air Bullet)
            // запускается только из позы ожидания. За это же время поворот игрока доходит до сервера,
            // а заклинание появляется именно по нему
            yield return new WaitForSeconds(CastDelay);
        }

        CastResultRpc(role, spellName, Player.local != null && spell != null &&
                                       Player.local.GetComponent<SpellCasterPlayer>().CastScripted(spell));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void CastResultRpc(TestRole role, string spellName, bool started) {
        _castStarted[(int)role] = started;
        if (started)
            Log($"{role} кастует {spellName}");
        else if (_scenarioActive && !_rejectExpected[(int)role])
            Fail($"{role} не смог кастовать {spellName}");
        else
            Log($"{role} не может кастовать {spellName}");
    }

    [ClientRpc]
    private void CancelCastClientRpc() {
        if (Player.local != null)
            Player.local.GetComponent<SpellCasterPlayer>().ForceCancelCast();
    }

    // endregion

    // region Участники

    private static bool TryGetParticipant(TestRole role, out GameObject participant) {
        participant = null;
        var netManager = Ctx.NetManager;

        foreach (var client in netManager.ConnectedClientsList) {
            var isHost = client.ClientId == NetworkManager.ServerClientId;
            if (isHost != (role == TestRole.A)) continue;
            if (client.PlayerObject == null || !client.PlayerObject.TryGetComponent<Player>(out _)) return false;
            participant = client.PlayerObject.gameObject;
            return true;
        }

        if (role == TestRole.A) return false;

        Bot first = null;
        foreach (var bot in FindObjectsByType<Bot>(FindObjectsSortMode.None)) {
            if (bot.TryGetComponent<Damageable>(out var damageable) && damageable.IsDead) continue;
            if (first == null || bot.NetworkObjectId < first.NetworkObjectId)
                first = bot;
        }

        if (first == null) return false;
        participant = first.gameObject;
        return true;
    }

    private bool TryGetAlive(TestRole role, out GameObject participant) {
        if (TryGetParticipant(role, out participant) && participant.GetComponent<Damageable>().IsAlive)
            return true;
        Fail($"участника {role} нет или он мертв");
        return false;
    }

    private static List<GameObject> FindParticipants() {
        var result = new List<GameObject>();
        foreach (var client in Ctx.NetManager.ConnectedClientsList) {
            if (client.PlayerObject != null && client.PlayerObject.TryGetComponent<Player>(out _))
                result.Add(client.PlayerObject.gameObject);
        }

        foreach (var bot in FindObjectsByType<Bot>(FindObjectsSortMode.None)) {
            if (bot.IsSpawned) result.Add(bot.gameObject);
        }

        return result;
    }

    private static ParticipantId IdOf(GameObject participant) {
        return participant.GetComponent<ParticipantIdentity>().Id;
    }

    private static TestRole Other(TestRole role) {
        return role == TestRole.A ? TestRole.B : TestRole.A;
    }

    private static ParticipantId OtherId(TestRole role) {
        return TryGetParticipant(Other(role), out var participant) ? IdOf(participant) : ParticipantId.EnvironmentId;
    }

    private void EnforceFlags(GameObject participant) {
        var damageable = participant.GetComponent<Damageable>();
        if (!damageable.IsAlive) return;

        if (((damageable.State & DamageableState.Immortal) != 0) != Immortal.Value)
            damageable.ToggleImmortal();
        if (InfiniteMana.Value)
            RestoreMana(participant);

        if (!participant.TryGetComponent<BotCombatController>(out var combat)) return;
        // DisablePlayer включает управление обратно после заморозки, поэтому проверяем каждый тик
        var active = !BotsPassive.Value;
        combat.enabled = active;
        var controller = participant.GetComponent<BotMovementController>();
        if (active) {
            if (!participant.GetComponent<DisablePlayer>().Disabled)
                controller.enabled = true;
            return;
        }

        controller.enabled = false;
        var movement = participant.GetComponent<BotMovement>();
        if (movement.HasPath)
            movement.Stop();
    }

    private void Place(TestRole role, float offset, Quaternion rotation) {
        if (!TryGetParticipant(role, out var participant)) return;
        var position = center.position + center.forward * offset;
        var id = IdOf(participant);
        if (id.IsBot)
            PlaceBot(participant, position, rotation);
        else
            PlaceClientRpc(position, rotation, ToClient(id.Value));
    }

    private static void PlaceBot(GameObject bot, Vector3 position, Quaternion rotation) {
        Move(bot, position);
        bot.transform.rotation = rotation;
        var agent = bot.GetComponent<UnityEngine.AI.NavMeshAgent>();
        agent.Warp(position);
        var movement = bot.GetComponent<BotMovement>();
        if (agent.isOnNavMesh)
            movement.Stop();
        movement.SetLookDirection(rotation * Vector3.forward);
    }

    [ClientRpc]
    private void PlaceClientRpc(Vector3 position, Quaternion rotation, ClientRpcParams clientRpcParams = default) {
        if (Player.local == null) return;
        Move(Player.local.gameObject, position);
        Player.local.GetComponent<FirstPersonLook>().ApplyInitialRotation(rotation);
    }

    private static void Move(GameObject participant, Vector3 position) {
        var controller = participant.GetComponent<CharacterController>();
        var wasEnabled = controller.enabled;
        controller.enabled = false;
        participant.transform.position = position;
        controller.enabled = wasEnabled;
    }

    private static ClientRpcParams ToClient(ulong clientId) {
        return new ClientRpcParams {
            Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
        };
    }

    // endregion

    // region Состояние и лог

    private void Publish(NetworkVariable<FixedString512Bytes> variable, TestRole role) {
        var next = new FixedString512Bytes();
        next.CopyFromTruncated(Describe(role));
        if (!variable.Value.Equals(next))
            variable.Value = next;
    }

    /** Состояние участника так, как его видит сервер */
    private string Describe(TestRole role) {
        if (!TryGetParticipant(role, out var participant)) return "нет участника";

        var damageable = participant.GetComponent<Damageable>();
        var mana = participant.GetComponent<SpellCasterPlayer>().Mana;
        var state = participant.GetComponent<StateController>();

        _stateBuilder.Clear();
        _stateBuilder.Append(damageable.IsAlive ? "" : "МЕРТВ ")
            .Append($"HP {damageable.Health.Health:0}/{damageable.Health.maxHealth:0}")
            .Append($"  броня {damageable.Armor.Armor:0}")
            .Append($"  мана {mana.Mana:0} (перв. {mana.PrimalMana:0})")
            .Append($"\nхолод {state.Chill.Value:0}  тьма {state.Darkness.Value:0}");
        foreach (var effect in participant.GetComponent<Statusable>().ActiveEffects)
            _stateBuilder.Append($"\n{effect.data.effectName} {effect._timeRemaining:0.0}");
        return _stateBuilder.ToString();
    }

    private void Log(string message) {
        LogRpc(message, false);
    }

    private void LogResult(bool success, string message) {
        LogRpc(success ? message : $"ОШИБКА: {message}", !success);
    }

    [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Everyone)]
    private void LogRpc(string message, bool error) {
        if (error)
            Debug.LogError($"[TestScenario] {message}");
        else
            Debug.Log($"[TestScenario] {message}");

        var line = $"{Time.timeSinceLevelLoad:0.0} {message}";
        _log.Add(error ? $"<color=#ff7070>{line}</color>" : line);
        if (_log.Count > MaxLogLines)
            _log.RemoveAt(0);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ResultRpc(int index, int failures) {
        _results[index] = failures;
    }

    // endregion
}
