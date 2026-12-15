using UnityEngine;
using UnityEngine.SceneManagement;

public class HomeBasePauseMenu : MonoBehaviour {
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private SettingsMenu settingsMenu;

    private void Start() {
        pausePanel.SetActive(false);
        Time.timeScale = 1f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        playerMovement.SetInputEnabled(true);
    }

    private void Update() {
        if (Input.GetKeyDown(KeyCode.Escape)) {
            TogglePauseMenu();
        }
    }

    private void TogglePauseMenu() {
        bool isOpen = pausePanel.activeSelf || (settingsMenu != null && settingsMenu.IsOpen);
        bool paused = !isOpen;

        pausePanel.SetActive(paused);
        if (!paused && settingsMenu != null)
            settingsMenu.Close();
        Time.timeScale = paused ? 0f : 1f;

        playerMovement.SetInputEnabled(!paused);

        if (paused) {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void ResumeGame() {
        Debug.Log("RESUME BUTTON CLICKED");

        pausePanel.SetActive(false);
        if (settingsMenu != null)
            settingsMenu.Close();
        Time.timeScale = 1f;

        playerMovement.SetInputEnabled(true);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void OpenSettings() {
        if (settingsMenu != null)
            settingsMenu.Open();
    }

    public void LeaveGame() {
        Time.timeScale = 1f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene("Lobby");
    }

    private void OnDestroy() {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}