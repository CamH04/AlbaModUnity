using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SettingsMenu : MonoBehaviour
{
    [Header("Panel")]
    public GameObject panel;
    public GameObject panelToHideWhenOpen;
    public Button openButton;
    public Button backButton;
    public Button resetButton;

    [Header("Sliders")]
    public Slider masterVolumeSlider;
    public Slider musicVolumeSlider;
    public Slider gunVolumeSlider;
    public Slider mouseSensitivitySlider;

    [Header("Value Labels (Optional)")]
    public TMP_Text masterVolumeValueText;
    public TMP_Text musicVolumeValueText;
    public TMP_Text gunVolumeValueText;
    public TMP_Text mouseSensitivityValueText;

    private bool _wired;

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Awake()
    {
        Wire();
    }

    private void OnEnable()
    {
        Wire();
        Refresh();
    }

    private void Wire()
    {
        if (_wired) return;
        _wired = true;

        if (openButton != null)
            openButton.onClick.AddListener(Open);

        if (backButton != null)
            backButton.onClick.AddListener(Close);

        if (resetButton != null)
            resetButton.onClick.AddListener(ResetToDefaults);

        if (masterVolumeSlider != null)
            masterVolumeSlider.onValueChanged.AddListener(OnMasterChanged);

        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(OnMusicChanged);

        if (gunVolumeSlider != null)
            gunVolumeSlider.onValueChanged.AddListener(OnGunChanged);

        if (mouseSensitivitySlider != null)
            mouseSensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
    }

    public void Open()
    {
        if (panelToHideWhenOpen != null)
            panelToHideWhenOpen.SetActive(false);

        if (panel != null)
            panel.SetActive(true);

        Wire();
        Refresh();
    }

    public void Close()
    {
        if (panel != null)
            panel.SetActive(false);

        if (panelToHideWhenOpen != null)
            panelToHideWhenOpen.SetActive(true);
    }

    public void ResetToDefaults()
    {
        GameSettings.ResetToDefaults();
        Refresh();
    }

    public void Refresh()
    {
        Wire();
        GameSettings.Load();

        if (masterVolumeSlider != null)
            masterVolumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);

        if (musicVolumeSlider != null)
            musicVolumeSlider.SetValueWithoutNotify(GameSettings.MusicVolume);

        if (gunVolumeSlider != null)
            gunVolumeSlider.SetValueWithoutNotify(GameSettings.GunVolume);

        if (mouseSensitivitySlider != null)
            mouseSensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);

        UpdateValueLabels();
    }

    private void OnMasterChanged(float value)
    {
        GameSettings.SetMasterVolume(value);
        UpdateValueLabels();
    }

    private void OnMusicChanged(float value)
    {
        GameSettings.SetMusicVolume(value);
        UpdateValueLabels();
    }

    private void OnGunChanged(float value)
    {
        GameSettings.SetGunVolume(value);
        UpdateValueLabels();
    }

    private void OnSensitivityChanged(float value)
    {
        GameSettings.SetMouseSensitivity(value);
        UpdateValueLabels();
    }

    private void UpdateValueLabels()
    {
        if (masterVolumeValueText != null)
            masterVolumeValueText.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%";

        if (musicVolumeValueText != null)
            musicVolumeValueText.text = Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + "%";

        if (gunVolumeValueText != null)
            gunVolumeValueText.text = Mathf.RoundToInt(GameSettings.GunVolume * 100f) + "%";

        if (mouseSensitivityValueText != null)
            mouseSensitivityValueText.text = GameSettings.MouseSensitivity.ToString("0.00") + "x";
    }
}
