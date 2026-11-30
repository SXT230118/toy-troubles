using UnityEngine;
using UnityEngine.Events;
using ToyTroubles.Player;

// tracks how long the bear stays on the floor
// fills on floor, drains on furniture, fires an event at the limit
// put on one scene object (GameRules), finds the bear by Player tag
public class FloorTimer : MonoBehaviour
{
    [Header("Timing")]

    // seconds on floor before limit is hit
    public float limitSeconds = 8f;

    // drain speed on furniture, 1 means same speed as filling
    public float drainMultiplier = 1.5f;

    [Header("Floor detection")]

    // world y of the floor top
    public float floorY = 0f;

    // surface hit within this height of floorY counts as floor
    public float floorTolerance = 0.15f;

    // how far down to look for a surface under the bear
    public float rayLength = 3f;

    // side rays sit this far from the bear center, about the body radius
    // catches standing on the edge of a box with the center past it
    public float footRadius = 0.09f;

    [Header("Events")]

    // fires once when timer fills, hook game over here later
    public UnityEvent OnLimitReached;

    // seconds currently filled
    public float CurrentSeconds { get; private set; }

    // true while bear stands on the floor, false on furniture
    public bool BearOnFloor { get; private set; }

    // 0 to 1 fill amount for UI bars
    public float Normalized
    {
        get
        {
            if (limitSeconds <= 0f)
            {
                return 0f;
            }

            return CurrentSeconds / limitSeconds;
        }
    }

    // bear object found by tag
    private GameObject _player;

    // true after event fired so it only fires once
    private bool _fired;

    // bear movement script, tells if feet are on something
    private BearController _bear;

    void Update()
    {
        // wait while intro plays
        if (IntroSequence.Playing)
        {
            return;
        }

        // look for bear until found
        if (_player == null)
        {
            _player = GameObject.FindGameObjectWithTag("Player");
            if (_player != null)
            {
                _bear = _player.GetComponentInChildren<BearController>();
            }

            return;
        }

        // only change the answer while standing on something
        // in the air the last answer holds, so a jump between two objects never counts as floor
        bool airborne = false;
        if (_bear != null)
        {
            airborne = !_bear.Grounded;
        }

        // five rays, one at the center and four around the feet
        // any ray landing on furniture means the bear stands on furniture
        Vector3 center = _player.transform.position + Vector3.up * 0.05f;
        Vector3[] offsets = new Vector3[]
        {
            Vector3.zero,
            new Vector3(footRadius, 0f, 0f),
            new Vector3(-footRadius, 0f, 0f),
            new Vector3(0f, 0f, footRadius),
            new Vector3(0f, 0f, -footRadius)
        };

        // true once any ray found a surface
        bool found = false;

        // true until a ray lands on something above floor height
        bool allFloor = true;

        for (int i = 0; i < offsets.Length; i++)
        {
            RaycastHit hit;
            bool hitSomething = Physics.Raycast(center + offsets[i], Vector3.down, out hit, rayLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            // nothing under this ray, skip it
            if (!hitSomething)
            {
                continue;
            }

            found = true;

            // surface above floor height means furniture
            if (hit.point.y > floorY + floorTolerance)
            {
                allFloor = false;
            }
        }

        // nothing below means mid air or falling, keep last answer
        // in the air the last answer holds too
        if (found && !airborne)
        {
            BearOnFloor = allFloor;
        }

        // fill on floor
        if (BearOnFloor)
        {
            CurrentSeconds += Time.deltaTime;
        }
        else
        {
            // drain on furniture
            CurrentSeconds -= Time.deltaTime * drainMultiplier;
        }

        // keep inside 0 to limit
        CurrentSeconds = Mathf.Clamp(CurrentSeconds, 0f, limitSeconds);

        // fire once at limit
        if (CurrentSeconds >= limitSeconds && !_fired)
        {
            _fired = true;
            Debug.Log("FloorTimer: limit reached");
            OnLimitReached.Invoke();
        }
    }

    // reset for restarts
    public void ResetTimer()
    {
        CurrentSeconds = 0f;
        _fired = false;
    }

    // // simple test bar, remove when real UI exists
    // void OnGUI()
    // {
    //     // bar outline
    //     Rect back = new Rect(20, 20, 220, 22);
    //     GUI.Box(back, "");

    //     // fill amount
    //     Rect fill = new Rect(22, 22, 216f * Normalized, 18);
    //     GUI.color = Color.Lerp(Color.green, Color.red, Normalized);
    //     GUI.DrawTexture(fill, Texture2D.whiteTexture);

    //     // label
    //     GUI.color = Color.white;
    //     string where = BearOnFloor ? "FLOOR" : "SAFE";
    //     GUI.Label(new Rect(250, 20, 200, 22), where);
    // }
}
