using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ToyTroubles.Player;

// picks 8 toys and 8 places for them at the start of every run
// places are the ToySpot markers plus the places the hand placed toys sit now
// toy models come from the ToyPool in the scene, each model is used once per run
// runs before any Start, so the toys bob around their new place
// starts itself, needs a ToyPool in the scene or it does nothing
public static class ToyRandomizer
{
    // turn off to get the hand placed layout back
    public static bool Enabled = true;

    // set above 0 to repeat one layout, 0 picks a new layout each run
    public static int ForcedSeed = 0;

    // share of the five rays under a toy that must hit a surface, 0.4 means two of five
    private const float MinSupport = 0.4f;

    // how far the surface may sit from the spot height, meters
    private const float HeightSlack = 0.25f;

    // scene already done, stops a double run
    private static ulong _doneScene = ulong.MaxValue;

    // nightmare mode, a toy needs this much open air above it so the bear can stand there
    // set from the bear body in Run, strict is off in the second pass
    private static float _bearHeight = 0.5f;
    private static bool _strictCeiling;

    // one place a toy can go
    private struct Spot
    {
        // middle of the spot on the floor plane
        public Vector2 center;

        // height of the surface under the toy
        public float bottomY;

        // free room around the spot
        public float radius;

        // name for the log
        public string label;
    }

