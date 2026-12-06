using UnityEngine;
using UnityEngine.SceneManagement;

// owns win and lose, put on the GameRules object
// finds timers and vacuum by itself, no wiring needed
// shows a plain end screen until the real UI exists
public class GameManager : MonoBehaviour
{
    // possible game states
    public enum State
    {
        Playing,
        Won,
        Lost
    }

    // text shown on the win screen
    public string winMessage = "You made it to the bedroom!";

    // current state, read by other scripts if needed
    public State Current { get; private set; }

    // why the player lost, shown on the lose screen
    private string _loseReason = "";

    // toys and time line shown under the win message
    private string _winDetails = "";

    // one shared copy so WinZone can find it
    public static GameManager Instance { get; private set; }

    // end screen button picked with a controller or keys, 0 restart, 1 quit
    private int _endChoice;

    // real time the end screen opened, so a held jump button can't press Restart straight away
    private float _endShownAt;
    private const float EndInputDelay = 0.4f;

    // styled win / lose screen; null means the plain fallback screen below is used
    private ToyTroubles.Polish.EndScreen _endScreen;

    void Awake()
    {
        Instance = this;
        Current = State.Playing;

        // restart leaves timeScale at 0 so reset it
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Start()
    {
        // vacuum caught the bear
        VacuumEnemy[] vacuums = FindObjectsByType<VacuumEnemy>();
        foreach (VacuumEnemy vacuum in vacuums)
        {
            vacuum.OnCaughtPlayer.AddListener(OnCaught);
        }

        // cat caught the bear
        CatEnemy[] cats = FindObjectsByType<CatEnemy>();
        foreach (CatEnemy cat in cats)
        {
            cat.OnCaughtPlayer.AddListener(OnCaughtByCat);
        }

        // bear stood on the floor too long
        FloorTimer floorTimer = FindAnyObjectByType<FloorTimer>();
        if (floorTimer != null)
        {
            floorTimer.OnLimitReached.AddListener(OnFloorLimit);
        }

        // main countdown hit zero
        CountdownTimer countdown = FindAnyObjectByType<CountdownTimer>();
        if (countdown != null)
        {
            countdown.OnTimeUp.AddListener(OnTimeUp);
        }
    }

    // called by WinZone when bear reaches the bedroom
    public void Win()
    {
        if (Current != State.Playing)
        {
            return;
        }

        Current = State.Won;

        // toys still in the bear's arms count as banked when it makes it to the bed
        if (CollectibleManager.Instance != null)
        {
            CollectibleManager.Instance.BankCarried();
        }

        // build the extra line before the game freezes
        _winDetails = BuildWinDetails();
        FreezeGame();
        ToyTroubles.Audio.BackgroundMusic.PlayVictory();
        _endScreen = ToyTroubles.Polish.EndScreen.Show(true, "YOU WIN!", winMessage, _winDetails, Restart, GoHome);
    }

    // called by any lose event
    public void Lose(string reason)
    {
        if (Current != State.Playing)
        {
            return;
        }

        _loseReason = reason;
        Current = State.Lost;
        FreezeGame();
        ToyTroubles.Audio.Sfx.Play(reason == CaughtReason ? ToyTroubles.Audio.Sfx.Caught : ToyTroubles.Audio.Sfx.Lose);
        _endScreen = ToyTroubles.Polish.EndScreen.Show(false, "GAME OVER", reason, "", Restart, GoHome);
    }

    // toys banked and time left, empty if neither exists
    private string BuildWinDetails()
    {
        string details = "";

        CollectibleManager toys = FindAnyObjectByType<CollectibleManager>();
        if (toys != null && toys.Total > 0)
        {
            details = toys.Summary();
        }

        CountdownTimer countdown = FindAnyObjectByType<CountdownTimer>();
        if (countdown != null)
        {
            if (details != "")
            {
                details = details + "   ";
            }

            details = details + "Time left: " + Mathf.CeilToInt(countdown.TimeRemaining) + "s";
        }

        return details;
    }

    // reload the scene that is open now
    public void Restart()
    {
        ToyTroubles.Polish.ScreenFader.Load(SceneManager.GetActiveScene().buildIndex); // fades to black, then reloads
    }

    // back to the title screen, same place the pause menu's home button goes
    public void GoHome()
    {
        PauseMenu pause = FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
        string title = pause != null ? pause.titleSceneName : "titleScreen";
        ToyTroubles.Polish.ScreenFader.Load(title);
    }

    // close the game, stops play mode in the editor
    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // stop movement and free the mouse for the buttons
    private void FreezeGame()
    {
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _endChoice = 0;
        _endShownAt = Time.unscaledTime;
    }

    // controller and keyboard for the end screen buttons
    // left/right (d-pad, stick, arrows, A/D) picks, A / Cross / Enter / Space presses
    void Update()
    {
        if (Current == State.Playing || _endScreen != null || Time.unscaledTime - _endShownAt < EndInputDelay)
        {
            return;
        }

        var pad = UnityEngine.InputSystem.Gamepad.current;
        var keys = UnityEngine.InputSystem.Keyboard.current;

        bool left = (pad != null && (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame))
                    || (keys != null && (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame));
        bool right = (pad != null && (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame))
                     || (keys != null && (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame));
        bool submit = (pad != null && pad.buttonSouth.wasPressedThisFrame)
                      || (keys != null && (keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame));

        if (left)
        {
            _endChoice = 0;
        }
        else if (right)
        {
            _endChoice = 1;
        }

        if (submit)
        {
            if (_endChoice == 0)
            {
                Restart();
            }
            else
            {
                Quit();
            }
        }
    }

    private const string CaughtReason = "The roomba caught you!";

    // event handlers pass the reason text
    private void OnCaught()
    {
        Lose(CaughtReason);
    }

    private void OnCaughtByCat()
    {
        Lose("The cat caught you!");
    }

    private void OnFloorLimit()
    {
        Lose("You stayed on the floor too long!");
    }

    private void OnTimeUp()
    {
        Lose("The family came home!");
    }

    // 1x1 color texture for box backgrounds
    private Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    // plain end screen, replace with real UI later
    // every size scales with screen height so text never overlaps
    void OnGUI()
    {
        if (Current == State.Playing || _endScreen != null)
        {
            return;
        }

        // unit means 1 percent of screen height
        float unit = Screen.height / 100f;

        // dim the whole screen behind the panel
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), MakeTexture(new Color(0f, 0f, 0f, 0.6f)));

