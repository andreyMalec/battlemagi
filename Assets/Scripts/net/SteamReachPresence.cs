using System.Globalization;
using Steamworks;
using UnityEngine;

public class SteamReachPresence : MonoBehaviour {
    private const float RichPresenceRefreshInterval = 5f;
    private float _richPresenceRefreshTimer;
    private string _lastPresenceStatus;
    private string _lastPresenceMode;
    private string _lastPresenceMap;
    private string _lastPresenceClass;
    private string _lastPresenceGroupId;
    private int _lastPresenceGroupSize = -1;

    public static SteamReachPresence Instance { get; private set; }

    private void Awake() {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        DontDestroyOnLoad(gameObject);
    }

    private void Update() {
        _richPresenceRefreshTimer -= Time.unscaledDeltaTime;
        if (_richPresenceRefreshTimer > 0f)
            return;

        _richPresenceRefreshTimer = RichPresenceRefreshInterval;
        UpdateRichPresence();
    }

    private void OnDestroy() {
        ClearRichPresence();
    }

    public void RequestUpdate() {
        UpdateRichPresence(true);
    }

    private void UpdateRichPresence(bool force = false) {
        if (!SteamClient.IsValid)
            return;

        var status = "AtMainMenu";
        var modeName = string.Empty;
        var mapName = string.Empty;
        var className = string.Empty;
        var groupId = string.Empty;
        var groupSize = -1;

        if (Ctx.LobbyState == LobbyManager.PlayerState.InLobby && Ctx.CurrentLobby.HasValue) {
            groupId = Ctx.CurrentLobby.Value.Id.Value.ToString(CultureInfo.InvariantCulture);
            groupSize = Ctx.CurrentLobby.Value.MemberCount;
            status = "InLobby";
        }

        if (Ctx.LobbyState == LobbyManager.PlayerState.InGame && Ctx.CurrentLobby.HasValue) {
            groupId = Ctx.CurrentLobby.Value.Id.Value.ToString(CultureInfo.InvariantCulture);
            groupSize = Ctx.CurrentLobby.Value.MemberCount;
            modeName = GetModeNameForRichPresence();
            mapName = GetMapNameForRichPresence();
            className = GetClassNameForRichPresence();
            status = "InGame";
        }

        if (!force &&
            _lastPresenceStatus == status &&
            _lastPresenceMode == modeName &&
            _lastPresenceMap == mapName &&
            _lastPresenceClass == className &&
            _lastPresenceGroupId == groupId &&
            _lastPresenceGroupSize == groupSize)
            return;

        _lastPresenceStatus = status;
        _lastPresenceMode = modeName;
        _lastPresenceMap = mapName;
        _lastPresenceClass = className;
        _lastPresenceGroupId = groupId;
        _lastPresenceGroupSize = groupSize;

        SteamFriends.SetRichPresence("steam_display", "#Status");
        SteamFriends.SetRichPresence("gamestatus", status);
        SteamFriends.SetRichPresence("mode", modeName);
        SteamFriends.SetRichPresence("map", mapName);
        SteamFriends.SetRichPresence("class", className);
        SteamFriends.SetRichPresence("lobby_members",
            groupSize > 0 ? groupSize.ToString(CultureInfo.InvariantCulture) : string.Empty);
        SteamFriends.SetRichPresence("steam_player_group", groupId);
        SteamFriends.SetRichPresence("steam_player_group_size",
            groupSize > 0 ? groupSize.ToString(CultureInfo.InvariantCulture) : string.Empty);
    }

    private void ClearRichPresence() {
        if (!SteamClient.IsValid)
            return;

        SteamFriends.SetRichPresence("steam_display", string.Empty);
        SteamFriends.SetRichPresence("gamestatus", string.Empty);
        SteamFriends.SetRichPresence("mode", string.Empty);
        SteamFriends.SetRichPresence("map", string.Empty);
        SteamFriends.SetRichPresence("class", string.Empty);
        SteamFriends.SetRichPresence("lobby_members", string.Empty);
        SteamFriends.SetRichPresence("steam_player_group", string.Empty);
        SteamFriends.SetRichPresence("steam_player_group_size", string.Empty);
    }

    private string GetModeNameForRichPresence() {
        if (Ctx.Teams == null)
            return "Unknown";

        if (Ctx.Teams.CurrentMode.Value == TeamManager.TeamMode.FreeForAll)
            return "freeForAll";
        if (Ctx.Teams.CurrentMode.Value == TeamManager.TeamMode.TwoTeams)
            return "teamDeathmatch";
        if (Ctx.Teams.CurrentMode.Value == TeamManager.TeamMode.CaptureTheFlag)
            return "captureTheFlag";
        if (Ctx.Teams.CurrentMode.Value == TeamManager.TeamMode.ChargedShotOnly)
            return"chargedShotOnly";

        return "Unknown";
    }

    private string GetMapNameForRichPresence() {
        if (Ctx.GameProgress == null)
            return "Unknown";

        return Ctx.GameMaps.gameMaps[Ctx.GameProgress.SelectedMap.Value].mapName;
    }

    private string GetClassNameForRichPresence() {
        if (Ctx.NetManager == null || Ctx.Players == null)
            return "Unknown";

        if (!Ctx.Players.TryGetPlayerData(Ctx.NetManager.LocalClientId, out var player))
            return "Unknown";

        var archetype = Ctx.GetArchetype(player.Archetype);
        if (archetype == null || string.IsNullOrWhiteSpace(archetype.archetypeName))
            return "Unknown";

        return archetype.archetypeName;
    }
}