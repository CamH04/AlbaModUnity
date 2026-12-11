using System.Collections.Generic;
using Unity.Services.Lobbies.Models;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

public class LobbyUI : MonoBehaviour {
    [Header("Game Mode")]
    public UnityEngine.UI.Toggle tenXToggle;
    public TMPro.TextMeshProUGUI tenXLabel;

    [Header("Panels")]
    public GameObject mainPanel;
    public GameObject lobbyPanel;

    [Header("Main Panel")]
    public TMP_InputField lobbyNameInput;
    public TMP_InputField hostPasswordInput;
    public TMP_InputField lobbyIdInput;
    public Button hostButton;
    public Button joinButton;
    public Button refreshButton;
    public Transform lobbyListContainer;
    public GameObject lobbyListItemPrefab;
    public TMP_Text statusText;

    [Header("Lobby Panel")]
    public TMP_Text lobbyIdText;
    public TMP_Text playerCountText;
    public Button startButton;
    public Button leaveButton;

    [Header("Join Password Prompt (optional, auto-built if missing)")]
    public GameObject passwordPromptPanel;
    public TMP_InputField joinPasswordInput;
    public Button passwordJoinButton;
    public Button passwordCancelButton;
    public TMP_Text passwordPromptLabel;

    private string _pendingJoinLobbyId;
    private string _pendingJoinLobbyName;

    void Start() {
        hostButton.onClick.AddListener(OnHost);
        joinButton.onClick.AddListener(OnJoin);
        refreshButton.onClick.AddListener(OnRefresh);
        leaveButton.onClick.AddListener(OnLeave);
        startButton.onClick.AddListener(OnStart);

        bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        if (tenXToggle != null) tenXToggle.gameObject.SetActive(isHost);
        if (tenXLabel != null) tenXLabel.gameObject.SetActive(isHost);
        if (tenXToggle != null)
            tenXToggle.onValueChanged.AddListener(OnTenXToggled);

        EnsureHostPasswordInput();
        EnsurePasswordPromptUI();
        ShowMain();
    }
    
    void OnTenXToggled(bool value) {
        if (!NetworkManager.Singleton.IsHost) return;
        if (GameModeSettings.Instance != null)
            GameModeSettings.Instance.SetTenXMode(value);
        Debug.Log($"*10 mode: {value}");
    }

    async void OnHost() {
        string name = string.IsNullOrEmpty(lobbyNameInput.text)
            ? "My Lobby" : lobbyNameInput.text;
        string password = hostPasswordInput != null ? hostPasswordInput.text : "";

        if (!string.IsNullOrWhiteSpace(password)) {
            password = password.Trim();
            if (password.Length < 8 || password.Length > 64) {
                SetStatus("Password must be 8-64 characters.");
                return;
            }
        } else {
            password = null;
        }

        SetStatus("");
        if (hostButton != null) hostButton.interactable = false;
        bool started = await NetworkBootstrapper.Instance.StartHost(name, password);
        if (hostButton != null) hostButton.interactable = true;

        if (started) ShowLobby();
        else SetStatus("Failed to host lobby.");
    }

    async void OnJoin() {
        string lobbyId = lobbyIdInput.text == null ? "" : lobbyIdInput.text.Trim();
        if (string.IsNullOrEmpty(lobbyId)) return;

        // If this lobby was selected from the list and requires a password, prompt for it.
        if (!string.IsNullOrEmpty(_pendingJoinLobbyId) && _pendingJoinLobbyId == lobbyId) {
            ShowPasswordPrompt(_pendingJoinLobbyId, _pendingJoinLobbyName ?? "Lobby");
            return;
        }

        SetStatus("");
        if (joinButton != null) joinButton.interactable = false;
        bool started = await NetworkBootstrapper.Instance.StartClient(lobbyId);
        if (joinButton != null) joinButton.interactable = true;

        if (started) ShowLobby();
        else SetStatus("Failed to join lobby. If it's password protected, select it from the list.");
    }

