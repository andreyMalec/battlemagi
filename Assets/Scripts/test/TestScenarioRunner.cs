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
    private const int MaxLogLines = 12;
    private const string DamageSource = "Test";

    public static TestScenarioRunner Instance { get; private set; }

    [SerializeField] private TestScenario[] scenarios;
    [SerializeField] private StatusEffectData[] effects;
    [SerializeField] private NavMeshSurface navMesh;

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
    public string StateA => _stateA.Value.ToString();
    public string StateB => _stateB.Value.ToString();

    private readonly List<string> _log = new();
    private readonly StringBuilder _stateBuilder = new();
    private Coroutine _running;
    private float _publishTimer;

    private void Awake() {
        Instance = this;
        // Навмеш нужен ботам, строим при загрузке, чтобы не хранить запеченные данные
        if (navMesh != null)
            navMesh.BuildNavMesh();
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
        Restart(RunScenario(scenarios[index]));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ResetRpc(float distance) {
        Restart(ResetArena(distance));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void CastRpc(string spellName, TestRole role) {
        Cast(role, DefaultSpells.Resolve(spellName));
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
        _running = StartCoroutine(routine);
    }

    private IEnumerator RunScenario(TestScenario scenario) {
        yield return ResetArena(scenario.distance);
        Log($"▶ {scenario.title}");

        foreach (var step in scenario.steps) {
            if (step.delay > 0f)
                yield return new WaitForSeconds(step.delay);
            Execute(step);
            if (!string.IsNullOrWhiteSpace(step.note))
                Log(step.note);
        }

        Log($"■ {scenario.title}");
    }

    private void Execute(TestStep step) {
        switch (step.action) {
            case TestAction.Note:
                return;
            case TestAction.Cast:
                Cast(step.target, step.spell);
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
            Log("Шаг пропущен: не задан эффект");
            return;
        }

        if (!TryGetAlive(role, out var target)) return;
        var ownerId = self ? IdOf(target) : OtherId(role);
        target.GetComponent<Statusable>().AddEffect(new StatusEffectApplyContext(ownerId), effect);
        Log($"{role} ← {effect.name}");
    }

    private void Cast(TestRole role, SpellDefinition spell) {
        if (spell == null) {
            Log("Шаг пропущен: заклинание не найдено");
            return;
        }

        if (!TryGetAlive(role, out var participant)) return;

        // Боты принадлежат серверу, игрок кастует у себя: так проверяется весь путь клиент → сервер → клиент
        var id = IdOf(participant);
        if (id.IsBot)
            CastLocal(participant, spell, role);
        else
            CastClientRpc(spell.name, role, ToClient(id.Value));
    }

    private void CastLocal(GameObject participant, SpellDefinition spell, TestRole role) {
        var started = participant.GetComponent<SpellCasterPlayer>().CastScripted(spell);
        LogRpc(started ? $"{role} кастует {spell.name}" : $"{role} не может кастовать {spell.name}");
    }

    [ClientRpc]
    private void CastClientRpc(string spellName, TestRole role, ClientRpcParams clientRpcParams = default) {
        var spell = DefaultSpells.Resolve(spellName);
        if (Player.local == null || spell == null) {
            LogRpc($"{role} не может кастовать {spellName}: нет игрока или заклинания на клиенте");
            return;
        }

        CastLocal(Player.local.gameObject, spell, role);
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
        Log($"Шаг пропущен: участника {role} нет или он мертв");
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

    private static ParticipantId OtherId(TestRole role) {
        var other = role == TestRole.A ? TestRole.B : TestRole.A;
        return TryGetParticipant(other, out var participant) ? IdOf(participant) : ParticipantId.EnvironmentId;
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
        LogRpc(message);
    }

    [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Everyone)]
    private void LogRpc(string message) {
        Debug.Log($"[TestScenario] {message}");
        _log.Add($"{Time.timeSinceLevelLoad:0.0} {message}");
        if (_log.Count > MaxLogLines)
            _log.RemoveAt(0);
    }

    // endregion
}
