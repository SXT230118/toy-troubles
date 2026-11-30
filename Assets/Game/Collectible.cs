using UnityEngine;

// one toy the bear can pick up
// needs a trigger collider, the setup menu Make Selected Into Collectibles adds one
public class Collectible : MonoBehaviour
{
    [Header("Look")]

    // degrees per second of spin
    public float spinSpeed = 90f;

    // how far it bobs up and down
    public float bobHeight = 0.03f;

    // bobs per second
    public float bobSpeed = 2f;

    // start position, bob moves around it
    private Vector3 _startLocalPos;

    // true once the toy sits on the bed, stops the spin and bob
    private bool _onBed;

    void Start()
    {
        _startLocalPos = transform.localPosition;
    }

    // spin and bob so toys catch the eye
    void Update()
    {
        // toys on the bed stay still
        if (_onBed)
        {
            return;
        }

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        float offset = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.localPosition = _startLocalPos + new Vector3(0f, offset, 0f);
    }

    // bear touched the toy
    void OnTriggerEnter(Collider other)
    {
        // only the bear picks up toys
        if (!other.CompareTag("Player"))
        {
            return;
        }

        // no manager means no rules, ignore
        if (CollectibleManager.Instance == null)
        {
            return;
        }

        // hide the toy if the bear had room
        if (CollectibleManager.Instance.TryPickUp(this))
        {
            gameObject.SetActive(false);
        }
    }

    // called when the bear banks this toy, show it resting on the bed
    public void PlaceOnBed(Vector3 worldPosition)
    {
        _onBed = true;
        transform.position = worldPosition;

        // no more pickups
        Collider hitbox = GetComponent<Collider>();
        if (hitbox != null)
        {
            hitbox.enabled = false;
        }

        gameObject.SetActive(true);
    }
}