    async void OnRefresh() {
        SetStatus("");
        _pendingJoinLobbyId = null;
        _pendingJoinLobbyName = null;
        List<Lobby> lobbies = await LobbyManager.Instance.FetchLobbies();

        foreach (Transform child in lobbyListContainer)
            Destroy(child.gameObject);

        foreach (Lobby lobby in lobbies) {
            var item = Instantiate(lobbyListItemPrefab, lobbyListContainer);
            var label = item.GetComponentInChildren<TMP_Text>();
            var btn = item.GetComponentInChildren<Button>();

            bool hasPassword = lobby.HasPassword;
            label.text = $"{lobby.Name} ({lobby.Players.Count}/{lobby.MaxPlayers})";

            var lockIcon = EnsureLockIcon(item);
            if (lockIcon != null) lockIcon.SetActive(hasPassword);

            string id = lobby.Id;
            string lobbyName = lobby.Name;
            btn.onClick.AddListener(() => {
                lobbyIdInput.text = id;
                if (hasPassword) {
                    ShowPasswordPrompt(id, lobbyName);
                } else {
                    _pendingJoinLobbyId = null;
                    _pendingJoinLobbyName = null;
                    HidePasswordPrompt();
                    SetStatus($"Selected: {lobbyName}");
                }
            });
        }
    }

    void OnLeave() {
        NetworkBootstrapper.Instance.Disconnect();
        ShowMain();
    }

    void OnStart() {
        NetworkBootstrapper.Instance.LoadGameScene();
    }

    async void OnPasswordJoin() {
        if (string.IsNullOrEmpty(_pendingJoinLobbyId)) return;

        string password = joinPasswordInput != null ? (joinPasswordInput.text ?? "").Trim() : "";
        if (string.IsNullOrEmpty(password)) {
            if (passwordPromptLabel != null) passwordPromptLabel.text = "Enter password.";
            return;
        }

        SetStatus("");
        if (passwordJoinButton != null) passwordJoinButton.interactable = false;
        if (joinButton != null) joinButton.interactable = false;

        bool started = await NetworkBootstrapper.Instance.StartClient(_pendingJoinLobbyId, password);

        if (passwordJoinButton != null) passwordJoinButton.interactable = true;
        if (joinButton != null) joinButton.interactable = true;

        if (started) {
            HidePasswordPrompt();
            ShowLobby();
        } else {
            if (passwordPromptLabel != null) passwordPromptLabel.text = "Wrong password or failed to join.";
            SetStatus("Failed to join lobby (check password).");
        }
    }

    void ShowPasswordPrompt(string lobbyId, string lobbyName) {
        _pendingJoinLobbyId = lobbyId;
        _pendingJoinLobbyName = lobbyName;
        EnsurePasswordPromptUI();

        if (passwordPromptLabel != null)
            passwordPromptLabel.text = $"Password for \"{lobbyName}\":";
        if (joinPasswordInput != null) {
            joinPasswordInput.text = "";
            joinPasswordInput.ActivateInputField();
            joinPasswordInput.Select();
        }

        if (passwordPromptPanel != null) {
            passwordPromptPanel.SetActive(true);
            passwordPromptPanel.transform.SetAsLastSibling();
        }
    }

    void HidePasswordPrompt() {
        _pendingJoinLobbyId = null;
        _pendingJoinLobbyName = null;
        if (passwordPromptPanel != null) passwordPromptPanel.SetActive(false);
        if (joinPasswordInput != null) joinPasswordInput.text = "";
    }

