using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// nightmare mode switch on the title screen
// makes itself in any scene that has the MainMenu, nothing to place
// press N on the keyboard or Y (north button) on a controller to flip it, the panel is only a display
// look matches the rest of the UI, cream and brown with the bear head as the knob
public class NightmareToggle : MonoBehaviour
{
    // palette taken from the title and pause menu art
    private static readonly Color Cream = new Color(0.98f, 0.92f, 0.89f, 1f);
    private static readonly Color CreamDark = new Color(0.91f, 0.82f, 0.74f, 1f);
    private static readonly Color Brown = new Color(0.29f, 0.23f, 0.18f, 1f);
    private static readonly Color Hover = new Color(1f, 0.82f, 0.45f, 1f);
    private static readonly Color NightPurple = new Color(0.45f, 0.33f, 0.62f, 1f);

    // handwritten font used by the other UI
    private Font _font;

    // bear head knob, from a Resources folder
    private Texture2D _knob;

    // drawn shapes, made once
    private Texture2D _panel;
    private Texture2D _panelHover;
    private Texture2D _trackOff;
    private Texture2D _trackOn;

    // 0 knob at the off side, 1 at the on side, eased so it slides
    private float _slide;

    // hook scene loads, the first scene needs the call after load too
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        // unhook first so a repeat call does not hook twice
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Create();
    }

    // every scene load
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Create();
    }

    // only the title screen gets the switch
    private static void Create()
    {
        if (Object.FindAnyObjectByType<MainMenu>() == null)
        {
            return;
        }

        if (Object.FindAnyObjectByType<NightmareToggle>() != null)
        {
            return;
        }

        new GameObject("NightmareToggle").AddComponent<NightmareToggle>();
    }

    void Start()
    {
        // knob starts where the saved setting says
        _slide = NightmareMode.Enabled ? 1f : 0f;
    }

    // N key and controller Y shortcut, and the knob slide
    void Update()
    {
        bool pressed = false;

        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
        {
            pressed = true;
        }

        if (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame)
        {
            pressed = true;
        }

        if (pressed)
        {
            NightmareMode.Enabled = !NightmareMode.Enabled;
        }

        // unscaled so it still slides if time is paused
        float target = NightmareMode.Enabled ? 1f : 0f;
        _slide = Mathf.MoveTowards(_slide, target, Time.unscaledDeltaTime * 7f);
    }

    // free the shapes made in code
    void OnDestroy()
    {
        Destroy(_panel);
        Destroy(_panelHover);
        Destroy(_trackOff);
        Destroy(_trackOn);
    }

    // rounded bar with an outline, fill and edge colors, edge width in pixels
    private static Texture2D MakePill(int width, int height, Color fill, Color edge, float edgePixels)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        // ends are half circles
        float radius = height * 0.5f;
        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // nearest point on the middle line of the bar
                float px = x + 0.5f;
                float py = y + 0.5f;
                float nearX = Mathf.Clamp(px, radius, width - radius);
                float dx = px - nearX;
                float dy = py - radius;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                // coverage gives smooth edges, outer is the whole shape, inner is the fill
                float outer = Mathf.Clamp01(radius - dist + 0.5f);
                float inner = Mathf.Clamp01(radius - edgePixels - dist + 0.5f);

                Color color = Color.Lerp(edge, fill, inner);
                color.a = outer;
                pixels[y * width + x] = color;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    // one text color for every state, so mouse hover never changes the text on its own
    private static void SetTextColor(GUIStyle style, Color color)
    {
        style.normal.textColor = color;
        style.hover.textColor = color;
        style.active.textColor = color;
        style.focused.textColor = color;
        style.onNormal.textColor = color;
        style.onHover.textColor = color;
        style.onActive.textColor = color;
        style.onFocused.textColor = color;
    }

    // name of the top face button on the controller in use, Triangle on PlayStation, Y on everything else
    // DualSense counts too, it is a kind of DualShockGamepad
    private static string NorthButtonName()
    {
        if (Gamepad.current is UnityEngine.InputSystem.DualShock.DualShockGamepad)
        {
            return "Triangle";
        }

        return "Y";
    }

    // shapes and font made on first use
    private void Prepare()
    {
        if (_panel != null)
        {
            return;
        }

        _panel = MakePill(512, 128, Cream, Brown, 5f);
        _panelHover = MakePill(512, 128, Color.Lerp(Cream, Hover, 0.35f), Brown, 5f);
        _trackOff = MakePill(256, 128, CreamDark, Brown, 6f);
        _trackOn = MakePill(256, 128, NightPurple, Brown, 6f);
        _font = Resources.Load<Font>("handwrittenFont");
        _knob = Resources.Load<Texture2D>("nightmareKnob");
    }

    // panel in the bottom left corner with the label and the switch
    void OnGUI()
    {
        Prepare();

        // sizes scale with screen height, unit is one percent
        float unit = Screen.height * 0.01f;

        Rect panel = new Rect(unit * 2f, Screen.height - unit * 10f, unit * 40f, unit * 8f);

        GUI.color = Color.white;
        GUI.DrawTexture(panel, _panel);

        // label and key hint on the left
        GUIStyle label = new GUIStyle(GUI.skin.label);
        label.font = _font;
        label.alignment = TextAnchor.MiddleLeft;
        SetTextColor(label, Brown);
        label.fontSize = Mathf.RoundToInt(unit * 3.2f);
        GUI.Label(new Rect(panel.x + unit * 3f, panel.y + unit * 0.6f, unit * 24f, unit * 4.4f), "Nightmare mode", label);

        GUIStyle hint = new GUIStyle(label);
        hint.fontSize = Mathf.RoundToInt(unit * 2f);
        SetTextColor(hint, new Color(Brown.r, Brown.g, Brown.b, 0.65f));
        GUI.Label(new Rect(panel.x + unit * 3f, panel.y + unit * 4.4f, unit * 24f, unit * 3f), "press N or " + NorthButtonName(), hint);

        // track on the right, knob slides inside it
        float trackWidth = unit * 10.5f;
        float trackHeight = unit * 5.2f;
        Rect track = new Rect(panel.xMax - trackWidth - unit * 2.5f, panel.y + (panel.height - trackHeight) * 0.5f, trackWidth, trackHeight);
        GUI.DrawTexture(track, NightmareMode.Enabled ? _trackOn : _trackOff);

        // ON or OFF sits on the side the knob left
        GUIStyle state = new GUIStyle(label);
        state.alignment = TextAnchor.MiddleCenter;
        state.fontSize = Mathf.RoundToInt(unit * 2.1f);
        if (NightmareMode.Enabled)
        {
            SetTextColor(state, Cream);
            GUI.Label(new Rect(track.x, track.y, track.width * 0.5f, track.height), "ON", state);
        }
        else
        {
            SetTextColor(state, Brown);
            GUI.Label(new Rect(track.x + track.width * 0.5f, track.y, track.width * 0.5f, track.height), "OFF", state);
        }

        // knob is the bear head, 1.4 times wider than tall like the art
        float knobHeight = trackHeight * 0.82f;
        float knobWidth = knobHeight * 1.4f;
        float travel = track.width - knobWidth - trackHeight * 0.18f;
        float knobX = track.x + trackHeight * 0.09f + travel * _slide;
        Rect knob = new Rect(knobX, track.y + (track.height - knobHeight) * 0.5f, knobWidth, knobHeight);
        if (_knob != null)
        {
            GUI.DrawTexture(knob, _knob, ScaleMode.StretchToFill, true);
        }
        else
        {
            // no art found, plain round knob
            GUI.color = Brown;
            GUI.DrawTexture(new Rect(knob.x, knob.y, knobHeight, knobHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
