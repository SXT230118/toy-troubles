using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ToyTroubles.Audio;

public class PauseMenu : MonoBehaviour
{
    public GameObject pausePanel;
    public GameObject pauseButton;
    public GameObject resumeButton;   // first thing the controller highlights
    public Slider volumeSlider;
    public string titleSceneName = "TitleScreen";
    public MonoBehaviour[] disableWhilePaused; // BearController

    bool paused;
    CursorLockMode prevLock;
    bool prevVisible;

    void Start()
    {
        float v = PlayerPrefs.GetFloat("volume", 1f);
        AudioListener.volume = v;
        volumeSlider.SetValueWithoutNotify(v);
        volumeSlider.onValueChanged.AddListener(SetVolume);

        Time.timeScale = 1f;
        pausePanel.SetActive(false);
        pauseButton.SetActive(true);
    }

    void Update()
    {
        bool toggle =
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        // B / Circle also closes the menu
        bool back = paused && Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (toggle) { if (paused) Resume(); else Pause(); }
        else if (back) Resume();
    }

    public void Pause()
    {
        if (paused) return;
        paused = true;

        prevLock = Cursor.lockState;
        prevVisible = Cursor.visible;

        pausePanel.SetActive(true);
        pauseButton.SetActive(false);
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        foreach (var s in disableWhilePaused) s.enabled = false;
        BackgroundMusic.SetMuffled(true);

        // lets a controller navigate the menu
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(resumeButton);
    }

    public void Resume()
    {
        if (!paused) return;
        paused = false;

        pausePanel.SetActive(false);
        pauseButton.SetActive(true);
        Time.timeScale = 1f;
        Cursor.lockState = prevLock;
        Cursor.visible = prevVisible;
        foreach (var s in disableWhilePaused) s.enabled = true;
        BackgroundMusic.SetMuffled(false);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void SetVolume(float v)
    {
        AudioListener.volume = v;
        PlayerPrefs.SetFloat("volume", v);
    }

    public void QuitToTitle()
    {
        Time.timeScale = 1f;
        BackgroundMusic.SetMuffled(false); // the music player lives across scenes
        SceneManager.LoadScene(titleSceneName);
    }
}