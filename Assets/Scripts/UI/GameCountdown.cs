using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Runs a short "get ready" countdown when the match scene starts.
/// Drag an .mp3 (or .wav / .ogg) into the Start Clip field in the Inspector and
/// it plays once when the countdown begins. Players are frozen until it ends.
/// </summary>
[DisallowMultipleComponent]
public class GameCountdown : MonoBehaviour {
    [Header("Countdown")]
    [Tooltip("How many seconds the countdown lasts.")]
    public float countdownSeconds = 5f;

    [Tooltip("Format for the ticking number. {0} is the seconds remaining.")]
    public string countdownFormat = "{0}";

    [Tooltip("Text shown for a moment when the countdown finishes.")]
    public string goText = "GO!";

    [Tooltip("How long the GO! text stays on screen before hiding.")]
    public float goDisplayTime = 0.75f;

    [Header("Audio")]
    [Tooltip("Voice line played once, right when the countdown starts.")]
    public AudioClip startClip;

    [Range(0f, 1f)]
    [Tooltip("Volume of the start clip.")]
    public float startClipVolume = 1f;

    [Tooltip("Extra sound effect played alongside the start clip (e.g. a pickup noise).")]
    public AudioClip startSound;

    [Range(0f, 1f)]
    [Tooltip("Volume of the extra start sound.")]
    public float startSoundVolume = 1f;

    [Header("Players")]
    [Tooltip("Freeze player movement, jumping and abilities until the countdown ends.")]
    public bool freezePlayers = true;

    [Header("UI (optional - auto-filled)")]
    [Tooltip("Object shown during the countdown. Defaults to the countdown text object.")]
    public GameObject countdownRoot;

    [Tooltip("Text used for the countdown. Auto-found in children if left empty.")]
    public TMP_Text countdownText;

    private AudioSource _audio;

    void Awake() {
        if (countdownText == null)
            countdownText = GetComponentInChildren<TMP_Text>(true);

        if (countdownRoot == null && countdownText != null)
            countdownRoot = countdownText.gameObject;

        _audio = GetComponent<AudioSource>();
        if (_audio == null) _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.loop = false;
        _audio.spatialBlend = 0f; // 2D: equally loud on every client's speakers
    }

    void Start() {
        StartCoroutine(RunCountdown());
    }

    IEnumerator RunCountdown() {
        // Keep the timer hidden until the local player actually exists, so the
        // countdown doesn't tick away before players have spawned in.
        if (countdownRoot != null) countdownRoot.SetActive(false);

        PlayerController player = null;
        float waitTimer = 0f;
        const float maxWait = 10f;

        while (player == null && waitTimer < maxWait) {
            player = FindLocalPlayer();
            waitTimer += Time.unscaledDeltaTime;
            yield return null;
        }

        if (countdownRoot != null) countdownRoot.SetActive(true);

        if (_audio != null) {
            if (startClip != null)
                _audio.PlayOneShot(startClip, startClipVolume);

            if (startSound != null)
                _audio.PlayOneShot(startSound, startSoundVolume);
        }

        SetPlayerLocked(player, freezePlayers);

        float remaining = Mathf.Max(0f, countdownSeconds);
        int lastShown = -1;

        while (remaining > 0f) {
            int shown = Mathf.CeilToInt(remaining);
            if (shown != lastShown) {
                lastShown = shown;
                if (countdownText != null)
                    countdownText.text = string.Format(countdownFormat, shown);
            }
            remaining -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (countdownText != null) countdownText.text = goText;
        SetPlayerLocked(player, false);

        if (goDisplayTime > 0f)
            yield return new WaitForSecondsRealtime(goDisplayTime);

        if (countdownRoot != null) countdownRoot.SetActive(false);
    }

    static PlayerController FindLocalPlayer() {
        PlayerController[] players =
            Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);

        foreach (PlayerController player in players) {
            NetworkObject netObj = player.GetComponent<NetworkObject>();

            // No netcode in scene (direct play) or this is our own avatar.
            if (netObj == null || !netObj.IsSpawned || netObj.IsOwner)
                return player;
        }

        return null;
    }

    static void SetPlayerLocked(PlayerController player, bool locked) {
        if (player != null)
            player.InputLocked = locked;
    }
}
