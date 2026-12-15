using Unity.Netcode;
using UnityEngine;

public class RocketProjectile : ProjectileBase {
    [Header("Rocket Settings")]
    public float directHitDamage = 75f;
    public float splashDamage = 45f;
    public float splashRadius = 6f;
    public float splashFalloff = 1f; // 1 = linear falloff, 0 = no falloff
    public float knockbackForce = 18f; // add this
    public float selfDamageMultiplier = 0.5f; // 50% self damage like TF2

    [Header("Effects")]
    public GameObject explosionEffectPrefab;

    private bool _hasExploded = false;

    public virtual void Initialise(ulong shooterId) {
        base.Initialise(shooterId); // sets shooterClientId, spawnTime, spawnPosition

        // Apply *10 mode multipliers
        if (GameModeSettings.Instance != null && GameModeSettings.Instance.IsTenXMode.Value) {
            directHitDamage *= 10f;
            splashDamage *= 10f;
            knockbackForce *= 10f;
            speed *= 3f;   // 3x speed so rockets actually reach targets
            splashRadius *= 2f;   // bigger boom radius
        }
    }

    protected override void OnHit(Collider other, Vector3 hitPoint, Vector3 hitNormal) {
        if (_hasExploded) return;

        // Don't direct-hit the shooter until the rocket is armed (travelled
        // past its own body). Same rule as ProjectileBase.OnTriggerEnter —
        // defence in depth for the direct-hit path.
        var hitHealth = other.GetComponentInParent<PlayerHealth>();
        if (hitHealth != null && hitHealth.OwnerClientId == shooterClientId &&
            Vector3.Distance(transform.position, spawnPosition) < armDistance) return;

        Explode(hitPoint, hitNormal, hitHealth);
    }

    void Explode(Vector3 point, Vector3 normal, PlayerHealth directHit) {
        _hasExploded = true;

        bool anyoneHit = false;

        if (directHit != null && !directHit.IsDead) {
            directHit.TakeDamage(directHitDamage, shooterClientId, "Rocket Launcher");
            ApplyKnockback(directHit.gameObject, point, 1f);
            anyoneHit = true;
        }

        var colliders = Physics.OverlapSphere(point, splashRadius, hitMask);
        var alreadyHit = new System.Collections.Generic.HashSet<PlayerHealth>();

        foreach (var col in colliders) {
            var health = col.GetComponentInParent<PlayerHealth>();
            if (health == null || health.IsDead) continue;
            if (directHit != null && health == directHit) continue;
            if (!alreadyHit.Add(health)) continue;

            float dist = Vector3.Distance(point, col.transform.position);
            float falloff = Mathf.Clamp01(1f - dist / splashRadius);

            if (falloff > 0.01f) {
                float dmg = splashDamage * falloff;
                if (health.OwnerClientId == shooterClientId)
                    dmg *= selfDamageMultiplier;
                else
                    anyoneHit = true;

                health.TakeDamage(dmg, shooterClientId, "Rocket Launcher");
                ApplyKnockback(health.gameObject, point, falloff);
            }
        }

        // Play hit sound on shooter's client if anyone else was hit
        if (anyoneHit) {
            PlayHitSoundClientRpc(new ClientRpcParams {
                Send = new ClientRpcSendParams {
                    TargetClientIds = new[] { shooterClientId }
                }
            });
        }

        SpawnExplosionClientRpc(point, normal);
        NetworkObject.Despawn();
    }

    [Header("Hit Sound")]
    public AudioClip hitSound;
    [Range(0f, 1f)] public float hitVolume = 1f;
    private AudioSource _hitAudioSource;

    [ClientRpc]
    void PlayHitSoundClientRpc(ClientRpcParams rpcParams = default) {
        if (hitSound == null) return;

        if (_hitAudioSource == null) {
            _hitAudioSource = GetComponent<AudioSource>();
            if (_hitAudioSource == null)
                _hitAudioSource = gameObject.AddComponent<AudioSource>();
        }

        _hitAudioSource.PlayOneShot(hitSound, hitVolume * GameSettings.GunVolume);
    }

    void ApplyKnockback(GameObject target, Vector3 explosionPoint, float falloff) {
        var motor = target.GetComponent<PlayerMotor>();
        if (motor == null) return;

        // Direction from explosion outward and slightly upward like TF2
        Vector3 dir = (target.transform.position - explosionPoint).normalized;
        dir.y = Mathf.Max(dir.y, 0.4f); // always has upward component
        dir.Normalize();

        Vector3 force = dir * knockbackForce * falloff;

        // Tell the target to apply knockback via ClientRpc
        var health = target.GetComponent<PlayerHealth>();
        if (health != null)
            ApplyKnockbackClientRpc(force, health.OwnerClientId);
    }

    [ClientRpc]
    void ApplyKnockbackClientRpc(Vector3 force, ulong targetClientId) {
        // Only apply on the machine that owns this player
        if (NetworkManager.Singleton.LocalClientId != targetClientId) return;

        // Find our local player
        foreach (var player in FindObjectsOfType<PlayerMotor>()) {
            var netObj = player.GetComponent<NetworkObject>();
            if (netObj != null && netObj.OwnerClientId == targetClientId) {
                // Preserve momentum � add to existing velocity rather than replace it
                Vector3 newVel = player.Velocity + force;
                player.SetVelocity(newVel);
                break;
            }
        }
    }

    [ClientRpc]
    void SpawnExplosionClientRpc(Vector3 position, Vector3 normal) {
        if (explosionEffectPrefab != null) {
            var fx = Instantiate(explosionEffectPrefab, position,
                Quaternion.LookRotation(normal));
            Destroy(fx, 3f);
        }
    }
}