    void EnsureHostPasswordInput() {
        if (hostPasswordInput != null) return;
        if (lobbyNameInput == null) return;

        var parent = lobbyNameInput.transform.parent;
        if (parent == null) return;

        var go = Instantiate(lobbyNameInput.gameObject, parent);
        go.name = "HostPasswordInput";
        go.transform.SetSiblingIndex(lobbyNameInput.transform.GetSiblingIndex() + 1);

        // Position it slightly below the lobby name input.
        var rt = go.GetComponent<RectTransform>();
        if (rt != null) rt.anchoredPosition = rt.anchoredPosition + new Vector2(0f, -40f);

        hostPasswordInput = go.GetComponent<TMP_InputField>();
        if (hostPasswordInput != null) {
            hostPasswordInput.text = "";
            hostPasswordInput.contentType = TMP_InputField.ContentType.Standard;
            hostPasswordInput.characterLimit = 64;

            // Update placeholder text if present.
            var placeholder = hostPasswordInput.placeholder as TMP_Text;
            if (placeholder != null) placeholder.text = "Password (optional, 8+ chars)...";
        }
    }

    void EnsurePasswordPromptUI() {
        if (passwordPromptPanel != null) {
            // Wire existing references if provided in scene.
            if (passwordJoinButton != null) {
                passwordJoinButton.onClick.RemoveListener(OnPasswordJoin);
                passwordJoinButton.onClick.AddListener(OnPasswordJoin);
            }
            if (passwordCancelButton != null) {
                passwordCancelButton.onClick.RemoveListener(HidePasswordPrompt);
                passwordCancelButton.onClick.AddListener(HidePasswordPrompt);
            }
            passwordPromptPanel.SetActive(false);
            return;
        }

        // Build a minimal runtime prompt so the feature works without manual scene wiring.
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;

        var font = lobbyIdText != null ? lobbyIdText.font : TMP_Settings.defaultFontAsset;

        passwordPromptPanel = new GameObject("PasswordPromptPanel",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        passwordPromptPanel.transform.SetParent(canvas.transform, false);

        var panelRect = passwordPromptPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        passwordPromptPanel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        var box = new GameObject("Box", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        box.transform.SetParent(passwordPromptPanel.transform, false);
        var boxRect = box.GetComponent<RectTransform>();
        boxRect.anchorMin = new Vector2(0.5f, 0.5f);
        boxRect.anchorMax = new Vector2(0.5f, 0.5f);
        boxRect.pivot = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(460f, 220f);
        boxRect.anchoredPosition = Vector2.zero;
        box.GetComponent<Image>().color = new Color(0.12f, 0.1f, 0.2f, 0.98f);

        passwordPromptLabel = CreateTMP(box.transform, "Label", "Enter lobby password:", font, 24, TextAlignmentOptions.Center);
        var labelRect = passwordPromptLabel.rectTransform;
        labelRect.anchorMin = new Vector2(0.5f, 0.5f);
        labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.sizeDelta = new Vector2(420f, 40f);
        labelRect.anchoredPosition = new Vector2(0f, 60f);

        joinPasswordInput = CreateInput(box.transform, "PasswordInput", font);
        var inputRect = joinPasswordInput.GetComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0.5f, 0.5f);
        inputRect.anchorMax = new Vector2(0.5f, 0.5f);
        inputRect.sizeDelta = new Vector2(360f, 42f);
        inputRect.anchoredPosition = new Vector2(0f, 10f);
        joinPasswordInput.contentType = TMP_InputField.ContentType.Password;
        joinPasswordInput.onSubmit.AddListener(_ => OnPasswordJoin());

        passwordJoinButton = CreateButton(box.transform, "JoinButton", "Join", font, new Vector2(-80f, -60f));
        passwordJoinButton.onClick.AddListener(OnPasswordJoin);

        passwordCancelButton = CreateButton(box.transform, "CancelButton", "Cancel", font, new Vector2(80f, -60f));
        passwordCancelButton.onClick.AddListener(HidePasswordPrompt);

        passwordPromptPanel.SetActive(false);
    }

    GameObject EnsureLockIcon(GameObject item) {
        var existing = item.transform.Find("LockIcon");
        if (existing != null) return existing.gameObject;

        // Create a small lock indicator on the right side of the lobby item.
        var go = new GameObject("LockIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(item.transform, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(34f, 0f);
        rect.anchoredPosition = new Vector2(-6f, 0f);

        var tmp = go.GetComponent<TextMeshProUGUI>();
        var label = item.GetComponentInChildren<TMP_Text>();
        if (label != null && label.font != null) tmp.font = label.font;
        tmp.text = "\uD83D\uDD12"; // lock emoji
        tmp.fontSize = 20;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;

        // Give the main label some right padding so it doesn't overlap the lock.
        if (label != null) {
            label.margin = new Vector4(label.margin.x, label.margin.y, 34f, label.margin.w);
        }

        go.SetActive(false);
        return go;
    }

    TMP_Text CreateTMP(Transform parent, string name, string text, TMP_FontAsset font, float size, TextAlignmentOptions align) {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
    }

    TMP_InputField CreateInput(Transform parent, string name, TMP_FontAsset font) {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_InputField));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);

        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(go.transform, false);
        var vpRect = viewport.GetComponent<RectTransform>();
        vpRect.anchorMin = Vector2.zero; vpRect.anchorMax = Vector2.one;
        vpRect.offsetMin = new Vector2(10, 6); vpRect.offsetMax = new Vector2(-10, -6);

