using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public string gameSceneName = "YourGameSceneName"; // exact scene name
    public GameObject playButton;                      // drag PlayButton here

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(playButton);
    }

    void Update()
    {
        // If the selection was lost, any controller or keyboard navigation brings it back.
        if (EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == null)
        {
            bool nav =
                (Gamepad.current != null && (Gamepad.current.dpad.ReadValue() != Vector2.zero ||
                                             Gamepad.current.leftStick.ReadValue().magnitude > 0.5f)) ||
                (Keyboard.current != null && (Keyboard.current.upArrowKey.wasPressedThisFrame ||
                                              Keyboard.current.downArrowKey.wasPressedThisFrame));
            if (nav) EventSystem.current.SetSelectedGameObject(playButton);
        }

        // Start also begins the game
        if (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame)
            PlayGame();
    }

    public void PlayGame()
    {
        ToyTroubles.Polish.ScreenFader.Load(gameSceneName); // fades to black, then loads
    }
}