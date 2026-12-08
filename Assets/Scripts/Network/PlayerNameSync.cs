using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Replicates the local player's chosen username to the server and every client.
/// KillFeedManager and other systems read names through PlayerNameSync.GetName().
///
/// Names are server-authoritative: the owner only requests a name and the server
/// decides whether to apply it. The reserved name "AlbaDev" is rejected unless the
/// request carries a valid device-bound authorization token.
/// </summary>
public class PlayerNameSync : NetworkBehaviour {
    /// <summary>
    /// Fires whenever a connected player's display name is registered or changed.
    /// Used by KillFeedManager to announce joins with the right name.
    /// </summary>
    public static event System.Action<ulong, string> NameRegistered;

    private static readonly Dictionary<ulong, string> Names = new Dictionary<ulong, string>();

    private readonly NetworkVariable<FixedString64Bytes> _displayName =
        new NetworkVariable<FixedString64Bytes>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

    public string DisplayName => _displayName.Value.ToString();

    public override void OnNetworkSpawn() {
        _displayName.OnValueChanged += HandleNameChanged;

        if (IsOwner) {
            string saved = PlayerProfile.Username;
            RequestNameServerRpc(saved, BuildAuthorizationToken(saved));
        }

        UpdateRegistry();
    }

    public override void OnNetworkDespawn() {
        _displayName.OnValueChanged -= HandleNameChanged;
        Names.Remove(OwnerClientId);
        base.OnNetworkDespawn();
    }

    /// <summary>Called by the username UI after a successful local rename.</summary>
    public void SetLocalName(string name) {
        if (!IsSpawned || !IsOwner) return;

        name = PlayerProfile.Sanitize(name);
        if (string.IsNullOrEmpty(name)) return;

        RequestNameServerRpc(name, BuildAuthorizationToken(name));
    }

    [ServerRpc]
    void RequestNameServerRpc(FixedString64Bytes requestedName, FixedString128Bytes authorizationToken) {
        string name = PlayerProfile.Sanitize(requestedName.ToString());

        if (string.IsNullOrEmpty(name)) {
            ApplyDefaultIfUnset();
            return;
        }

        if (PlayerProfile.IsReservedName(name)) {
            if (!PlayerProfile.IsAuthorizationTokenValid(authorizationToken.ToString())) {
                // Do not let a modified client claim the reserved name.
                ApplyDefaultIfUnset();
                return;
            }

            name = PlayerProfile.ReservedUsername;
        }

        _displayName.Value = name;
        UpdateRegistry();
    }

    void ApplyDefaultIfUnset() {
        if (string.IsNullOrEmpty(DisplayName))
            _displayName.Value = DefaultName(OwnerClientId);
    }

    void HandleNameChanged(FixedString64Bytes previous, FixedString64Bytes current) {
        UpdateRegistry();
    }

    void UpdateRegistry() {
        if (!IsSpawned) return;
        string name = string.IsNullOrEmpty(DisplayName)
            ? DefaultName(OwnerClientId)
            : DisplayName;

        Names[OwnerClientId] = name;
        NameRegistered?.Invoke(OwnerClientId, name);
    }

    static FixedString128Bytes BuildAuthorizationToken(string name) {
        // The token is only sent when it is actually needed, so normal renames do
        // not expose it on the wire.
        if (!PlayerProfile.IsReservedName(name)) return default;

        return PlayerProfile.TryGetAuthorizationToken(out string token)
            ? new FixedString128Bytes(token)
            : default;
    }

    public static string GetName(ulong clientId) {
        if (Names.TryGetValue(clientId, out string name) && !string.IsNullOrEmpty(name))
            return name;

        return DefaultName(clientId);
    }

    static string DefaultName(ulong clientId) {
        return clientId == 0 ? "Host" : $"Player {clientId}";
    }
}
