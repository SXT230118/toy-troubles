using System.Collections.Generic;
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

    [Header("Glow")]

    // soft light color so toys stand out
    public Color glowColor = new Color(1f, 0.85f, 0.4f);

    // how far the light reaches in meters
    public float glowRange = 0.9f;

    // brightness at the middle of the pulse
    public float glowIntensity = 1.2f;

    // how much the brightness swings, 0.3 means 30 percent
    [Range(0f, 1f)]
    public float glowPulse = 0.3f;

    // glow pulses per second
    public float glowSpeed = 1.5f;

    // start position, bob moves around it
    private Vector3 _startLocalPos;

    // true once the toy sits on the bed, stops the spin and bob
    private bool _onBed;

    // the light made at start
    private Light _glow;

    // true once picked up, stops two bear colliders taking the same toy
    private bool _picked;

    void Start()
    {
        _startLocalPos = transform.localPosition;

        // nightmare toys sit still, barely spin and glow weakly with a flicker
        if (NightmareMode.Enabled)
        {
            bobHeight = 0f;
            spinSpeed = spinSpeed * NightmareMode.ToySpinFactor;
            glowIntensity = glowIntensity * NightmareMode.ToyGlowFactor;
            glowRange = glowRange * 0.6f;
            glowColor = Color.Lerp(glowColor, new Color(0.7f, 0.6f, 1f), 0.5f);
            glowPulse = 0.5f;
            glowSpeed = 3f;
        }

        // point light as a child, made here so no scene setup is needed
        GameObject glowObject = new GameObject("Glow");
        glowObject.transform.SetParent(transform, false);

        // a little above the toy center
        glowObject.transform.localPosition = new Vector3(0f, 0.15f, 0f);

        _glow = glowObject.AddComponent<Light>();
        _glow.type = LightType.Point;
        _glow.color = glowColor;
        _glow.range = glowRange;
        _glow.intensity = glowIntensity;
        _glow.shadows = LightShadows.None;
    }

    // spin and bob so toys catch the eye
    void Update()
    {
        // toys on the bed stay still and stop glowing
        if (_onBed)
        {
            if (_glow != null)
            {
                _glow.enabled = false;
            }

            return;
        }

        // brightness swings up and down with a sine wave
        if (_glow != null)
        {
            float swing = Mathf.Sin(Time.time * glowSpeed * Mathf.PI * 2f);
            _glow.intensity = glowIntensity * (1f + swing * glowPulse);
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

        // already taken this frame
        if (_picked)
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
            _picked = true;
            gameObject.SetActive(false);
        }
    }

    // size of the toy in the world at its current turn, used to pick a shelf spot
    public Vector3 GetSize()
    {
        Renderer[] parts = GetComponentsInChildren<Renderer>();
        if (parts.Length == 0)
        {
            return Vector3.zero;
        }

        Bounds box = parts[0].bounds;
        for (int i = 1; i < parts.Length; i++)
        {
            box.Encapsulate(parts[i].bounds);
        }

        return box.size;
    }

    // shrinks the toy so it fits a spot, never makes it bigger
    public void ShrinkToFit(float maxHeight, float maxWidth)
    {
        Vector3 size = GetSize();
        float width = Mathf.Max(size.x, size.z);
        float factor = 1f;

        if (size.y > maxHeight && size.y > 0.001f)
        {
            factor = Mathf.Min(factor, maxHeight / size.y);
        }

        if (width > maxWidth && width > 0.001f)
        {
            factor = Mathf.Min(factor, maxWidth / width);
        }

        if (factor < 1f)
        {
            transform.localScale = transform.localScale * factor;
        }
    }

    // called when the bear banks this toy, sets it down on the spot
    public void PlaceOnBed(Vector3 worldPosition, Quaternion worldRotation)
    {
        _onBed = true;
        transform.rotation = worldRotation;
        transform.position = worldPosition;

        // no more pickups
        Collider hitbox = GetComponent<Collider>();
        if (hitbox != null)
        {
            hitbox.enabled = false;
        }

        gameObject.SetActive(true);

        // models have different pivots, so sit the bottom of the mesh on the spot
        Renderer[] parts = GetComponentsInChildren<Renderer>();
        if (parts.Length == 0)
        {
            return;
        }

        Bounds box = parts[0].bounds;
        for (int i = 1; i < parts.Length; i++)
        {
            box.Encapsulate(parts[i].bounds);
        }

        // center sideways, bottom on the spot height
        Vector3 shift = new Vector3(worldPosition.x - box.center.x, worldPosition.y - box.min.y, worldPosition.z - box.center.z);
        transform.position += shift;

        SnapToSupport(worldPosition.y);
    }

    // finds the real shelf board under the toy, pulls it back onto the board and sets it down on it
    // spotY is the height the shelf spot said, boards are only trusted near that height
    private void SnapToSupport(float spotY)
    {
        Renderer[] parts = GetComponentsInChildren<Renderer>();
        if (parts.Length == 0)
        {
            return;
        }

        Bounds box = parts[0].bounds;
        for (int i = 1; i < parts.Length; i++)
        {
            box.Encapsulate(parts[i].bounds);
        }

        // footprint points, center first then four corners pulled in a little
        Vector3 half = box.extents * 0.8f;
        Vector3[] points = new Vector3[]
        {
            Vector3.zero,
            new Vector3(half.x, 0f, half.z),
            new Vector3(-half.x, 0f, half.z),
            new Vector3(half.x, 0f, -half.z),
            new Vector3(-half.x, 0f, -half.z)
        };

        // offsets to try, no move first then rings outward in 8 directions
        List<Vector3> tries = new List<Vector3>();
        tries.Add(Vector3.zero);
        for (int ring = 1; ring <= 10; ring++)
        {
            for (int d = 0; d < 8; d++)
            {
                float angle = d * Mathf.PI / 4f;
                tries.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * 0.05f));
            }
        }

        int bestScore = -1;
        Vector3 bestOffset = Vector3.zero;
        float bestY = spotY;
        for (int t = 0; t < tries.Count; t++)
        {
            int score = 0;
            float topY = float.MinValue;
            for (int p = 0; p < points.Length; p++)
            {
                float hitY;
                if (BoardBelow(box.center + tries[t] + points[p], spotY, out hitY))
                {
                    score++;
                    topY = Mathf.Max(topY, hitY);
                }
            }

            // first try with every point supported wins, smaller moves come first
            if (score > bestScore)
            {
                bestScore = score;
                bestOffset = tries[t];
                bestY = topY;
            }

            if (score == points.Length)
            {
                break;
            }
        }

        // nothing under it at all, leave it where the spot put it
        if (bestScore <= 0)
        {
            return;
        }

        transform.position += bestOffset;
        transform.position += new Vector3(0f, bestY - box.min.y, 0f);
    }

    // ray down from a bit above the spot height, hits only count when near that height
    private bool BoardBelow(Vector3 at, float spotY, out float hitY)
    {
        hitY = 0f;
        Vector3 origin = new Vector3(at.x, spotY + 0.15f, at.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 0.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            // skip the toy itself
            if (hits[i].collider.transform.IsChildOf(transform))
            {
                continue;
            }

            // other toys are not boards
            if (hits[i].collider.GetComponentInParent<Collectible>() != null)
            {
                continue;
            }

            if (hits[i].point.y > best)
            {
                best = hits[i].point.y;
                found = true;
            }
        }

        hitY = best;
        return found;
    }
}
