using UnityEngine;

// trigger on the bed, banks the toys the bear carries and shows them on the bed
[RequireComponent(typeof(Collider))]
public class DepositZone : MonoBehaviour
{
    [Header("Layout")]

    // toys per row on the bed
    public int columns = 4;

    // gap between toys in meters
    public float spacing = 0.3f;

    // height above the zone center where toys rest, raise it if they sink into the bed
    public float restHeight = 0f;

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
            CollectibleManager.Instance.Deposit(this);
        }
    }

    // world spot for the nth banked toy, laid out in rows around the zone center
    public Vector3 GetSlot(int index)
    {
        // row and column of this toy
        int row = index / columns;
        int col = index % columns;

        // center the row so toys spread both ways
        float x = (col - (columns - 1) * 0.5f) * spacing;
        float z = row * spacing;

        Vector3 center = GetComponent<Collider>().bounds.center;
        return center + new Vector3(x, restHeight, z);
    }
}
