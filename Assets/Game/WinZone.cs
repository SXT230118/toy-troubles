using UnityEngine;

// trigger box that wins the game when the bear enters
// needs a BoxCollider with Is Trigger ticked
public class WinZone : MonoBehaviour
{
    // fires when something enters the box
    void OnTriggerEnter(Collider other)
    {
        TryWin(other);
    }

    // nightmare mode only, bear may already be inside when the last toy is banked
    void OnTriggerStay(Collider other)
    {
        if (NightmareMode.Enabled)
        {
            TryWin(other);
        }
    }

    // wins when the bear is in the box, nightmare mode also wants every toy
    private void TryWin(Collider other)
    {
        // only the bear counts, tagged Player
        if (!other.CompareTag("Player"))
        {
            return;
        }

        // nightmare mode, toys carried or banked must be all of them
        if (NightmareMode.Enabled && CollectibleManager.Instance != null && CollectibleManager.Instance.Missing > 0)
        {
            CollectibleManager.BlockedAt = Time.time;
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.Win();
        }
    }
}
