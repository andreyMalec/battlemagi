using System.Collections.Generic;
using UnityEngine;

/**
 * Панель управления тестовыми сценариями, есть только на тестовой карте.
 * Insert - открыть/закрыть, Home - повторить последний сценарий, End - сбросить состояние
 */
[RequireComponent(typeof(TestScenarioRunner))]
public class TestScenarioPanel : MonoBehaviour {
    private const float ReferenceHeight = 1080f;
    private static readonly string[] Tabs = { "Сценарии", "Заклинания", "Эффекты" };

    [SerializeField] private KeyCode toggleKey = KeyCode.Insert;
    [SerializeField] private KeyCode repeatKey = KeyCode.Home;
    [SerializeField] private KeyCode resetKey = KeyCode.End;

    public static bool IsOpen { get; private set; }

    /** Клик по панели не должен запускать подготовленное заклинание */
    public static bool IsPointerOver => IsOpen && _panelRect.Contains(GuiMousePosition);

    private static Rect _panelRect = new(20f, 20f, 520f, 1040f);
    private static float Scale => Screen.height / ReferenceHeight;

    private static Vector2 GuiMousePosition =>
        new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / Scale;

    private TestScenarioRunner _runner;
    private int _tab;
    private Vector2 _scroll;
    private int _lastScenario = -1;
    private float _distance = 10f;
    private bool _selfEffect;
    private GUIStyle _wrap;
    private readonly List<SpellDefinition> _spells = new();

    private void Awake() {
        _runner = GetComponent<TestScenarioRunner>();
    }

    private void OnDisable() {
        IsOpen = false;
    }

    private void Update() {
        if (!_runner.IsSpawned) return;

        if (Input.GetKeyDown(toggleKey)) {
            IsOpen = !IsOpen;
            if (IsOpen) CollectSpells();
        }

        if (Input.GetKeyDown(repeatKey) && _lastScenario >= 0)
            _runner.RunScenarioRpc(_lastScenario);
        if (Input.GetKeyDown(resetKey))
            _runner.ResetRpc(_distance);
    }

    private void CollectSpells() {
        _spells.Clear();
        foreach (var item in Ctx.DefaultSpells.list) {
            if (item.spell != null) _spells.Add(item.spell);
        }

        // Заклинания, собранные игроками из рун, зарегистрированы у всех клиентов
        foreach (var player in Ctx.GetPlayersList())
            _spells.AddRange(DefaultSpells.GetRuntimeSpells(player.SteamId));
        _spells.AddRange(DefaultSpells.GetRuntimeSpells(TestScenarioRunner.RuneOwnerId));
    }

    private void OnGUI() {
        if (!_runner.IsSpawned) return;

        GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        _wrap ??= new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true };

        if (!IsOpen) {
            GUI.Label(new Rect(20f, 20f, 700f, 30f),
                $"{toggleKey} - тестовая панель, {repeatKey} - повторить сценарий, {resetKey} - сброс");
            return;
        }

        GUILayout.BeginArea(_panelRect, GUI.skin.box);
        DrawState();
        DrawControls();

        var tab = GUILayout.Toolbar(_tab, Tabs);
        if (tab != _tab) {
            _tab = tab;
            _scroll = Vector2.zero;
        }

        _scroll = GUILayout.BeginScrollView(_scroll);
        switch (_tab) {
            case 0:
                DrawScenarios();
                break;
            case 1:
                DrawSpells();
                break;
            case 2:
                DrawEffects();
                break;
        }

