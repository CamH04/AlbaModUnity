using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;

public class KillFeedUI : MonoBehaviour {
    public static KillFeedUI Instance;

    [Header("References")]
    public Transform entryContainer;
    public GameObject entryPrefab;

    [Header("Settings")]
    public int maxEntries = 5;
    public float entryLifetime = 5f;
    public float fadeTime = 0.5f;

    [Header("Terminal Style")]
    [Tooltip("Printed before every feed line, like a shell prompt.")]
    public string prompt = "> ";

    [Tooltip("Reveal each line character by character like terminal output.")]
    public bool typewriterEffect = true;

    [Tooltip("Typing speed in characters per second.")]
    public float charactersPerSecond = 90f;

    [Tooltip("Character drawn after the text while a line is being typed.")]
    public string cursor = "_";

    [Tooltip("Seconds between cursor blinks while typing.")]
    public float cursorBlinkInterval = 0.4f;

    [Header("Colors")]
    public Color localPlayerColor = new Color(0.3f, 0.8f, 1f);    // blue for you
    public Color enemyColor = new Color(1f, 0.3f, 0.3f);          // red for enemies
    public Color defaultColor = Color.white;
    public Color weaponColor = new Color(0.9f, 0.75f, 0.2f);      // gold for weapons
    public Color joinColor = new Color(0.35f, 0.9f, 0.45f);       // green for "joined"
    public Color leaveColor = new Color(1f, 0.55f, 0.35f);        // orange for "left"

    private Queue<GameObject> _activeEntries = new Queue<GameObject>();

    void Awake() {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public void AddEntry(KillFeedEntry entry) {
        if (entryPrefab == null || entryContainer == null) return;

        // Remove oldest if at max
        if (_activeEntries.Count >= maxEntries) {
            var oldest = _activeEntries.Dequeue();
            if (oldest != null) Destroy(oldest);
        }

        var entryObj = Instantiate(entryPrefab, entryContainer);
        _activeEntries.Enqueue(entryObj);

        // Get UI references from the prefab
        var killer = entryObj.transform.Find("KillerName")?.GetComponent<TextMeshProUGUI>();
        var weapon = entryObj.transform.Find("WeaponName")?.GetComponent<TextMeshProUGUI>();
        var victim = entryObj.transform.Find("VictimName")?.GetComponent<TextMeshProUGUI>();

        ulong localId = NetworkManager.Singleton != null
            ? NetworkManager.Singleton.LocalClientId
            : ulong.MaxValue;

        string killerText;
        string weaponText;
        string victimText;
        Color killerColor;
        Color weaponTextColor;
        Color victimColor;

        if (entry.isSystemMessage) {
            // "Name joined" / "Name left": name in the killer slot, verb in the
            // weapon slot, victim slot left empty.
            killerText = prompt + entry.killerName;
            weaponText = entry.weaponName;
            victimText = string.Empty;

            killerColor = entry.killerClientId == localId ? localPlayerColor : defaultColor;
            weaponTextColor = entry.isJoin ? joinColor : leaveColor;
            victimColor = defaultColor;
        }
        else {
            killerText = prompt + entry.killerName;
            weaponText = "[" + entry.weaponName + "]";
            victimText = entry.victimName;

            killerColor = entry.killerClientId == localId ? localPlayerColor : enemyColor;
            weaponTextColor = weaponColor;
            victimColor = entry.victimClientId == localId ? localPlayerColor : enemyColor;
        }

        if (killer != null) killer.color = killerColor;
        if (weapon != null) weapon.color = weaponTextColor;
        if (victim != null) victim.color = victimColor;

        if (typewriterEffect && charactersPerSecond > 0f)
            StartCoroutine(TypeThenFade(entryObj, killer, killerText, weapon, weaponText,
                victim, victimText));
        else {
            if (killer != null) killer.text = killerText;
            if (weapon != null) weapon.text = weaponText;
            if (victim != null) victim.text = victimText;

            StartCoroutine(FadeAndRemove(entryObj, entryLifetime, fadeTime));
        }
    }

    IEnumerator TypeThenFade(GameObject entryObj,
        TextMeshProUGUI killer, string killerText,
        TextMeshProUGUI weapon, string weaponText,
        TextMeshProUGUI victim, string victimText) {

        // Start from an empty line so the prompt itself types in.
        if (killer != null) killer.text = string.Empty;
        if (weapon != null) weapon.text = string.Empty;
        if (victim != null) victim.text = string.Empty;

        float secondsPerChar = 1f / Mathf.Max(1f, charactersPerSecond);
        float charTimer = secondsPerChar;
        float blinkTimer = 0f;
        bool cursorVisible = true;

        int killerShown = 0;
        int weaponShown = 0;
        int victimShown = 0;

        while (killerShown < killerText.Length
            || weaponShown < weaponText.Length
            || victimShown < victimText.Length) {

            if (entryObj == null) yield break;

            charTimer += Time.deltaTime;
            while (charTimer >= secondsPerChar) {
                charTimer -= secondsPerChar;

                if (killerShown < killerText.Length) killerShown++;
                else if (weaponShown < weaponText.Length) weaponShown++;
                else if (victimShown < victimText.Length) victimShown++;
                else break;
            }

            blinkTimer += Time.deltaTime;
            if (cursorBlinkInterval > 0f && blinkTimer >= cursorBlinkInterval) {
                blinkTimer -= cursorBlinkInterval;
                cursorVisible = !cursorVisible;
            }

            // The cursor trails whichever part is currently being typed.
            bool typingKiller = killerShown < killerText.Length;
            bool typingWeapon = !typingKiller && weaponShown < weaponText.Length;
            bool typingVictim = !typingKiller && !typingWeapon && victimShown < victimText.Length;

            SetTypedText(killer, killerText, killerShown, cursorVisible && typingKiller);
            SetTypedText(weapon, weaponText, weaponShown, cursorVisible && typingWeapon);
            SetTypedText(victim, victimText, victimShown, cursorVisible && typingVictim);

            yield return null;
        }

        // Finish cleanly with no leftover cursor.
        if (killer != null) killer.text = killerText;
        if (weapon != null) weapon.text = weaponText;
        if (victim != null) victim.text = victimText;

        yield return StartCoroutine(FadeAndRemove(entryObj, entryLifetime, fadeTime));
    }

    void SetTypedText(TMP_Text label, string full, int shown, bool showCursor) {
        if (label == null) return;

        shown = Mathf.Clamp(shown, 0, full.Length);
        string text = full.Substring(0, shown);

        if (showCursor)
            text += cursor;

        label.text = text;
    }

    IEnumerator FadeAndRemove(GameObject entryObj, float lifetime, float fadeTime) {
        yield return new WaitForSeconds(lifetime);

        if (entryObj == null) yield break;

        // Fade out all text and images
        var texts = entryObj.GetComponentsInChildren<TextMeshProUGUI>();
        var images = entryObj.GetComponentsInChildren<Image>();

        float elapsed = 0f;
        while (elapsed < fadeTime) {
            elapsed += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(elapsed / fadeTime);

            foreach (var t in texts) {
                var c = t.color;
                t.color = new Color(c.r, c.g, c.b, alpha);
            }
            foreach (var img in images) {
                var c = img.color;
                img.color = new Color(c.r, c.g, c.b, alpha);
            }

            yield return null;
        }

        if (_activeEntries.Count > 0 && _activeEntries.Peek() == entryObj)
            _activeEntries.Dequeue();

        Destroy(entryObj);
    }
}
