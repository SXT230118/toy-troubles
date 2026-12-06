using UnityEngine;

// small faded seed number in the bottom right corner during a nightmare run
// a bug seen in a run can be repeated by setting ToyRandomizer.ForcedSeed to this number
// made by NightmareMode.ApplyLook, nothing to place
public class SeedLabel : MonoBehaviour
{
    // handwritten font used by the other UI
    private Font _font;

    void OnGUI()
    {
        // hide on the end screen
        if (GameManager.Instance != null && GameManager.Instance.Current != GameManager.State.Playing)
        {
            return;
        }

        if (_font == null)
        {
            _font = Resources.Load<Font>("handwrittenFont");
        }

        float unit = Screen.height * 0.01f;
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.font = _font;
        style.fontSize = Mathf.RoundToInt(unit * 2f);
        style.alignment = TextAnchor.LowerRight;

        // one color for every state so hover never changes it
        Color color = new Color(1f, 1f, 1f, 0.35f);
        style.normal.textColor = color;
        style.hover.textColor = color;
        style.active.textColor = color;

        GUI.Label(new Rect(Screen.width - unit * 30f, Screen.height - unit * 4f, unit * 28f, unit * 3f), "seed " + FurnitureRandomizer.LastSeed, style);
    }
}
