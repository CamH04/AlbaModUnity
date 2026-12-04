using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class MapSpawner : NetworkBehaviour {
    public static MapSpawner Instance;

    // Host-authoritative map index. Written by the server, read by clients, so
    // every machine spawns the same map the host picked in the lobby.
    private readonly NetworkVariable<int> _mapIndex = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private GameObject _spawnedMap;
    private int _spawnedIndex = -1;

    public bool HasSpawnedMap => _spawnedMap != null;
    public int CurrentMapIndex => _mapIndex.Value;

    void Awake() {
        Instance = this;
    }

    void Start() {
        // Fallback for playing the Game scene directly (no netcode session).
        // In networked play we wait for OnNetworkSpawn so the host's choice wins.
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            SpawnMap(MapSelection.Instance != null ? MapSelection.Instance.SelectedIndex : 0);
    }

    public override void OnNetworkSpawn() {
        if (IsServer) {
            int index = MapSelection.Instance != null ? MapSelection.Instance.SelectedIndex : 0;
            _mapIndex.Value = index;
            SpawnMap(index);
        }
        else {
            _mapIndex.OnValueChanged += OnMapIndexChanged;
            SpawnMap(_mapIndex.Value);
            StartCoroutine(EnsureSyncedMap());
        }
    }

    public override void OnNetworkDespawn() {
        _mapIndex.OnValueChanged -= OnMapIndexChanged;
    }

    IEnumerator EnsureSyncedMap() {
        // The initial NetworkVariable value can arrive just after OnNetworkSpawn.
        yield return null;
        yield return null;

        if (_mapIndex.Value != _spawnedIndex)
            SpawnMap(_mapIndex.Value);
    }

    void OnMapIndexChanged(int previous, int current) {
        SpawnMap(current);
    }

    public void SpawnSelectedMap() {
        SpawnMap(MapSelection.Instance != null ? MapSelection.Instance.SelectedIndex : 0);
    }

    public void SpawnMap(int index) {
        var map = MapSelection.Instance != null ? MapSelection.Instance.GetMap(index) : null;

        if (map == null || map.mapPrefab == null) {
            Debug.LogWarning($"[AlbaMod] Map index {index} has no prefab; nothing spawned.");
            return;
        }

        if (_spawnedMap != null && _spawnedIndex == index)
            return;

        if (_spawnedMap != null)
            Destroy(_spawnedMap);

        _spawnedIndex = index;
        _spawnedMap = Instantiate(map.mapPrefab, transform.position, transform.rotation, transform);
        Debug.Log($"[AlbaMod] Spawned map: {map.mapName} (index {index})");
    }
}
