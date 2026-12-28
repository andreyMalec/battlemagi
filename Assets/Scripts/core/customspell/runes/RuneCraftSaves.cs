using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/**
 * Имя, слова, сохранения и набор в бой. Полем не занимается: о новом черновике сообщает DraftChanged
 */
public class RuneCraftSaves : MonoBehaviour {
    [SerializeField] private RuneCraftEditor editor;
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private TMP_InputField wordsInput;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button saveCopyButton;
    [SerializeField] private Button openListButton;
    [SerializeField] private Button closeListButton;
    [SerializeField] private Button[] newButtons;
    [SerializeField] private RuneSpellSaveListView savesList;
    [SerializeField] private RuneLoadoutView loadout;
    [SerializeField] private RuneConfirmDialog dialog;

    private const string DefaultSpellName = "NewSpell";
    private const string OpenedSaveKey = "DraftSaveFile";

    private readonly RuneSpellLocalStorage _storage = new RuneSpellLocalStorage();
    private string _openedFileName = string.Empty;
    private bool _inBattle;

    public event Action<string> StatusChanged;
    /** Открыт другой черновик */
    public event Action DraftChanged;
    public event Action WordsChanged;

    public bool InputFocused => nameInput.isFocused || wordsInput.isFocused;
    public bool OverlayOpen => dialog.IsOpen || savesList.gameObject.activeSelf;

    public void Init(bool inBattle) {
        _inBattle = inBattle;
        nameInput.onEndEdit.AddListener(HandleNameEdited);
        wordsInput.onEndEdit.AddListener(HandleWordsEdited);
        saveButton.onClick.AddListener(() => Save());
        saveCopyButton.onClick.AddListener(SaveCopy);
        openListButton.onClick.AddListener(OpenList);
        closeListButton.onClick.AddListener(() => savesList.gameObject.SetActive(false));
        foreach (var button in newButtons) {
            button.onClick.AddListener(() => AskAboutUnsaved(MakeNew));
        }

        saveButton.gameObject.SetActive(!inBattle);
        saveCopyButton.gameObject.SetActive(!inBattle);
        RestoreOpenedSave();
        SyncInputs();
        Refresh();
    }

    /** true, если нажатие Esc что-то закрыло */
    public bool CloseOverlay() {
        if (dialog.IsOpen) {
            dialog.Close();
            return true;
        }

        if (savesList.gameObject.activeSelf) {
            savesList.gameObject.SetActive(false);
            return true;
        }

        return false;
    }

    /** Перечитывает сохранения с диска */
    public void Refresh() {
        savesList.Bind(_storage.List(), OpenSaved, SetInLoadout, AskDelete);
        if (_inBattle)
            RefreshBattleLoadout();
        else
            RefreshSavedLoadout();
    }

    /** В бою не до вопросов: если имя занято, остаются оба сохранения, а новое получает свободное имя */
    public bool SaveInBattle(out string error) {
        var spellName = GetDesiredName();
        var sourceFileName = _openedFileName;
        if (_storage.IsNameTaken(spellName, sourceFileName)) {
            spellName = _storage.GetFreeName(spellName);
            sourceFileName = string.Empty;
        }

        return TryWrite(spellName, sourceFileName, false, out error);
    }

    private void RefreshSavedLoadout() {
        var saves = _storage.ListLoadout();
        var entries = saves.Map(info => {
            var error = string.Empty;
            SpellDefinition spell = null;
            var works = _storage.TryLoad(info.FileName, out var draft, out error) &&
                        editor.TryBuildDraft(draft, out spell, out error);
            return new RuneLoadoutEntry {
                title = info.DisplayName,
                details = works ? R.Rune("craft.manaCost", $"{spell.manaCost:0.##}") : R.Rune("craft.loadout.broken"),
                broken = !works,
                current = info.FileName == _openedFileName,
                onOpen = () => OpenSaved(info.FileName),
                onRemove = () => SetInLoadout(info.FileName, false),
            };
        }).ToList();
        var openedIsAdded = saves.Exists(it => it.FileName == _openedFileName);
        loadout.Show(entries, openedIsAdded ? null : AddOpenedToLoadout);
    }

    private void RefreshBattleLoadout() {
        var entries = Ctx.Players.GetApprovedRuntimeSpellsForClient(Ctx.LocalClientId).Map(spell =>
            new RuneLoadoutEntry {
                title = spell.spellName,
                details = R.Rune("craft.manaCost", $"{spell.manaCost:0.##}"),
                current = spell.spellName == editor.Draft.name,
            }).ToList();
        loadout.Show(entries, null);
    }

    private void AddOpenedToLoadout() {
        // В бой идет то, что на диске, поэтому сначала сохраняем
        if (HasUnsavedChanges() || string.IsNullOrEmpty(_openedFileName))
            Save(() => SetInLoadout(_openedFileName, true));
        else
            SetInLoadout(_openedFileName, true);
    }

    private void SetInLoadout(string fileName, bool isSelected) {
        if (_storage.SetSelectedForLoadout(fileName, isSelected, out var error))
            StatusChanged?.Invoke(R.Rune(isSelected ? "status.loadoutAdded" : "status.loadoutRemoved", fileName));
        else
            StatusChanged?.Invoke(error);
        Refresh();
    }

    private void OpenList() {
        Refresh();
        savesList.gameObject.SetActive(true);
    }

