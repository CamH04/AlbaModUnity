using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>
/// Local player profile data. The username is stored per-machine with PlayerPrefs
/// and is synced to other players through PlayerNameSync while in a match.
///
/// The reserved name "AlbaDev" is bound to this specific machine. Only a machine
/// whose hardware fingerprint produces the expected token hash can use it. The
/// token itself is derived at runtime and never stored in the build, so the
/// compiled constant cannot be reused on another PC.
/// </summary>
public static class PlayerProfile {
    public const string UsernamePrefsKey = "AlbaMod_Username";
    public const int MinUsernameLength = 2;
    public const int MaxUsernameLength = 20;

    /// <summary>Name reserved for the owner's PC.</summary>
    public const string ReservedUsername = "AlbaDev";

    // Normalized key used for reserved-name detection (letters/digits only, lowercase).
    const string ReservedUsernameKey = "albadev";

    // Public salt mixed into the machine fingerprint. It is not a secret.
    const string DeviceBindingSalt = "eca27c59d1e9a8963b550a8e6e5a5929";

    // SHA-256 hash of the authorization token for this PC. Storing a hash of the
    // token (not the token) means the token itself cannot be recovered from the build.
    const string MachineTokenHash = "de5b5fb2fda778501d9c1b2673987982bfd2b20fc4b64a11b96a00735c57c69d";

    static bool _tokenChecked;
    static string _cachedToken;

    public static string Username {
        get {
            string saved = Sanitize(PlayerPrefs.GetString(UsernamePrefsKey, ""));

            // A copied PlayerPrefs file must not be enough to claim the reserved name.
            if (IsReservedName(saved) && !CanUseReservedName)
                return "";

            return saved;
        }
    }

    public static bool HasUsername => !string.IsNullOrEmpty(Username);

    public static bool CanUseReservedName => TryGetAuthorizationToken(out _);

    public static bool TrySetUsername(string raw, out string error) {
        string name = Sanitize(raw);

        if (name.Length < MinUsernameLength) {
            error = $"Username must be at least {MinUsernameLength} characters.";
            return false;
        }

        if (IsReservedName(name)) {
            if (!CanUseReservedName) {
                error = "That username is reserved.";
                return false;
            }

            // Always store the canonical casing.
            name = ReservedUsername;
        }

        PlayerPrefs.SetString(UsernamePrefsKey, name);
        PlayerPrefs.Save();
        error = null;
        return true;
    }

    /// <summary>
    /// True when the name matches the reserved name ignoring case, spaces and
    /// punctuation (so "Alba Dev", "alba_dev" and "ＡｌｂａＤｅｖ" are all caught).
    /// </summary>
    public static bool IsReservedName(string name) {
        if (string.IsNullOrEmpty(name)) return false;
        return NormalizeKey(Sanitize(name)) == ReservedUsernameKey;
    }

    /// <summary>
    /// Trims whitespace, normalizes look-alike Unicode, removes control/format
    /// characters, and caps the length so the value always fits in the networked
    /// FixedString.
    /// </summary>
    public static string Sanitize(string raw) {
        if (string.IsNullOrEmpty(raw)) return "";

        string normalized;
        try {
            normalized = raw.Normalize(NormalizationForm.FormKC);
        } catch {
            normalized = raw;
        }

        var sb = new StringBuilder(MaxUsernameLength);
        foreach (char c in normalized.Trim()) {
            if (char.IsControl(c)) continue;

            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.Format ||
                category == UnicodeCategory.OtherNotAssigned ||
                category == UnicodeCategory.PrivateUse)
                continue;

            sb.Append(c);
            if (sb.Length >= MaxUsernameLength) break;
        }

        return sb.ToString().Trim();
    }

    /// <summary>
    /// Returns the device-bound token when this machine is allowed to use the
    /// reserved name. Used by the local UI and sent to the server for verification.
    /// </summary>
    public static bool TryGetAuthorizationToken(out string token) {
        if (!_tokenChecked) {
            string computed = ComputeMachineToken();
            _cachedToken = !string.IsNullOrEmpty(computed) && IsAuthorizationTokenValid(computed)
                ? computed
                : null;
            _tokenChecked = true;
        }

        token = _cachedToken;
        return !string.IsNullOrEmpty(token);
    }

    /// <summary>
    /// Server-side check. Validates the hash of the token instead of comparing the
    /// token to a value stored in the binary.
    /// </summary>
    public static bool IsAuthorizationTokenValid(string token) {
        if (string.IsNullOrEmpty(token)) return false;

        return FixedTimeEquals(HashToken(token), MachineTokenHash);
    }

    static string NormalizeKey(string name) {
        var sb = new StringBuilder(name.Length);
        foreach (char c in name) {
            if (char.IsLetterOrDigit(c))
                sb.Append(FoldConfusable(char.ToLowerInvariant(c)));
        }

        return sb.ToString();
    }

    /// <summary>
    /// Maps the most common Cyrillic/Greek look-alikes to Latin so visually
    /// identical names cannot impersonate the reserved one.
    /// </summary>
    static char FoldConfusable(char c) {
        switch (c) {
            case 'а': return 'a'; // Cyrillic a
            case 'е': return 'e'; // Cyrillic e
            case 'о': return 'o'; // Cyrillic o
            case 'р': return 'p'; // Cyrillic er
            case 'с': return 'c'; // Cyrillic es
            case 'у': return 'y'; // Cyrillic u
            case 'х': return 'x'; // Cyrillic ha
            case 'і': return 'i'; // Cyrillic i
            case 'ј': return 'j'; // Cyrillic je
            case 'ѕ': return 's'; // Cyrillic dze
            case 'һ': return 'h'; // Cyrillic shha
            case 'ԁ': return 'd'; // Cyrillic komi de
            case 'ӏ': return 'l'; // Cyrillic palochka
            case 'ь': return 'b'; // Cyrillic soft sign
            case '1': return 'l'; // digit one resembles lowercase L
            case 'α': return 'a'; // Greek alpha
            case 'ε': return 'e'; // Greek epsilon
            case 'ο': return 'o'; // Greek omicron
            case 'ρ': return 'p'; // Greek rho
            case 'ι': return 'i'; // Greek iota
            case 'κ': return 'k'; // Greek kappa
            case 'ν': return 'v'; // Greek nu
            case 'υ': return 'y'; // Greek upsilon
            case 'χ': return 'x'; // Greek chi
            default: return c;
        }
    }

    static string ComputeMachineToken() {
        string fingerprint = GetMachineFingerprint();
        if (string.IsNullOrEmpty(fingerprint)) return null;

        return HashString(DeviceBindingSalt + "|" + fingerprint);
    }

    static string GetMachineFingerprint() {
        // Hardware/OS-bound on Windows and stable between editor and player builds.
        string deviceId = SystemInfo.deviceUniqueIdentifier;
        if (string.IsNullOrEmpty(deviceId) || deviceId == SystemInfo.unsupportedIdentifier)
            return null;

        return "device:" + deviceId;
    }

    static string HashToken(string token) {
        return HashString(token.Trim());
    }

    static string HashString(string value) {
        using (var sha = SHA256.Create()) {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    static bool FixedTimeEquals(string a, string b) {
        if (a == null || b == null || a.Length != b.Length) return false;

        int diff = 0;
        for (int i = 0; i < a.Length; i++)
            diff |= a[i] ^ b[i];

        return diff == 0;
    }
}
