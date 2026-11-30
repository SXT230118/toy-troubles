using UnityEngine;

// big trigger under the house
// bear enters it after falling out of the map, ends the game
[RequireComponent(typeof(Collider))]
public class FallZone : MonoBehaviour
{
    // message shown on the game over screen
    public string message = "You fell out of the house!";

    // bear touched the zone
    void OnTriggerEnter(Collider other)
    {
        // only react to the bear
        if (!other.CompareTag("Player"))
        {
            return;
        }

        // end the game if a manager exists
        if (GameManager.Instance != null)
        {
            GameManager.Instance.Lose(message);
        }
    }
}
