using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

/**
 * Набор из рун в матче, где разрешены только они. Меняют его в редакторе рун, а лобби отправляет набор на сервер
 */
public class InLobbyLoadout : MonoBehaviour {
    [SerializeField] private Menu menu;
    [SerializeField] private Button buttonOpenLoadout;
    [SerializeField] private TMP_Text spellLoadoutStatus;

    private readonly RuneSpellLocalStorage _localStorage = new RuneSpellLocalStorage();

    // Почему набор не ушел
    private string _message = string.Empty;
    private bool _submitted;

    /** Без заклинаний в матче делать нечего, поэтому готовность ждет принятого набора */
    public bool AllowsReady => !menu.LoadoutOpen &&
                               (!GameModeRules.IsCustomSpellsOnly() ||
                                _submitted && string.IsNullOrEmpty(_message) && TryGetMe(out var me) && HasSpells(me));

    public static bool HasSpells(PlayerManager.PlayerData player) {
        return !GameModeRules.IsCustomSpellsOnly() ||
               (SpellLoadoutApprovalState)player.SpellLoadoutState == SpellLoadoutApprovalState.Approved;
    }

    private void Awake() {
        buttonOpenLoadout.onClick.AddListener(menu.OpenRuneCraft);
    }

    private void OnEnable() {
        _submitted = false;
    }

    private void FixedUpdate() {
        var customSpells = GameModeRules.IsCustomSpellsOnly();
        buttonOpenLoadout.gameObject.SetActive(customSpells);
        spellLoadoutStatus.gameObject.SetActive(customSpells);

        if (menu.LoadoutOpen) {
            // Набор могли изменить, после возвращения его надо отправить снова
            _submitted = false;
            return;
        }

        if (!customSpells)
            return;

        if (!_submitted && TryGetMe(out _)) {
            _submitted = true;
            Submit();
        }

        UpdateStatus();
    }

    private static bool TryGetMe(out PlayerManager.PlayerData me) {
        me = default;
        return Ctx.Players.IsSpawned && Ctx.NetManager.IsConnectedClient &&
               Ctx.TryGetPlayerData(Ctx.LocalClientId, out me);
    }

    private void Submit() {
        var selected = _localStorage.ListLoadout();
        // Проверяем до отправки и называем сразу все заклинания, которые надо исправить
        var payloads = new FixedString4096Bytes[PlayerManager.MaxRuneSpells];
        var errors = new List<string>();
        for (var i = 0; i < selected.Count; i++) {
            if (!_localStorage.TryLoad(selected[i].FileName, out var draft, out var error) ||
                !RuneSpellCompiler.TryToPayload(draft, out payloads[i], out error)) {
                errors.Add($"{selected[i].DisplayName}: {error}");
            } else if (!Ctx.Players.CheckRuneSpell(draft, out error)) {
                // Ошибка уже начинается с имени заклинания
                errors.Add(error);
            }
        }

        _message = string.Empty;
        if (selected.Count == 0)
            _message = R.Rune("lobby.nothingSelected");
        else if (errors.Count > 0)
            _message = R.Rune("lobby.notSent") + "\n" + string.Join("\n", errors);

        // Если отправлять нечего, прежний набор на сервере тоже не должен остаться
        var count = string.IsNullOrEmpty(_message) ? selected.Count : 0;
        Ctx.Players.RuneSpellsError = string.Empty;
        Ctx.Players.RequestRuneSpellLoadoutServerRpc(payloads[0], payloads[1], payloads[2], count);
    }

    private void UpdateStatus() {
        spellLoadoutStatus.text = string.IsNullOrEmpty(_message) ? GetServerStatus() : _message;
    }

    private static string GetServerStatus() {
        if (!TryGetMe(out var me))
            return R.Rune("lobby.noPlayer");

        switch ((SpellLoadoutApprovalState)me.SpellLoadoutState) {
            case SpellLoadoutApprovalState.Pending:
                return R.Rune("lobby.pending");
            case SpellLoadoutApprovalState.Approved:
                return R.Rune("lobby.approved");
            case SpellLoadoutApprovalState.Rejected:
                return R.Rune("lobby.rejected") + "\n" + Ctx.Players.RuneSpellsError;
            default:
                return R.Rune("lobby.notSubmitted");
        }
    }
}
