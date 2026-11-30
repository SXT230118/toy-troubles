using UnityEngine;
using TMPro;
using UnityEngine.Events;

public class CountdownTimer : MonoBehaviour
{
    public float startingTime = 300f; // 5 minutes
    public TextMeshProUGUI timerText;
    public GameObject timeUpText;

    // fires once when time hits zero, GameManager listens
    public UnityEvent OnTimeUp;

    private float timeRemaining;
    private bool timerFinished = false;

    // seconds left, read by the end screen
    public float TimeRemaining
    {
        get
        {
            return timeRemaining;
        }
    }

    // adds bonus seconds, used when toys are banked
    public void AddTime(float seconds)
    {
        // too late once time is up
        if (timerFinished)
        {
            return;
        }

        timeRemaining += seconds;
        UpdateTimerDisplay();
    }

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

        // wait while intro plays
        if (IntroSequence.Playing)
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

            OnTimeUp.Invoke();
        }
    }

    void UpdateTimerDisplay()
    {
        int minutes = Mathf.FloorToInt(timeRemaining / 60f);
        int seconds = Mathf.FloorToInt(timeRemaining % 60f);

        timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }
}