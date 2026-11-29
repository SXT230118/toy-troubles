using UnityEngine;
using TMPro;

public class CountdownTimer : MonoBehaviour
{
    public float startingTime = 300f; // 5 minutes
    public TextMeshProUGUI timerText;
    public GameObject timeUpText;

    private float timeRemaining;
    private bool timerFinished = false;

    void Start()
    {
        timeRemaining = startingTime;
        timerFinished = false;

        if (timeUpText != null)
        {
            timeUpText.SetActive(false);
        }
        
        UpdateTimerDisplay();
    }

    void Update()
    {
        if (timerFinished)
            return;
        
        if (timeRemaining > 0f)
        {
            timeRemaining -= Time.deltaTime;
            timeRemaining = Mathf.Max(0f, timeRemaining);

            UpdateTimerDisplay();
        }

        if (timeRemaining <= 0f)
        {
            timerFinished = true;

            if (timeUpText != null)
            {
                timeUpText.SetActive(true);
            }
        }
    }

    void UpdateTimerDisplay()
    {
        int minutes = Mathf.FloorToInt(timeRemaining / 60f);
        int seconds = Mathf.FloorToInt(timeRemaining % 60f);

        timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }
}