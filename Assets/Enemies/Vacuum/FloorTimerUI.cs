using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Draws the floor timer as real UI. Reads from FloorTimer, changes nothing in it.
public class FloorTimerUI : MonoBehaviour
{
    [Header("Source")]
    public FloorTimer timer;          // leave empty to find it automatically

    [Header("UI")]
    public Image fillImage;           // Image Type must be Filled
    public TMP_Text label;            // optional text, e.g. FLOOR / SAFE
    public CanvasGroup group;         // optional, used to hide the bar during the intro

    [Header("Look")]
    public Color safeColor = new Color(0.45f, 0.8f, 0.5f);
    public Color dangerColor = new Color(0.9f, 0.3f, 0.3f);
    public string floorText = "FLOOR";
    public string safeText = "SAFE";
    public float smoothing = 12f;     // higher = snappier fill
    public bool hideDuringIntro = true;

    float shown;

    void Update()
    {
        if (timer == null)
        {
            timer = FindFirstObjectByType<FloorTimer>();
            if (timer == null) return;
        }

        // hide the bar while the intro plays
        if (group != null && hideDuringIntro)
            group.alpha = IntroSequence.Playing ? 0f : 1f;

        // smooth fill, unscaled so it still behaves while paused
        shown = Mathf.Lerp(shown, timer.Normalized, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));

        if (fillImage != null)
        {
            fillImage.fillAmount = shown;
            fillImage.color = Color.Lerp(safeColor, dangerColor, shown);
        }

        if (label != null)
            label.text = timer.BearOnFloor ? floorText : safeText;
    }
}