    // hook scene loads, the first scene needs the call after load too
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        // unhook first so a repeat call does not hook twice
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        // the scene open when Play is pressed may not send sceneLoaded
        Run(SceneManager.GetActiveScene());
    }

    // every later scene load
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Run(scene);
    }

    // does the whole thing for one scene
    private static void Run(Scene scene)
    {
        if (!Enabled)
        {
            return;
        }

        // same scene twice means already done
        if (_doneScene == scene.handle.GetRawData())
        {
            return;
        }

        // furniture first, toys are measured against the new layout
        int seed = ForcedSeed > 0 ? ForcedSeed : System.Environment.TickCount;
        FurnitureRandomizer.Run(seed);

        ToyPool pool = UnityEngine.Object.FindAnyObjectByType<ToyPool>();
        if (pool == null || pool.toys == null || pool.toys.Length == 0)
        {
            return;
        }

        _doneScene = scene.handle.GetRawData();

        // nightmare look goes on before any Start so later scripts take it as their base
        if (NightmareMode.Enabled)
        {
            NightmareMode.ApplyLook();
        }

        // hand placed toys, their places are spots too
        List<Collectible> originals = new List<Collectible>(UnityEngine.Object.FindObjectsByType<Collectible>());
        originals.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        List<Spot> spots = new List<Spot>();
        for (int i = 0; i < originals.Count; i++)
        {
            Bounds box;
            if (GetBounds(originals[i].gameObject, out box))
            {
                Spot spot = new Spot();
                spot.center = new Vector2(box.center.x, box.center.z);
                spot.bottomY = box.min.y;

                // a bit more than the toy that was there so a similar toy fits
                spot.radius = Mathf.Max(box.extents.x, box.extents.z) + 0.1f;
                spot.label = "hand:" + originals[i].name;
                spots.Add(spot);
            }
        }

        // marker spots, sorted by name so a forced seed repeats
        List<ToySpot> markers = new List<ToySpot>(UnityEngine.Object.FindObjectsByType<ToySpot>());
        markers.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        for (int i = 0; i < markers.Count; i++)
        {
            Spot spot = new Spot();
            spot.center = new Vector2(markers[i].transform.position.x, markers[i].transform.position.z);
            spot.bottomY = markers[i].transform.position.y;
            spot.radius = markers[i].radius;
            spot.label = markers[i].name;
            spots.Add(spot);
        }

        System.Random rng = new System.Random(seed);
        Shuffle(spots, rng);

        // bear body height in the world, toys under lower furniture cannot be picked up
        BearController bear = UnityEngine.Object.FindAnyObjectByType<BearController>();
        if (bear != null)
        {
            CharacterController body = bear.GetComponent<CharacterController>();
            if (body != null)
            {
                _bearHeight = Mathf.Max(0.2f, body.height * Mathf.Abs(body.transform.lossyScale.y));
            }
        }

        // turn the hand placed toys off, their places are free now
        for (int i = 0; i < originals.Count; i++)
        {
            originals[i].gameObject.SetActive(false);
        }

        // model list, tried in random order, each used once
        List<GameObject> models = new List<GameObject>();
        for (int i = 0; i < pool.toys.Length; i++)
        {
            // a broken reference throws when touched, so test it and skip it
            if (!IsUsableModel(pool.toys[i], i))
            {
                continue;
            }

            models.Add(pool.toys[i]);
        }

        Shuffle(models, rng);

        int wanted = Mathf.Max(1, pool.count);
        List<GameObject> placed = new List<GameObject>();
        List<GameObject> usedModels = new List<GameObject>();
        string log = "";

        // first pass is strict in nightmare mode, spots with low furniture overhead are skipped
        // second pass only runs when too few toys fit, and takes any spot that fits
        HashSet<int> usedSpots = new HashSet<int>();
        for (int pass = 0; pass < 2 && placed.Count < wanted; pass++)
        {
            _strictCeiling = NightmareMode.Enabled && pass == 0;
            for (int s = 0; s < spots.Count && placed.Count < wanted; s++)
            {
                if (usedSpots.Contains(s))
                {
                    continue;
                }

                // first model in the shuffled order that fits this spot
                for (int m = 0; m < models.Count; m++)
                {
                    if (usedModels.Contains(models[m]))
                    {
                        continue;
                    }

                    GameObject toy = TryPlace(models[m], spots[s], rng);
                    if (toy != null)
                    {
                        placed.Add(toy);
                        usedModels.Add(models[m]);
                        usedSpots.Add(s);
                        log += "\n  " + toy.name + " at " + spots[s].label;
                        break;
                    }
                }
            }

            // nightmare off has one pass only
            if (!NightmareMode.Enabled)
            {
                break;
            }
        }

        _strictCeiling = false;

        if (placed.Count < wanted)
        {
            // not enough fit, put the hand placed layout back
            for (int i = 0; i < placed.Count; i++)
            {
                placed[i].SetActive(false);
                UnityEngine.Object.Destroy(placed[i]);
            }

            for (int i = 0; i < originals.Count; i++)
            {
                originals[i].gameObject.SetActive(true);
            }

            Debug.Log("ToyRandomizer: only " + placed.Count + " of " + wanted + " toys fit, kept the hand placed layout, seed " + seed);
            return;
        }

        Debug.Log("ToyRandomizer: " + placed.Count + " toys, seed " + seed + ", bear height " + _bearHeight.ToString("0.00") + log);
    }

    // true when the pool entry loads, logs the slot number when it does not
    private static bool IsUsableModel(GameObject model, int slot)
    {
        try
        {
            if (model == null)
            {
                Debug.LogWarning("ToyRandomizer: pool slot " + slot + " is empty, skipped");
                return false;
            }

            Quaternion test = model.transform.rotation;
            return true;
        }
        catch (System.Exception)
        {
            Debug.LogWarning("ToyRandomizer: pool slot " + slot + " is a broken reference, skipped");
            return false;
        }
    }

    // makes one toy from a model and puts it on a spot, null when it does not fit
    private static GameObject TryPlace(GameObject model, Spot spot, System.Random rng)
    {
        // made far away so it cannot bump anything while being measured
        GameObject toy = UnityEngine.Object.Instantiate(model, new Vector3(0f, -100f, 0f), Quaternion.identity);
        toy.name = "Toy_" + model.name;

        // physics must never move a toy, some models such as the ducks come with a Rigidbody
        Rigidbody[] bodies = toy.GetComponentsInChildren<Rigidbody>();
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].isKinematic = true;
            bodies[i].useGravity = false;
        }

        // upright with a random turn, any tilt saved in the model is dropped
        float yaw = (float)(rng.NextDouble() * 360.0);
        toy.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Bounds box;
        if (!GetBounds(toy, out box))
        {
            Discard(toy);
            return null;
        }

        // too big for the free room
        float toyRadius = Mathf.Max(box.extents.x, box.extents.z);
        if (toyRadius > spot.radius)
        {
            Discard(toy);
            return null;
        }

        // center on the spot, bottom of the mesh on the surface
        Vector3 shift = new Vector3(spot.center.x - box.center.x, spot.bottomY - box.min.y, spot.center.y - box.center.z);
        toy.transform.position += shift;
        Physics.SyncTransforms();

        GetBounds(toy, out box);
        if (!Fits(toy, box, spot.bottomY))
        {
            Discard(toy);
            return null;
        }

        MakeCollectible(toy, box);
        return toy;
    }

    // removes a toy that did not fit, off first so its colliders stop counting at once
    private static void Discard(GameObject toy)
    {
        toy.SetActive(false);
        UnityEngine.Object.Destroy(toy);
    }

    // same setup as the Make Selected Into Collectibles menu
    private static void MakeCollectible(GameObject toy, Bounds box)
    {
        toy.AddComponent<Collectible>();

        // trigger sphere on the toy, at least 0.25 wide so it is easy to grab
        SphereCollider sphere = toy.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.center = toy.transform.InverseTransformPoint(box.center);

        // radius is in local units, so divide by the toy scale
        float scale = Mathf.Max(toy.transform.lossyScale.x, 0.0001f);
        sphere.radius = Mathf.Max(box.extents.magnitude, 0.25f) / scale;
    }

    // true when nothing solid is in the way and enough of the toy rests on a surface
    private static bool Fits(GameObject toy, Bounds box, float bottomY)
    {
        // solid things inside the toy, shrunk a little so the surface under it does not count
        Vector3 half = box.extents - new Vector3(0.04f, 0.05f, 0.04f);
        half = Vector3.Max(half, new Vector3(0.005f, 0.005f, 0.005f));
        Vector3 middle = box.center + new Vector3(0f, 0.02f, 0f);

        Collider[] hits = Physics.OverlapBox(middle, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            // the toy's own colliders do not count
            if (hits[i].transform.IsChildOf(toy.transform))
            {
                continue;
            }

            return false;
        }

        // five rays down, middle and the four corners pulled in a bit
        Vector3 reach = new Vector3(box.extents.x * 0.7f, 0f, box.extents.z * 0.7f);
        Vector3[] points =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(reach.x, 0f, reach.z),
            new Vector3(-reach.x, 0f, reach.z),
            new Vector3(reach.x, 0f, -reach.z),
            new Vector3(-reach.x, 0f, -reach.z)
        };

        int supported = 0;
        for (int i = 0; i < points.Length; i++)
        {
            // start a little above the bottom so a surface at the bottom is still hit
            Vector3 origin = new Vector3(box.center.x, bottomY + 0.1f, box.center.z) + points[i];
            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.down, out hit, 0.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                // skip hits on the toy itself and hits far from the spot height
                if (!hit.collider.transform.IsChildOf(toy.transform) && Mathf.Abs(hit.point.y - bottomY) < HeightSlack)
                {
                    supported++;
                }
            }
        }

        // enough rays found something to rest on
        float share = supported / (float)points.Length;
        if (share < MinSupport)
        {
            return false;
        }

        // low furniture overhead means the toy is wedged where the bear cannot stand
        if (_strictCeiling)
        {
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 origin = new Vector3(box.center.x, bottomY + 0.02f, box.center.z) + points[i];
                RaycastHit[] above = Physics.RaycastAll(origin, Vector3.up, _bearHeight, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < above.Length; h++)
                {
                    if (!above[h].collider.transform.IsChildOf(toy.transform))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    // box around every mesh on an object, false when it has no mesh
    private static bool GetBounds(GameObject thing, out Bounds box)
    {
        Renderer[] parts = thing.GetComponentsInChildren<Renderer>();
        box = new Bounds();
        if (parts.Length == 0)
        {
            return false;
        }

        box = parts[0].bounds;
        for (int i = 1; i < parts.Length; i++)
        {
            box.Encapsulate(parts[i].bounds);
        }

        return true;
    }

    // random order for a list
    private static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T swap = list[i];
            list[i] = list[j];
            list[j] = swap;
        }
    }
}
