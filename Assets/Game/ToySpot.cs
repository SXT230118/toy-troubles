using UnityEngine;

// a place a toy can be put at the start of a run
// the position is where the bottom of the toy rests, so a spot on a table sits at table height
// only 8 spots get a toy each run, the rest stay empty
public class ToySpot : MonoBehaviour
{
    // free room around the spot in meters, big toys only go on spots with enough
    public float radius = 0.3f;

    // draw the spot in the Scene view so it can be moved around
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + new Vector3(0f, 0.05f, 0f), 0.05f);

        // flat ring showing the free room
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.35f);
        Gizmos.DrawWireCube(transform.position + new Vector3(0f, 0.01f, 0f), new Vector3(radius * 2f, 0.01f, radius * 2f));
    }
}
