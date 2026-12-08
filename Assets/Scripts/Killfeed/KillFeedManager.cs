using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class KillFeedManager : NetworkBehaviour {
    public static KillFeedManager Instance;

    [Header("Presence Messages")]
    [Tooltip("Text shown after a player's name when they join mid-game.")]
    public string joinVerb = "joined";

    [Tooltip("Text shown after a player's name when they leave the game.")]
    public string leaveVerb = "left";

    [Tooltip("Delay after learning a joining player's name before announcing it. " +
             "Gives their killfeed time to finish loading the game scene.")]
    public float joinAnnounceDelay = 0.5f;

    [Tooltip("How long to wait for a joining player's name before falling back " +
             "to their default name.")]
    public float nameWaitTimeout = 5f;

    // Server-side cache so we still know a player's name at the moment they
    // disconnect (their PlayerNameSync may already have despawned by then).
    private readonly Dictionary<ulong, string> _knownNames = new Dictionary<ulong, string>();

    void Awake() {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public override void OnNetworkSpawn() {
        if (!IsServer) return;

        NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
        PlayerNameSync.NameRegistered += HandleNameRegistered;

        // Cache names of everyone already in the match (e.g. the host).
        foreach (var pair in NetworkManager.Singleton.ConnectedClients) {
            NetworkObject playerObject = pair.Value.PlayerObject;
            PlayerNameSync nameSync = playerObject != null
                ? playerObject.GetComponent<PlayerNameSync>()
                : null;

            if (nameSync != null && !string.IsNullOrEmpty(nameSync.DisplayName))
                _knownNames[pair.Key] = nameSync.DisplayName;
        }
    }

    public override void OnNetworkDespawn() {
        if (NetworkManager.Singleton != null) {
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        PlayerNameSync.NameRegistered -= HandleNameRegistered;
        base.OnNetworkDespawn();
    }

    void HandleNameRegistered(ulong clientId, string playerName) {
        if (!IsServer) return;
        _knownNames[clientId] = playerName;
    }

    // The server stays listening when a single client leaves, but NetworkManager
    // still fires disconnect callbacks while shutting down (host closing the
    // game). Sending an RPC at that point only spams errors, so gate on this.
    static bool CanBroadcast => NetworkManager.Singleton != null
        && NetworkManager.Singleton.IsListening
        && !NetworkManager.Singleton.ShutdownInProgress;

    void HandleClientConnected(ulong clientId) {
        if (!IsServer || !CanBroadcast) return;
        StartCoroutine(AnnounceJoin(clientId));
    }

    IEnumerator AnnounceJoin(ulong clientId) {
        string playerName = null;
        float waited = 0f;

        // Wait until the player has spawned and picked a username so the feed
        // shows their real name instead of a placeholder.
        while (waited < nameWaitTimeout) {
            if (_knownNames.TryGetValue(clientId, out playerName)
                && !IsDefaultName(playerName, clientId))
                break;

            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        if (string.IsNullOrEmpty(playerName))
            playerName = PlayerNameSync.GetName(clientId);

        if (joinAnnounceDelay > 0f)
            yield return new WaitForSecondsRealtime(joinAnnounceDelay);

        // They may have left again while we were waiting, or the whole session
        // may be shutting down. Check before caching so a departed player's
        // name doesn't linger in the cache.
        if (!IsSpawned || !CanBroadcast
            || !NetworkManager.Singleton.ConnectedClients.ContainsKey(clientId))
            yield break;

        _knownNames[clientId] = playerName;

        BroadcastPresenceClientRpc(playerName, joinVerb, clientId, true);
    }

    void HandleClientDisconnected(ulong clientId) {
        // Don't announce departures when the server itself is going down; the
        // match is ending and the killfeed is about to unload anyway.
        if (!IsServer || !IsSpawned || !CanBroadcast) return;

        string playerName = _knownNames.TryGetValue(clientId, out string known)
            ? known
            : PlayerNameSync.GetName(clientId);

        _knownNames.Remove(clientId);

        BroadcastPresenceClientRpc(playerName, leaveVerb, clientId, false);
    }

    static bool IsDefaultName(string playerName, ulong clientId) {
        string expected = clientId == NetworkManager.ServerClientId
            ? "Host"
            : $"Player {clientId}";

        return playerName == expected;
    }

    // Called by PlayerHealth when a player dies
    public void ReportKill(ulong killerClientId, ulong victimClientId, string weaponName) {
        if (!IsServer) return;

        string killerName = GetPlayerName(killerClientId);
        string victimName = GetPlayerName(victimClientId);

        BroadcastKillClientRpc(killerName, victimName, weaponName,
            killerClientId, victimClientId);
    }

    string GetPlayerName(ulong clientId) {
        return PlayerNameSync.GetName(clientId);
    }

    [ClientRpc]
    void BroadcastKillClientRpc(string killerName, string victimName,
    string weaponName, ulong killerClientId, ulong victimClientId) {
        KillFeedUI.Instance?.AddEntry(new KillFeedEntry {
            killerName = killerName,
            victimName = victimName,
            weaponName = weaponName,
            killerClientId = killerClientId,
            victimClientId = victimClientId
        });
        ulong localId = NetworkManager.Singleton != null
            ? NetworkManager.Singleton.LocalClientId
            : ulong.MaxValue;

        if (killerClientId == localId && killerClientId != victimClientId)
        {
            LocalStatsTracker.Instance?.RegisterKill(weaponName);
        }
    }

    [ClientRpc]
    void BroadcastPresenceClientRpc(string playerName, string verb,
    ulong subjectClientId, bool isJoin) {
        KillFeedUI.Instance?.AddEntry(new KillFeedEntry {
            killerName = playerName,
            victimName = string.Empty,
            weaponName = verb,
            killerClientId = subjectClientId,
            isSystemMessage = true,
            isJoin = isJoin
        });
    }
}
