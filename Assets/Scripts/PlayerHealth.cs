using Unity.Netcode;
using UnityEngine;
using System.Collections;

public class PlayerHealth : NetworkBehaviour {
    [Header("Settings")]
    public float maxHealth = 100f;
    public float respawnDelay = 5f;

    [Header("Audio")]
    [Tooltip("Clip played for this player when they respawn.")]
    public AudioClip respawnClip;

    [Range(0f, 1f)]
    [Tooltip("Volume of the respawn clip.")]
    public float respawnClipVolume = 1f;

    private AudioSource _audioSource;

    private ulong _lastDamageSourceClientId;
    private string _lastDamageWeaponName = "Unknown";

    private NetworkVariable<float> _health = new NetworkVariable<float>(
        100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private bool _isDead = false;
    public event System.Action<float, float> OnHealthChanged;
    public event System.Action OnDied;
    public event System.Action OnRespawned;

    public float Health => _health.Value;
    public float MaxHealth => maxHealth;
    public bool IsDead => _isDead;

    public override void OnNetworkSpawn() {
        _health.OnValueChanged += HandleHealthChanged;

        // Trigger UI update on spawn so health bar initialises correctly
        if (IsOwner)
            OnHealthChanged?.Invoke(_health.Value, maxHealth);
    }

    public override void OnNetworkDespawn() {
        _health.OnValueChanged -= HandleHealthChanged;
    }

    void HandleHealthChanged(float previous, float current) {
        OnHealthChanged?.Invoke(current, maxHealth);

        if (current <= 0f && !_isDead)
            HandleDeath();
    }

    // Called on the server only � e.g. from a bullet hit
    public void TakeDamage(float amount, ulong attackerClientId = 0,
    string weaponName = "Unknown") {
        if (!IsServer) return;
        if (_isDead) return;

        _lastDamageSourceClientId = attackerClientId;
        _lastDamageWeaponName = weaponName;

        float before = _health.Value;
        float after = Mathf.Max(0f, before - amount);
        float applied = before - after;
        _health.Value = after;

        // Report actual health removed so stats match what the victim saw.
        if (applied > 0f)
            ReportDamageClientRpc(applied, attackerClientId, OwnerClientId);
    }

    [ClientRpc]
    void ReportDamageClientRpc(float amount, ulong attackerClientId, ulong victimClientId) {
        if (LocalStatsTracker.Instance == null) return;

        ulong localId = NetworkManager.Singleton != null
            ? NetworkManager.Singleton.LocalClientId
            : ulong.MaxValue;

        if (victimClientId == localId)
            LocalStatsTracker.Instance.RegisterDamageTaken(amount);

        if (attackerClientId == localId && attackerClientId != victimClientId)
            LocalStatsTracker.Instance.RegisterDamageDealt(amount);
    }

    // Called on the server only
    public void Heal(float amount) {
        if (!IsServer) return;
        _health.Value = Mathf.Min(maxHealth, _health.Value + amount);
    }

    void HandleDeath() {
        _isDead = true;
        OnDied?.Invoke();

        if (IsOwner)
            LocalStatsTracker.Instance?.RegisterDeath();

        // Report to kill feed
        if (IsServer && KillFeedManager.Instance != null)
            KillFeedManager.Instance.ReportKill(
                _lastDamageSourceClientId,
                OwnerClientId,
                _lastDamageWeaponName);

        if (IsOwner) {
            var pc = GetComponent<PlayerController>();
            if (pc != null) pc.enabled = false;
            var motor = GetComponent<PlayerMotor>();
            if (motor != null) motor.enabled = false;
        }

        if (IsServer)
            StartCoroutine(RespawnAfterDelay());
    }

    IEnumerator RespawnAfterDelay() {
        yield return new WaitForSeconds(respawnDelay);

        // Reset health on server (NetworkVariable syncs to all clients)
        _health.Value = maxHealth;

        // Teleport to a spawn point on server
        var spawnPoints = GameObject.FindGameObjectsWithTag("SpawnPoint");
        if (spawnPoints.Length > 0) {
            var point = spawnPoints[Random.Range(0, spawnPoints.Length)];
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.position = point.transform.position;
            if (cc != null) cc.enabled = true;
        }

        RespawnClientRpc(transform.position);
    }

    [ClientRpc]
    void RespawnClientRpc(Vector3 spawnPosition) {
        _isDead = false;

        var cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        transform.position = spawnPosition;
        if (cc != null) cc.enabled = true;

        PlayRespawnClip();

        if (IsOwner) {
            var pc = GetComponent<PlayerController>();
            if (pc != null) pc.enabled = true;
            var motor = GetComponent<PlayerMotor>();
            if (motor != null) motor.enabled = true;
            motor?.SetVelocity(Vector3.zero);

            // Re-lock cursor
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        OnRespawned?.Invoke();
    }

    void PlayRespawnClip() {
        if (respawnClip == null) return;

        if (_audioSource == null) {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();

            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 1f; // 3D: comes from the player's position
        }

        _audioSource.PlayOneShot(respawnClip, respawnClipVolume);
    }

    // Server resets health and teleports player to a spawn point
    [ServerRpc(RequireOwnership = false)]
    public void ResetHealthServerRpc() {
        _health.Value = maxHealth;
    }

    [ServerRpc(RequireOwnership = false)]
    public void KillBindServerRpc(ServerRpcParams rpcParams = default) {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (_isDead) return;
        if (KillFeedManager.Instance != null)
            KillFeedManager.Instance.ReportKill(OwnerClientId, OwnerClientId, "Killbind");

        _health.Value = 0f;
    }
}