        GUILayout.EndScrollView();
        DrawLog();
        GUILayout.EndArea();
    }

    private void DrawState() {
        GUILayout.Label($"Вы - {(_runner.IsServer ? "A (хост)" : "B")}. Состояние на сервере:");
        GUILayout.BeginHorizontal();
        GUILayout.Label($"A: {_runner.StateA}", _wrap, GUILayout.Width(250f));
        GUILayout.Label($"B: {_runner.StateB}", _wrap, GUILayout.Width(250f));
        GUILayout.EndHorizontal();
        GUILayout.Label($"У вас на экране: {DescribeLocal()}", _wrap);
        if (Ctx.IsTeamMode)
            GUILayout.Label("Командный режим: на союзников действует не все, для проверок выберите «каждый за себя»",
                _wrap);
    }

    /** То, что знает клиент: расхождение со строкой сервера означает ошибку синхронизации */
    private static string DescribeLocal() {
        if (Player.local == null) return "нет игрока";
        var damageable = Player.local.GetComponent<Damageable>();
        var mana = Player.local.GetComponent<SpellCasterPlayer>().Mana;
        var state = Player.local.GetComponent<StateController>();
        return $"HP {damageable.CurrentHealth:0}  броня {damageable.CurrentArmor:0}  " +
               $"мана {mana.Mana:0} (перв. {mana.PrimalMana:0})  " +
               $"холод {state.Chill.Value:0}  тьма {state.Darkness.Value:0}";
    }

    private void DrawControls() {
        var immortal = GUILayout.Toggle(_runner.Immortal.Value, "Бессмертие");
        var infiniteMana = GUILayout.Toggle(_runner.InfiniteMana.Value, "Бесконечная мана");
        var botsPassive = GUILayout.Toggle(_runner.BotsPassive.Value, "Боты стоят на месте");
        if (immortal != _runner.Immortal.Value || infiniteMana != _runner.InfiniteMana.Value ||
            botsPassive != _runner.BotsPassive.Value)
            _runner.SetFlagsRpc(immortal, infiniteMana, botsPassive);

        GUILayout.BeginHorizontal();
        GUILayout.Label($"Дистанция {_distance:0} м", GUILayout.Width(120f));
        _distance = Mathf.Round(GUILayout.HorizontalSlider(_distance, 2f, 50f));
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Сбросить и расставить"))
            _runner.ResetRpc(_distance);
        if (GUILayout.Button("Добавить бота"))
            _runner.AddBotRpc();
        GUILayout.EndHorizontal();
    }

    private void DrawScenarios() {
        if (GUILayout.Button("Запустить все"))
            _runner.RunAllRpc();

        for (var i = 0; i < _runner.Scenarios.Count; i++) {
            var scenario = _runner.Scenarios[i];
            if (GUILayout.Button(scenario.title)) {
                _lastScenario = i;
                _runner.RunScenarioRpc(i);
            }

            GUILayout.Label(DescribeResult(i) + scenario.description, _wrap);
        }
    }

    private string DescribeResult(int index) {
        if (!_runner.Results.TryGetValue(index, out var failures)) return "";
        return failures == 0
            ? "<color=#70ff70>Пройден.</color> "
            : $"<color=#ff7070>Ошибок: {failures}.</color> ";
    }

    private void DrawSpells() {
        foreach (var spell in _spells) {
            if (spell == null) continue;
            GUILayout.BeginHorizontal();
            GUILayout.Label(spell.name, GUILayout.Width(280f));
            if (GUILayout.Button("Кастует A"))
                _runner.CastRpc(spell.name, TestRole.A);
            if (GUILayout.Button("Кастует B"))
                _runner.CastRpc(spell.name, TestRole.B);
            GUILayout.EndHorizontal();
        }
    }

    private void DrawEffects() {
        _selfEffect = GUILayout.Toggle(_selfEffect, "От своего имени (иначе - от второго участника)");
        for (var i = 0; i < _runner.Effects.Count; i++) {
            GUILayout.BeginHorizontal();
            GUILayout.Label(_runner.Effects[i].name, GUILayout.Width(280f));
            if (GUILayout.Button("На A"))
                _runner.ApplyEffectRpc(i, TestRole.A, _selfEffect);
            if (GUILayout.Button("На B"))
                _runner.ApplyEffectRpc(i, TestRole.B, _selfEffect);
            GUILayout.EndHorizontal();
        }
    }

    private void DrawLog() {
        GUILayout.Label("Лог:");
        foreach (var line in _runner.LogLines)
            GUILayout.Label(line, _wrap);
    }
}
