using System;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

public class InLobbyLoadout : MonoBehaviour {
    [Header("State")]
    [SerializeField] private GameObject stateLoadout;

    [SerializeField] private RuneSpellSaveListView listView;
    [SerializeField] private Button buttonOpenLoadout;

    [SerializeField] private TMP_InputField searchInputField;
    [SerializeField] private Button buttonSubmitSpellLoadout;
    [SerializeField] private TMP_Text spellLoadoutStatus;

    private readonly RuneSpellLocalStorage _localStorage = new RuneSpellLocalStorage();
    private const int MaxSelectedSavedSpells = PlayerManager.MaxRuneSpells;

    private State _state;
    // Ответ на действие игрока. Виден, пока игрок не отправит набор или не откроет окно заново
    private string _message = string.Empty;

    private enum State {
        Hidden,
        Loadout,
    }

    private void Awake() {
        RefreshSavedSpells();
        buttonSubmitSpellLoadout.onClick.AddListener(SubmitSpellLoadout);
        buttonOpenLoadout.onClick.AddListener(OpenLoadout);
        searchInputField.onValueChanged.AddListener(_ => RefreshSavedSpells());
    }

    public void RefreshSavedSpells() {
        var saves = _localStorage.List();
        var search = searchInputField.text;
        if (!string.IsNullOrWhiteSpace(search)) {
            var filtered = new List<RuneSpellSaveInfo>();
            for (var i = 0; i < saves.Count; i++) {
                var info = saves[i];
                if (info.DisplayName != null && info.DisplayName.ToLowerInvariant().Contains(search.ToLowerInvariant()))
                    filtered.Add(info);
            }

            saves = filtered;
        }

        listView.Bind(saves, null, HandleSavedSpellLoadoutToggle);
    }

    private void OnEnable() {
        RefreshSavedSpells();
    }

    private void OnBackClick() {
        ToggleMenu();
    }

    private void ToggleMenu() {
        if (_state == State.Loadout) {
            _state = State.Hidden;
            return;
        }

        var active = !stateLoadout.activeSelf;
        stateLoadout.SetActive(active);
    }

    private void Update() {
        if (Input.GetKeyDown(KeyCode.Escape)) {
            _state = State.Hidden;
            stateLoadout.SetActive(false);
        }
    }

    private void FixedUpdate() {
        UpdateSpellLoadoutStatus();
    }

    private void ShowMessage(string text) {
        _message = text;
        spellLoadoutStatus.text = text;
    }

    private void OpenLoadout() {
        _message = string.Empty;
        _state = State.Loadout;
        stateLoadout.SetActive(true);
    }

    private void SubmitSpellLoadout() {
        var saves = _localStorage.List();
        var selected = new List<RuneSpellSaveInfo>(MaxSelectedSavedSpells);
        for (var i = 0; i < saves.Count; i++) {
            if (!saves[i].IsSelectedForLoadout)
                continue;
            selected.Add(saves[i]);
            if (selected.Count == MaxSelectedSavedSpells)
                break;
        }

        if (selected.Count == 0) {
            ShowMessage("Select at least one saved draft");
            return;
        }

        // Проверяем до отправки и называем сразу все заклинания, которые надо исправить
        var payloads = new FixedString4096Bytes[MaxSelectedSavedSpells];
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

        if (errors.Count > 0) {
            ShowMessage("Loadout not sent\n" + string.Join("\n", errors));
            return;
        }

        _message = string.Empty;
        Ctx.Players.RuneSpellsError = string.Empty;
        Ctx.Players.RequestRuneSpellLoadoutServerRpc(payloads[0], payloads[1], payloads[2], selected.Count);
    }

    private void HandleSavedSpellLoadoutToggle(string fileName, bool isSelectedForLoadout) {
        var saves = _localStorage.List();
        if (isSelectedForLoadout) {
            var selectedCount = 0;
            for (var i = 0; i < saves.Count; i++) {
                if (saves[i].IsSelectedForLoadout)
                    selectedCount++;
            }

            var alreadySelected = false;
            for (var i = 0; i < saves.Count; i++) {
                if (saves[i].FileName == fileName) {
                    alreadySelected = saves[i].IsSelectedForLoadout;
                    break;
                }
            }

            if (!alreadySelected && selectedCount >= MaxSelectedSavedSpells) {
                ShowMessage($"Loadout: max {MaxSelectedSavedSpells} saved spells");
                RefreshSavedSpells();
                return;
            }
        }

        if (!_localStorage.SetSelectedForLoadout(fileName, isSelectedForLoadout, out var error)) {
            ShowMessage("Loadout save toggle failed: " + error);
            RefreshSavedSpells();
            return;
        }

        ShowMessage((isSelectedForLoadout ? "Saved spell selected" : "Saved spell unselected") +
                    ". Press Apply to send the loadout");
        RefreshSavedSpells();
    }

    private void UpdateSpellLoadoutStatus() {
        if (!string.IsNullOrEmpty(_message)) {
            spellLoadoutStatus.text = _message;
            return;
        }

        if (!Ctx.TryGetPlayerData(Ctx.LocalClientId, out var data)) {
            spellLoadoutStatus.text = "Loadout: no player";
            return;
        }

        var state = (SpellLoadoutApprovalState)data.SpellLoadoutState;
        switch (state) {
            case SpellLoadoutApprovalState.Pending:
                spellLoadoutStatus.text = "Loadout: pending";
                break;
            case SpellLoadoutApprovalState.Approved:
                spellLoadoutStatus.text = "Loadout: approved";
                break;
            case SpellLoadoutApprovalState.Rejected:
                spellLoadoutStatus.text = "Loadout: rejected\n" + Ctx.Players.RuneSpellsError;
                break;
            default:
                spellLoadoutStatus.text = "Loadout: not submitted";
                break;
        }
    }
}