        var textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGO.transform.SetParent(viewport.transform, false);
        var textRect = textGO.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero; textRect.offsetMax = Vector2.zero;
        var text = textGO.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = 22; text.color = Color.white;
        text.alignment = TextAlignmentOptions.Left;

        var placeholderGO = new GameObject("Placeholder", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        placeholderGO.transform.SetParent(viewport.transform, false);
        var phRect = placeholderGO.GetComponent<RectTransform>();
        phRect.anchorMin = Vector2.zero; phRect.anchorMax = Vector2.one;
        phRect.offsetMin = Vector2.zero; phRect.offsetMax = Vector2.zero;
        var ph = placeholderGO.GetComponent<TextMeshProUGUI>();
        if (font != null) ph.font = font;
        ph.text = "Password...";
        ph.fontSize = 22; ph.color = new Color(1f, 1f, 1f, 0.35f);
        ph.alignment = TextAlignmentOptions.Left;

        var input = go.GetComponent<TMP_InputField>();
        input.textViewport = vpRect;
        input.textComponent = text;
        input.placeholder = ph;
        return input;
    }

    Button CreateButton(Transform parent, string name, string label, TMP_FontAsset font, Vector2 pos) {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(140f, 40f);
        rect.anchoredPosition = pos;
        go.GetComponent<Image>().color = new Color(0.55f, 0.49f, 0.98f, 0.85f);

        var txt = CreateTMP(go.transform, "Text", label, font, 22, TextAlignmentOptions.Center);
        var tRect = txt.rectTransform;
        tRect.anchorMin = Vector2.zero; tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero; tRect.offsetMax = Vector2.zero;

        return go.GetComponent<Button>();
    }

    void SetStatus(string msg) {
        if (statusText != null) statusText.text = msg ?? "";
        if (!string.IsNullOrEmpty(msg)) Debug.Log($"[LobbyUI] {msg}");
    }


    void Update() {
        if (LobbyManager.Instance.CurrentLobby != null && lobbyPanel.activeSelf) {
            var lobby = LobbyManager.Instance.CurrentLobby;
            lobbyIdText.text = $"Lobby ID: {lobby.Id}";
            playerCountText.text = $"Players: {lobby.Players.Count}/2";

            // Only show Start button to the host
            bool isHost = Unity.Netcode.NetworkManager.Singleton != null
                       && Unity.Netcode.NetworkManager.Singleton.IsHost;
            startButton.gameObject.SetActive(isHost);
        }
    }

    void ShowMain() {
        HidePasswordPrompt();
        mainPanel.SetActive(true);
        lobbyPanel.SetActive(false);
    }
    void ShowLobby() {
        HidePasswordPrompt();
        mainPanel.SetActive(false);
        lobbyPanel.SetActive(true);
    }
}