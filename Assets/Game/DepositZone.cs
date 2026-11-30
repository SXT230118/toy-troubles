using UnityEngine;

// trigger on the bed, banks the toys the bear carries
[RequireComponent(typeof(Collider))]
public class DepositZone : MonoBehaviour
{
    // bear walked onto the bed
    void OnTriggerEnter(Collider other)
    {
        // only the bear banks toys
        if (!other.CompareTag("Player"))
        {
            return;
        }

        if (CollectibleManager.Instance != null)
        {
            CollectibleManager.Instance.Deposit();
        }
    }
}