        // panel in the middle, 70 units wide and 50 tall
        float width = unit * 70f;
        float height = unit * 50f;
        Rect panel = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
        GUI.DrawTexture(panel, MakeTexture(new Color(0.12f, 0.12f, 0.16f, 0.95f)));

        // headline and message text change with the result
        string headline = "GAME OVER";
        string message = _loseReason;
        Color headlineColor = new Color(1f, 0.35f, 0.35f);
        if (Current == State.Won)
        {
            headline = "YOU WIN!";
            message = winMessage;
            if (_winDetails != "")
            {
                message = message + "\n" + _winDetails;
            }

            headlineColor = new Color(0.4f, 1f, 0.5f);
        }

        // headline style, bold and centered
        GUIStyle headlineStyle = new GUIStyle(GUI.skin.label);
        headlineStyle.fontSize = Mathf.RoundToInt(unit * 8f);
        headlineStyle.fontStyle = FontStyle.Bold;
        headlineStyle.alignment = TextAnchor.MiddleCenter;
        headlineStyle.normal.textColor = headlineColor;

        // message style, wraps inside its own box
        GUIStyle messageStyle = new GUIStyle(GUI.skin.label);
        messageStyle.fontSize = Mathf.RoundToInt(unit * 4f);
        messageStyle.alignment = TextAnchor.MiddleCenter;
        messageStyle.wordWrap = true;
        messageStyle.normal.textColor = Color.white;

        // button style
        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button);
        buttonStyle.fontSize = Mathf.RoundToInt(unit * 4f);
        buttonStyle.fontStyle = FontStyle.Bold;

        // stacked layout, headline then message then buttons
        float pad = unit * 3f;
        GUI.Label(new Rect(panel.x + pad, panel.y + pad, panel.width - pad * 2f, unit * 12f), headline, headlineStyle);
        GUI.Label(new Rect(panel.x + pad, panel.y + unit * 17f, panel.width - pad * 2f, unit * 20f), message, messageStyle);

        // two buttons side by side along the bottom
        float buttonWidth = (panel.width - pad * 3f) / 2f;
        float buttonHeight = unit * 9f;
        float buttonY = panel.y + panel.height - pad - buttonHeight;
        Rect restartRect = new Rect(panel.x + pad, buttonY, buttonWidth, buttonHeight);
        Rect quitRect = new Rect(panel.x + pad * 2f + buttonWidth, buttonY, buttonWidth, buttonHeight);

        // the mouse also picks, so the highlight follows whichever button it is over
        Vector2 mouse = Event.current.mousePosition;
        if (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown)
        {
            if (restartRect.Contains(mouse))
            {
                _endChoice = 0;
            }
            else if (quitRect.Contains(mouse))
            {
                _endChoice = 1;
            }
        }

        // highlight frame behind the picked button, shows where a controller press goes
        Rect picked = _endChoice == 0 ? restartRect : quitRect;
        float edge = unit * 0.8f;
        GUI.DrawTexture(new Rect(picked.x - edge, picked.y - edge, picked.width + edge * 2f, picked.height + edge * 2f), MakeTexture(new Color(1f, 0.85f, 0.3f, 1f)));

        if (GUI.Button(restartRect, "Restart", buttonStyle))
        {
            Restart();
        }

        if (GUI.Button(quitRect, "Quit", buttonStyle))
        {
            Quit();
        }
    }
}