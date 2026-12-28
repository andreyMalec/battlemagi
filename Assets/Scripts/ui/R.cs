using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

public static class R {
    private static StringTable _spells;
    private static StringTable _archetypes;
    private static StringTable _runes;

    public static string String(string key) {
        return LocalizationSettings.StringDatabase.GetLocalizedString(key);
    }

    public static string String(string key, params string[] args) {
        var str = LocalizationSettings.StringDatabase.GetLocalizedString(key);
        for (var i = 0; i < args.Length; i++) {
            str = str.Replace($"%s{i + 1}", args[i]);
        }

        return str;
    }

    public static void OnLanguageChanged() {
        _spells = null;
        _archetypes = null;
        _runes = null;
    }

    public static string Spell(string key) {
        if (_spells == null) {
            _spells = LocalizationSettings.StringDatabase.GetTable("Spells");
        }

        return _spells[key].GetLocalizedString();
    }

    public static string Spell(string key, params string[] args) {
        var str = Spell(key);
        for (var i = 0; i < args.Length; i++) {
            str = str.Replace($"%s{i + 1}", args[i]);
        }

        return str;
    }

    public static string Archetype(string key) {
        if (_archetypes == null) {
            _archetypes = LocalizationSettings.StringDatabase.GetTable("Archetypes");
        }

        return _archetypes [key].GetLocalizedString();
    }

    /** Строка из таблицы Runes. Если ее там нет, видно сам ключ */
    public static string Rune(string key, params string[] args) {
        if (!TryRune(key, out var str))
            return key;

        for (var i = 0; i < args.Length; i++) {
            str = str.Replace($"%s{i + 1}", args[i]);
        }

        return str;
    }

    /** false, если строки нет или она пустая: описания рун добавляются постепенно */
    public static bool TryRune(string key, out string value) {
        if (_runes == null) {
            _runes = LocalizationSettings.StringDatabase.GetTable("Runes");
        }

        value = _runes == null ? null : _runes.GetEntry(key)?.LocalizedValue;
        return !string.IsNullOrEmpty(value);
    }
}