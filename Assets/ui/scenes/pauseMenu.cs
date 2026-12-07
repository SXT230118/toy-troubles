using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ToyTroubles.Audio;

public class PauseMenu : MonoBehaviour
{
    public GameObject pausePanel;
    public GameObject controlsPanel;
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
        EnsureEventSystem();
        SetUpControllerNavigation();

        float v = PlayerPrefs.GetFloat("volume", 1f);
        AudioListener.volume = v;
        volumeSlider.SetValueWithoutNotify(v);
        volumeSlider.onValueChanged.AddListener(SetVolume);

        Time.timeScale = 1f;
        pausePanel.SetActive(false);
        pauseButton.SetActive(true);
        controlsPanel.SetActive(false);
    }

    // the UI only takes controller / keyboard input through an EventSystem; House has none, so add one
    static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem));
        var module = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    // Resume and Quit have very tall hit areas, so Unity's automatic navigation can't find the
    // volume slider below them. Wire it by hand: Resume <-> Quit, down to the slider, up back.
    // Left/right on the selected slider changes the volume.
    void SetUpControllerNavigation()
    {
        var resume = resumeButton != null ? resumeButton.GetComponent<Selectable>() : null;
        Selectable quit = null;
        foreach (var b in pausePanel.GetComponentsInChildren<Button>(true))
        {
            if (resume != null && b.gameObject == resume.gameObject) continue;
            quit = b;
            if (b.name == "quit") break;
        }
        if (resume == null || quit == null || volumeSlider == null) return;

        SetNav(resume, up: volumeSlider, down: volumeSlider, left: quit, right: quit);
        SetNav(quit, up: volumeSlider, down: volumeSlider, left: resume, right: resume);
        // left/right stay empty so the slider uses them to change its value
        SetNav(volumeSlider, up: resume, down: resume, left: null, right: null);
    }

    static void SetNav(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        var nav = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right
        };
        s.navigation = nav;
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
        controlsPanel.SetActive(true);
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

        controlsPanel.SetActive(false);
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