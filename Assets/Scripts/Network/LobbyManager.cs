using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;
#if UNITY_EDITOR
using ParrelSync;
#endif

public class LobbyManager : MonoBehaviour {
    public static LobbyManager Instance;

    private Lobby _currentLobby;
    private float _heartbeatTimer;
    private float _pollTimer;
    private bool _heartbeatInFlight;
    private bool _pollInFlight;
    private Task _initTask;
    private const float HeartbeatInterval = 15f;
    private const float PollInterval = 1.5f;

    public Lobby CurrentLobby => _currentLobby;
    public bool IsInitialized { get; private set; }
    public bool IsHost => _currentLobby != null &&
                                  _currentLobby.HostId == AuthenticationService.Instance.PlayerId;

    void Awake() {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // Safe to call more than once; callers can await it before using the lobby service.
    public Task Init() {
        if (_initTask == null || _initTask.IsFaulted)
            _initTask = InitInternal();
        return _initTask;
    }

    async Task InitInternal() {
        await UnityServices.InitializeAsync();

        string profile = "Host";
#if UNITY_EDITOR
        if (ClonesManager.IsClone())
            profile = "Client";
#else
        // Lets two copies of the same build run on one PC (host + client):
        //   AlbaMod.exe -profile Client
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) {
            if (args[i] == "-profile") {
                profile = args[i + 1];
                break;
            }
        }
#endif

        if (!AuthenticationService.Instance.IsSignedIn) {
            AuthenticationService.Instance.SwitchProfile(profile);
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        IsInitialized = true;
        Debug.Log($"Signed in as {AuthenticationService.Instance.PlayerId} (profile: {profile})");
    }

    public async Task<string> CreateLobby(string lobbyName, string password = null) {
        try {
            await Init();

            string relayCode = await RelayManager.Instance.CreateRelay();
            if (string.IsNullOrEmpty(relayCode)) {
                Debug.LogError("Lobby creation aborted: relay allocation failed.");
                return null;
            }

            var options = new CreateLobbyOptions {
                IsPrivate = false,
                Data = new Dictionary<string, DataObject>
                {
                    { "RelayCode", new DataObject(DataObject.VisibilityOptions.Public, relayCode) }
                }
            };

            if (!string.IsNullOrWhiteSpace(password)) {
                password = password.Trim();
                if (password.Length < 8 || password.Length > 64) {
                    Debug.LogError("Lobby creation failed: password must be 8-64 characters.");
                    return null;
                }
                options.Password = password;
            }

            _currentLobby = await LobbyService.Instance.CreateLobbyAsync(lobbyName, 2, options);
            Debug.Log($"Lobby created: {_currentLobby.Id} (password protected: {!string.IsNullOrWhiteSpace(password)})");
            return _currentLobby.Id;
        }
        catch (LobbyServiceException e) {
            Debug.LogError($"Lobby creation failed: {e}");
            return null;
        }
    }

    public async Task<bool> JoinLobbyById(string lobbyId, string password = null) {
        try {
            await Init();

            if (!string.IsNullOrEmpty(password)) {
                var joinOptions = new JoinLobbyByIdOptions { Password = password };
                _currentLobby = await LobbyService.Instance.JoinLobbyByIdAsync(lobbyId, joinOptions);
            } else {
                _currentLobby = await LobbyService.Instance.JoinLobbyByIdAsync(lobbyId);
            }

            if (_currentLobby.Data == null
                || !_currentLobby.Data.TryGetValue("RelayCode", out DataObject relayData)
                || string.IsNullOrEmpty(relayData.Value)) {
                Debug.LogError("Lobby join aborted: lobby has no relay code.");
                return false;
            }

            bool relayJoined = await RelayManager.Instance.JoinRelay(relayData.Value);
            if (!relayJoined) {
                Debug.LogError("Lobby join aborted: could not join relay.");
                return false;
            }

            Debug.Log($"Joined lobby: {lobbyId}");
            return true;
        }
        catch (LobbyServiceException e) {
            Debug.LogError($"Lobby join failed: {e}");
            return false;
        }
    }

    public async Task<List<Lobby>> FetchLobbies() {
        try {
            await Init();
            var options = new QueryLobbiesOptions { Count = 10 };
            QueryResponse response = await LobbyService.Instance.QueryLobbiesAsync(options);
            return response.Results;
        }
        catch (LobbyServiceException e) {
            Debug.LogError($"Lobby fetch failed: {e}");
            return new List<Lobby>();
        }
    }

    public async Task LeaveLobby() {
        if (_currentLobby == null) return;

        string lobbyId = _currentLobby.Id;
        _currentLobby = null;

        try {
            await LobbyService.Instance.RemovePlayerAsync(
                lobbyId,
                AuthenticationService.Instance.PlayerId
            );
        }
        catch (LobbyServiceException e) {
            Debug.LogWarning($"Leave lobby failed: {e.Message}");
        }
    }

    void Update() {
        HandleHeartbeat();
        HandlePoll();
    }

    // Host must ping lobby every 15s or it expires. Use unscaled time so a paused
    // game (or an alt-tabbed host) keeps the lobby alive.
    async void HandleHeartbeat() {
        if (_currentLobby == null || !IsHost || _heartbeatInFlight) return;
        _heartbeatTimer += Time.unscaledDeltaTime;
        if (_heartbeatTimer < HeartbeatInterval) return;

        _heartbeatTimer = 0f;
        _heartbeatInFlight = true;
        try {
            await LobbyService.Instance.SendHeartbeatPingAsync(_currentLobby.Id);
        }
        catch (LobbyServiceException e) {
            Debug.LogWarning($"Lobby heartbeat failed: {e.Message}");
        }
        finally {
            _heartbeatInFlight = false;
        }
    }

    // Poll for lobby updates (client waiting for host)
    async void HandlePoll() {
        if (_currentLobby == null || _pollInFlight) return;
        _pollTimer += Time.unscaledDeltaTime;
        if (_pollTimer < PollInterval) return;

        _pollTimer = 0f;
        _pollInFlight = true;
        try {
            _currentLobby = await LobbyService.Instance.GetLobbyAsync(_currentLobby.Id);
        }
        catch (LobbyServiceException e) {
            Debug.LogWarning($"Lobby poll failed: {e.Message}");
        }
        finally {
            _pollInFlight = false;
        }
    }
}