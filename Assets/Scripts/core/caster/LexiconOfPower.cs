using Steamworks;
using Unity.Netcode;
using Voice;

public class LexiconOfPower : NetworkBehaviour {
    private Mouth _mouth;
    private SpellCasterPlayer _caster;
    private SpellRecognizer _recognizer;
    private Player _player;

    private void Awake() {
        _mouth = GetComponent<Mouth>();
        _caster = GetComponent<SpellCasterPlayer>();
        _player = GetComponent<Player>();
    }

    public override void OnNetworkDespawn() {
        if (IsOwner) {
            _mouth.OnMouthClose -= OnMouthClose;
            _mouth.Close();
            Ctx.Players.OnRuneSpellsChanged -= OnRuneSpellsChanged;
        }
        base.OnNetworkDespawn();
    }

    public override void OnNetworkSpawn() {
        base.OnNetworkSpawn();

        if (IsOwner) {
            _mouth.Open();
            Initialize(Ctx.SpeechToText.Language);
            _mouth.OnMouthClose += OnMouthClose;
            Ctx.Players.OnRuneSpellsChanged += OnRuneSpellsChanged;
        }
    }

    /** Новые слова должен узнать и распознаватель. После переподключения набор приходит уже во время матча */
    private void OnRuneSpellsChanged(ulong steamId) {
        if (steamId == SteamClient.SteamId)
            Initialize(Ctx.SpeechToText.Language);
    }

    private void Initialize(Language language) {
        var archetype = Ctx.GetArchetype(_player.ArchetypeId);
        var spells = GameModeRules.IsCustomSpellsOnly()
            ? DefaultSpells.GetRuntimeSpells(SteamClient.SteamId)
            : GameModeRules.FilterSpellsForMode(archetype.spells);
        _caster.UpdateAvailableSpells(spells);
        if (spells.Count == 0) {
            // Набор из рун еще не пришел с сервера
            _recognizer = null;
            return;
        }

        _recognizer = new SpellRecognizer(spells, language);
        _mouth.RestrictWords(_recognizer.SpellWords());
    }

    private void Update() {
        _mouth.CanSpeak(!_caster.CastWaiting && !_caster.Channeling || _caster.Charging);
    }

    private void OnMouthClose(string[] lastWords) {
        if (!GameModeRules.IsChargedShotOnlyMode() && _caster.Mana.PrimalMana > 0) return;
        if (!_caster.CanSelectSpell) return;
        if (_recognizer == null) return;

        var result = _recognizer.Recognize(lastWords);

        if (result.similarity < Ctx.GameConfig.recognitionThreshold)
            return;

        NotifyVoiceRecognizedServerRpc();

        _mouth.ShutUp();
        _caster.SelectSpell(result.spell);
    }

    [ServerRpc]
    private void NotifyVoiceRecognizedServerRpc(ServerRpcParams rpcParams = default) {
        Ctx.PlayerAchievements?.ReportVoiceRecognizedServer(rpcParams.Receive.SenderClientId);
    }
}