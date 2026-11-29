using UnityEngine;

// trigger box that wins the game when the bear enters
// needs a BoxCollider with Is Trigger ticked
public class WinZone : MonoBehaviour
{
    // fires when something enters the box
    void OnTriggerEnter(Collider other)
    {
        // only the bear counts, tagged Player
        if (!other.CompareTag("Player"))
        {
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.Win();
        }
    }
}
