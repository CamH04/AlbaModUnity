using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class StatsMenuUI : MonoBehaviour {
    [Header("Panel")]
    public GameObject statsPanel;

    [Header("Kill Stats")]
    public TextMeshProUGUI totalKillsText;
    public TextMeshProUGUI rocketKillsText;
    public TextMeshProUGUI sniperKillsText;
    public TextMeshProUGUI chainKillsText;

    [Header("Combat Stats")]
    public TextMeshProUGUI damageDealtText;
    public TextMeshProUGUI damageTakenText;
    public TextMeshProUGUI deathsText;

    [Header("Ability Stats")]
    public TextMeshProUGUI stimTimeText;
    public TextMeshProUGUI grappleDistanceText;

    [Header("Profile")]
    public TMP_InputField usernameInput;
    public Button renameButton;
    public TMP_Text usernameStatusText;

    void Start() {
        if (statsPanel != null)
            statsPanel.SetActive(false);

        if (renameButton != null)
            renameButton.onClick.AddListener(OnRenameClicked);

        if (usernameInput != null) {
            usernameInput.characterLimit = PlayerProfile.MaxUsernameLength;
            usernameInput.SetTextWithoutNotify(PlayerProfile.Username);
        }

        if (usernameStatusText != null)
            usernameStatusText.text = "";
    }

    public void OpenStats() {
        if (statsPanel != null)
            statsPanel.SetActive(true);

        RefreshProfile();
        RefreshStats();
    }

    void RefreshProfile() {
        if (usernameInput != null && !usernameInput.isFocused)
            usernameInput.SetTextWithoutNotify(PlayerProfile.Username);
    }

    public void OnRenameClicked() {
        string raw = usernameInput != null ? usernameInput.text : "";

        if (!PlayerProfile.TrySetUsername(raw, out string error)) {
            SetStatus(error);
            return;
        }

        string name = PlayerProfile.Username;
        if (usernameInput != null)
            usernameInput.SetTextWithoutNotify(name);

        var localPlayer = FindLocalPlayerName();
        if (localPlayer != null)
            localPlayer.SetLocalName(name);

        SetStatus($"Username set to {name}");
    }

    PlayerNameSync FindLocalPlayerName() {
        foreach (var player in FindObjectsByType<PlayerNameSync>(FindObjectsSortMode.None))
            if (player.IsOwner) return player;

        return null;
    }

    void SetStatus(string message) {
        if (usernameStatusText != null)
            usernameStatusText.text = message;
    }

    public void CloseStats() {
        if (statsPanel != null)
            statsPanel.SetActive(false);
    }

    void RefreshStats() {
        if (LocalStatsTracker.Instance == null) {
            Debug.LogWarning("StatsMenuUI: LocalStatsTracker not found!");
            return;
        }

        var s = LocalStatsTracker.Instance.GetStats();

        if (totalKillsText != null) totalKillsText.text = s.totalKills.ToString();
        if (rocketKillsText != null) rocketKillsText.text = s.rocketLauncherKills.ToString();
        if (sniperKillsText != null) sniperKillsText.text = s.sniperKills.ToString();
        if (chainKillsText != null) chainKillsText.text = s.chainKills.ToString();

        if (damageDealtText != null) damageDealtText.text = s.totalDamageDealt.ToString("F0");
        if (damageTakenText != null) damageTakenText.text = s.totalDamageTaken.ToString("F0");
        if (deathsText != null) deathsText.text = s.totalDeaths.ToString();

        if (stimTimeText != null)
            stimTimeText.text = FormatTime(s.totalStimTimeSeconds);

        if (grappleDistanceText != null)
            grappleDistanceText.text = $"{s.totalGrappleDistanceMeters:F0}m";
    }

    string FormatTime(float seconds) {
        var t = System.TimeSpan.FromSeconds(seconds);
        return $"{(int)t.TotalHours}h {t.Minutes}m {t.Seconds}s";
    }
}