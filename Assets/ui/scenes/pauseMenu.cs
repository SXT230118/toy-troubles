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

        // the art's own "selected" tint is almost white, so you can't see where the controller is
        _navTargets = new Selectable[] { resume, quit, volumeSlider };
        _baseScales = new Vector3[_navTargets.Length];
        for (int i = 0; i < _navTargets.Length; i++)
        {
            var s = _navTargets[i];
            var c = s.colors;
            c.selectedColor = SelectedTint;
            c.highlightedColor = SelectedTint;
            s.colors = c;
            // the slider grows from its handle, not the whole bar
            Transform t = s == volumeSlider && volumeSlider.handleRect != null ? volumeSlider.handleRect : s.transform;
            _baseScales[i] = t.localScale;
        }
    }

    static readonly Color SelectedTint = new Color(1f, 0.82f, 0.45f, 1f); // warm yellow
    const float SelectedScale = 1.15f;
    Selectable[] _navTargets;
    Vector3[] _baseScales;

    // selected button grows a little; unscaled time because the game is paused
    void AnimateSelection()
    {
        if (_navTargets == null || EventSystem.current == null) return;
        var selected = EventSystem.current.currentSelectedGameObject;
        float k = 1f - Mathf.Exp(-15f * Time.unscaledDeltaTime);
        for (int i = 0; i < _navTargets.Length; i++)
        {
            var s = _navTargets[i];
            if (s == null) continue;
            Transform t = s == volumeSlider && volumeSlider.handleRect != null ? volumeSlider.handleRect : s.transform;
            Vector3 target = _baseScales[i] * (s.gameObject == selected ? SelectedScale : 1f);
            t.localScale = Vector3.Lerp(t.localScale, target, k);
        }
    }

    // clicking empty space with the mouse clears the selection, which leaves a controller stuck;
    // any controller / arrow input brings it back to Resume
    void KeepSomethingSelected()
    {
        var es = EventSystem.current;
        if (es == null || es.currentSelectedGameObject != null) return;
        var pad = Gamepad.current;
        var keys = Keyboard.current;
        bool nav = (pad != null && (pad.dpad.ReadValue() != Vector2.zero || pad.leftStick.ReadValue().magnitude > 0.5f
                                    || pad.buttonSouth.wasPressedThisFrame))
                   || (keys != null && (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame
                                        || keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame));
        if (nav) es.SetSelectedGameObject(resumeButton);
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
        // the win / lose screen owns the controls once the game is over; pausing there would unfreeze the game
        if (GameManager.Instance != null && GameManager.Instance.Current != GameManager.State.Playing) return;

        bool toggle =
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        // B / Circle also closes the menu
        bool back = paused && Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (toggle) { if (paused) Resume(); else Pause(); }
        else if (back) Resume();

        if (paused)
        {
            KeepSomethingSelected();
            AnimateSelection();
        }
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

        // intro still owns the bear, it turns the controls on itself when it ends
        if (!IntroSequence.Playing)
        {
            foreach (var s in disableWhilePaused) s.enabled = true;
        }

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
        BackgroundMusic.SetMuffled(false); // the music player lives across scenes
        ToyTroubles.Polish.ScreenFader.Load(titleSceneName); // fades to black, then loads
    }
}