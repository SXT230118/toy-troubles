using UnityEngine;

// trigger in front of the shelf, banks the toys the bear carries and sets them on it
[RequireComponent(typeof(Collider))]
public class DepositZone : MonoBehaviour
{
    [Header("Layout")]

    // spots on a shelf, filled in order, leave empty to use the grid below
    public Transform[] slots;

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

    // world spot and facing for the nth banked toy, uses a shelf slot if there is one
    public void GetSlot(int index, out Vector3 position, out Quaternion rotation)
    {
        // shelf slot means exact spot and facing
        if (slots != null && index < slots.Length && slots[index] != null)
        {
            position = slots[index].position;
            rotation = slots[index].rotation;
            return;
        }

        // no slot left so lay toys out in rows around the zone center
        int row = index / columns;
        int col = index % columns;

        // center the row so toys spread both ways
        float x = (col - (columns - 1) * 0.5f) * spacing;
        float z = row * spacing;

        Vector3 center = GetComponent<Collider>().bounds.center;
        position = center + new Vector3(x, restHeight, z);
        rotation = Quaternion.identity;
    }
}