    private void OpenSaved(string fileName) {
        AskAboutUnsaved(() => {
            if (!_storage.TryLoad(fileName, out var draft, out var error)) {
                StatusChanged?.Invoke(R.Rune("status.openFailed", error));
                return;
            }

            editor.LoadDraft(draft);
            SetOpened(fileName);
            savesList.gameObject.SetActive(false);
            FinishDraftChange(R.Rune("status.opened", fileName));
        });
    }

    private void MakeNew() {
        editor.LoadDraft(null);
        editor.Draft.name = _storage.GetFreeName(DefaultSpellName);
        SetOpened(string.Empty);
        savesList.gameObject.SetActive(false);
        FinishDraftChange(R.Rune("status.newSpell"));
    }

    private void FinishDraftChange(string status) {
        SyncInputs();
        Refresh();
        DraftChanged?.Invoke();
        StatusChanged?.Invoke(status);
    }

    private void AskDelete(string fileName) {
        dialog.Show(
            R.Rune("dialog.delete.title", fileName),
            R.Rune("dialog.delete.body"),
            (R.Rune("dialog.delete.yes"), () => Delete(fileName)),
            (R.Rune("dialog.cancel"), null)
        );
    }

    private void Delete(string fileName) {
        if (!_storage.Delete(fileName, out var error)) {
            StatusChanged?.Invoke(R.Rune("status.deleteFailed", error));
            return;
        }

        // Заклинание остается на поле, его еще можно сохранить заново
        if (fileName == _openedFileName)
            SetOpened(string.Empty);
        Refresh();
        StatusChanged?.Invoke(R.Rune("status.deleted", fileName));
    }

    /** next выполняется после сохранения или отказа от него, а при отмене не выполняется */
    private void AskAboutUnsaved(Action next) {
        if (!HasUnsavedChanges()) {
            next();
            return;
        }

        dialog.Show(
            R.Rune("dialog.unsaved.title"),
            R.Rune("dialog.unsaved.body", GetDesiredName()),
            (R.Rune("dialog.unsaved.save"), () => Save(next)),
            (R.Rune("dialog.unsaved.discard"), next),
            (R.Rune("dialog.cancel"), null)
        );
    }

    private bool HasUnsavedChanges() {
        if (string.IsNullOrEmpty(_openedFileName))
            return editor.Draft.board.glyphs.Count > 0;
        return !_storage.TryLoad(_openedFileName, out var saved, out _) || !editor.Draft.HasSameContent(saved);
    }

    private void Save(Action onSaved = null) {
        var spellName = GetDesiredName();
        if (!_storage.IsNameTaken(spellName, _openedFileName)) {
            Write(spellName, _openedFileName, false, onSaved);
            return;
        }

        dialog.Show(
            R.Rune("dialog.replace.title", spellName),
            R.Rune("dialog.replace.body"),
            (R.Rune("dialog.replace.yes"), () => Write(spellName, _openedFileName, true, onSaved)),
            (R.Rune("dialog.replace.copy"), () => Write(_storage.GetFreeName(spellName), string.Empty, false, onSaved)),
            (R.Rune("dialog.cancel"), null)
        );
    }

    /** Всегда новое сохранение: открытое остается каким было */
    private void SaveCopy() {
        Write(_storage.GetFreeName(GetDesiredName()), string.Empty, false, null);
    }

    private void Write(string spellName, string sourceFileName, bool replaceExisting, Action onSaved) {
        if (!TryWrite(spellName, sourceFileName, replaceExisting, out var error)) {
            StatusChanged?.Invoke(R.Rune("status.saveFailed", error));
            return;
        }

        StatusChanged?.Invoke(R.Rune("status.saved", _openedFileName));
        onSaved?.Invoke();
    }

    private bool TryWrite(string spellName, string sourceFileName, bool replaceExisting, out string error) {
        if (!_storage.Save(spellName, editor.Draft, sourceFileName, replaceExisting, out var savedName, out error))
            return false;

        SetOpened(savedName);
        editor.Draft.name = savedName;
        SyncInputs();
        Refresh();
        return true;
    }

    private string GetDesiredName() {
        if (!string.IsNullOrWhiteSpace(nameInput.text))
            return nameInput.text.Trim();
        if (!string.IsNullOrWhiteSpace(editor.Draft.name))
            return editor.Draft.name.Trim();
        return DefaultSpellName;
    }

    private void SetOpened(string fileName) {
        _openedFileName = fileName;
        PlayerPrefs.SetString(OpenedSaveKey, fileName);
    }

    /** Черновик переживает перезапуск, поэтому помним и сохранение, из которого он открыт */
    private void RestoreOpenedSave() {
        var fileName = PlayerPrefs.GetString(OpenedSaveKey, string.Empty);
        // Черновик пишется раз в несколько секунд и мог отстать от открытого сохранения
        if (!string.IsNullOrEmpty(fileName) && fileName == editor.Draft.name)
            _openedFileName = fileName;
        else if (string.IsNullOrWhiteSpace(editor.Draft.name))
            editor.Draft.name = _storage.GetFreeName(DefaultSpellName);
    }

    private void HandleNameEdited(string value) {
        if (string.IsNullOrWhiteSpace(value)) {
            // Без имени нельзя, возвращаем прежнее
            SyncInputs();
            return;
        }

        editor.Draft.name = value.Trim();
    }

    private void HandleWordsEdited(string value) {
        editor.Draft.words = value.Trim();
        WordsChanged?.Invoke();
    }

    private void SyncInputs() {
        if (string.IsNullOrWhiteSpace(editor.Draft.name))
            editor.Draft.name = DefaultSpellName;
        nameInput.text = editor.Draft.name;
        wordsInput.text = editor.Draft.words;
    }
}
