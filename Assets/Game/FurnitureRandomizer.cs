using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// moves hallway furniture to random places at the start of every run
// places and keep clear zones come from Resources/FurnitureLayout
// needs the NavMesh baked without these pieces, see Tools > Furniture in the editor
// called by ToyRandomizer before the toys, so toys see the new furniture
// if no good layout is found the original layout stays
public static class FurnitureRandomizer
{
    // turn off to keep the original layout
    public static bool Enabled = true;

    // piece that found no place in the last try
    private static Item _failedItem;

    // scene already done, stops a double run
    private static ulong _doneScene = ulong.MaxValue;

    // one piece found in the scene
    public class Item
    {
        public FurnitureLayout.Piece data;
        public Transform root;

        // pose when found
        public Vector3 startPos;
        public Quaternion startRot;

        // footprint middle seen from the pivot, world axes
        public Vector2 offset;
        public Vector2 half;

        // height range in the world
        public float bottomY;
        public float topY;

        // chosen pose number
        public int pose;

        // nightmare mode turned or tipped the piece, so the footprint math no longer fits
        // the box below is where it really is
        public bool hasBounds;
        public Bounds bounds;

        // stays at its original place, set when it cannot be moved without trouble
        public bool locked;

        // riders, moved together with the root
        public List<Transform> followers = new List<Transform>();
        public List<Vector3> followerPos = new List<Vector3>();
        public List<Quaternion> followerRot = new List<Quaternion>();
    }

    // called once per run with the same seed the toys use
    public static void Run(int seed)
    {
        if (!Enabled)
        {
            return;
        }

        ulong handle = SceneManager.GetActiveScene().handle.GetRawData();
        if (_doneScene == handle)
        {
            return;
        }

        FurnitureLayout layout = Resources.Load<FurnitureLayout>("FurnitureLayout");
        if (layout == null || layout.pieces == null || layout.pieces.Length == 0)
        {
            return;
        }

        List<Item> items = Resolve(layout, UnityEngine.Object.FindObjectsByType<Transform>());

        // most pieces missing means this is another scene
        if (items.Count * 2 < layout.pieces.Length)
        {
            return;
        }

        _doneScene = handle;

        // normal mode keeps the original house, the pieces still carve the NavMesh where they stand
        if (!NightmareMode.Enabled)
        {
            AddObstacles(items);
            return;
        }

        ClearCache(items);

        System.Random rng = new System.Random(seed ^ 0x5bd1e995);
        Dictionary<string, int> reasons = new Dictionary<string, int>();
        int tries;
        bool found = Layout(layout, items, rng, reasons, out tries);

        if (!found)
        {
            Restore(items);
            Debug.Log("FurnitureRandomizer: no good layout in " + layout.maxTries + " tries, kept the original layout. " + Describe(reasons));
        }
        else
        {
            StringBuilder log = new StringBuilder();
            int moved = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].pose > 0)
                {
                    moved++;
                    Vector3 pose = items[i].data.poses[items[i].pose];
                    log.Append("\n  " + items[i].data.label + " (" + items[i].followers.Count + " riders) to x " + pose.x.ToString("0.00") + " z " + pose.y.ToString("0.00") + " turn " + pose.z.ToString("0"));
                }
            }

            string pinned = "";
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].locked)
                {
                    pinned += items[i].data.label + " ";
                }
            }

            Debug.Log("FurnitureRandomizer: moved " + moved + " of " + items.Count + " pieces, seed " + seed + ", layout try " + tries + ", kept in place: " + pinned + Describe(reasons) + log);
        }

        // nightmare extras on top of the layout
        Nightmare(layout, items, rng);

        // baked NavMesh has no holes for these pieces, so every piece gets a carving obstacle
        AddObstacles(items);
    }

    // editor test, makes many layouts and puts everything back after each
    public static string Test(int runs)
    {
        FurnitureLayout layout = Resources.Load<FurnitureLayout>("FurnitureLayout");
        if (layout == null || layout.pieces == null)
        {
            return "FurnitureRandomizer test: no FurnitureLayout asset found";
        }

        List<Item> items = Resolve(layout, UnityEngine.Object.FindObjectsByType<Transform>());
        if (items.Count == 0)
        {
            return "FurnitureRandomizer test: no pieces found, open the House scene first";
        }

        // original layout must pass its own checks
        ClearCache(items);
        Physics.SyncTransforms();
        string originalWhy;
        Item originalBad;
        bool originalOk = PhysicsClear(items, out originalWhy, out originalBad);

        Dictionary<string, int> reasons = new Dictionary<string, int>();
        int success = 0;
        int firstTry = 0;
        int kept = 0;
        int triesTotal = 0;

        for (int r = 0; r < runs; r++)
        {
            System.Random rng = new System.Random(1000 + r);
            int tries;
            bool found = Layout(layout, items, rng, reasons, out tries);

            if (found)
            {
                success++;
                triesTotal += tries;
                if (tries == 1)
                {
                    firstTry++;
                }
            }
            else
            {
                kept++;
            }

            Restore(items);
        }

        Physics.SyncTransforms();

        StringBuilder text = new StringBuilder();
        text.Append("FurnitureRandomizer test: " + items.Count + " of " + layout.pieces.Length + " pieces found");
        text.Append("\n  original layout passes the physics check: " + originalOk + (originalOk ? "" : " (" + originalWhy + ")"));
        text.Append("\n  " + runs + " runs: " + success + " found a layout, " + kept + " kept the original");
        text.Append("\n  first try success: " + firstTry);
        if (success > 0)
        {
            text.Append("\n  average tries when found: " + ((float)triesTotal / success).ToString("0.0"));
        }

        text.Append("\n  failed tries: " + Describe(reasons));
        return text.ToString();
    }

    // finds the pieces in the scene, pieces not found are left out
    public static List<Item> Resolve(FurnitureLayout layout, Transform[] all)
    {
        MeshRenderer[] renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>();
        List<Item> items = new List<Item>();
        List<string> missing = new List<string>();

        for (int i = 0; i < layout.pieces.Length; i++)
        {
            FurnitureLayout.Piece piece = layout.pieces[i];

            // same name or a numbered copy, closest to the saved place, within 0.3 m
            Transform best = null;
            float bestDist = 1.0f;
            for (int t = 0; t < all.Length; t++)
            {
                // copies are named like Prop_Table_02 (1)
                string objectName = all[t].name;
                if (objectName != piece.rootName && !objectName.StartsWith(piece.rootName + " ("))
                {
                    continue;
                }

                float dx = all[t].position.x - piece.rootPosition.x;
                float dz = all[t].position.z - piece.rootPosition.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = all[t];
                }
            }

            // name not found, take the closest object of about the same size
            if (best == null)
            {
                float fallbackDist = 0.5f;
                for (int t = 0; t < all.Length; t++)
                {
                    float dx = all[t].position.x - piece.rootPosition.x;
                    float dz = all[t].position.z - piece.rootPosition.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist >= fallbackDist)
                    {
                        continue;
                    }

                    Vector3 fmin;
                    Vector3 fmax;
                    if (!GetFootprint(all[t], out fmin, out fmax))
                    {
                        continue;
                    }

                    float hx = (fmax.x - fmin.x) * 0.5f;
                    float hz = (fmax.z - fmin.z) * 0.5f;
                    bool same = Mathf.Abs(hx - piece.half.x) < 0.25f && Mathf.Abs(hz - piece.half.y) < 0.25f;
                    bool turned = Mathf.Abs(hx - piece.half.y) < 0.25f && Mathf.Abs(hz - piece.half.x) < 0.25f;
                    if (same || turned)
                    {
                        fallbackDist = dist;
                        best = all[t];
                    }
                }
            }

            Vector3 min;
            Vector3 max;
            if (best == null || !GetFootprint(best, out min, out max))
            {
                // list what stands nearby so the name can be fixed
                string near = "";
                for (int t = 0; t < all.Length; t++)
                {
                    float dx = all[t].position.x - piece.rootPosition.x;
                    float dz = all[t].position.z - piece.rootPosition.z;
                    if (dx * dx + dz * dz < 0.64f && all[t].GetComponent<MeshRenderer>() != null)
                    {
                        near += all[t].name + ", ";
                    }
                }

                missing.Add(piece.label + " (near: " + near + ")");
                continue;
            }

            // riders, closest copy of each name
            List<Transform> riders = new List<Transform>();
            if (piece.followers != null)
            {
                for (int f = 0; f < piece.followers.Length; f++)
                {
                    Transform rider = null;
                    float riderDist = 0.6f;
                    for (int t = 0; t < all.Length; t++)
                    {
                        string n = all[t].name;
                        if (!n.StartsWith(piece.followers[f].name))
                        {
                            continue;
                        }

                        // already inside the root or already taken
                        if (all[t].IsChildOf(best) || riders.Contains(all[t]))
                        {
                            continue;
                        }

                        float fx = all[t].position.x - piece.followers[f].position.x;
                        float fz = all[t].position.z - piece.followers[f].position.y;
                        float fd = Mathf.Sqrt(fx * fx + fz * fz);
                        if (fd < riderDist)
                        {
                            riderDist = fd;
                            rider = all[t];
                        }
                    }

                    if (rider != null)
                    {
                        riders.Add(rider);
                        Vector3 rmin;
                        Vector3 rmax;
                        if (GetFootprint(rider, out rmin, out rmax))
                        {
                            min = Vector3.Min(min, rmin);
                            max = Vector3.Max(max, rmax);
                        }
                    }
                }
            }

            // loose things resting on the piece, books on a shelf and so on
            FindResters(best, min, max, items, riders, renderers);

            Item item = new Item();
            item.data = piece;
            item.root = best;
            item.startPos = best.position;
            item.startRot = best.rotation;
            item.offset = new Vector2((min.x + max.x) * 0.5f - best.position.x, (min.z + max.z) * 0.5f - best.position.z);
            item.half = new Vector2((max.x - min.x) * 0.5f, (max.z - min.z) * 0.5f);
            item.bottomY = min.y;
            item.topY = max.y;
            item.pose = 0;
            for (int r = 0; r < riders.Count; r++)
            {
                item.followers.Add(riders[r]);
                item.followerPos.Add(riders[r].position);
                item.followerRot.Add(riders[r].rotation);
            }

            items.Add(item);
        }

        // a piece found later may have been picked up as a rider by an earlier piece, it moves on its own
        for (int i = 0; i < items.Count; i++)
        {
            for (int j = 0; j < items.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                for (int f = items[i].followers.Count - 1; f >= 0; f--)
                {
                    if (items[i].followers[f] == items[j].root || items[i].followers[f].IsChildOf(items[j].root) || items[j].root.IsChildOf(items[i].followers[f]))
                    {
                        items[i].followers.RemoveAt(f);
                        items[i].followerPos.RemoveAt(f);
                        items[i].followerRot.RemoveAt(f);
                    }
                }
            }
        }

        // only a scene that has most pieces is worth a warning
        if (missing.Count > 0 && items.Count * 2 >= layout.pieces.Length)
        {
            Debug.LogWarning("FurnitureRandomizer: pieces not found, left out: " + string.Join(", ", missing));
        }

        return items;
    }

    // adds objects that sit on top of a piece, found by their place and height
    private static void FindResters(Transform root, Vector3 min, Vector3 max, List<Item> items, List<Transform> riders, MeshRenderer[] renderers)
    {
        for (int r = 0; r < renderers.Length; r++)
        {
            MeshRenderer rend = renderers[r];
            Transform t = rend.transform;
            if (!rend.enabled || t == root || t.IsChildOf(root) || root.IsChildOf(t) || riders.Contains(t))
            {
                continue;
            }

            Bounds b = rend.bounds;

            // middle of the object must be over the piece
            if (b.center.x < min.x || b.center.x > max.x || b.center.z < min.z || b.center.z > max.z)
            {
                continue;
            }

            // bottom of the object is above the floor of the piece but not far above its top, so it sits on or inside it
            if (b.min.y < min.y + 0.1f || b.min.y > max.y + 0.1f)
            {
                continue;
            }

            // not as wide as the piece itself
            if (b.size.x > (max.x - min.x) * 0.9f && b.size.z > (max.z - min.z) * 0.9f)
            {
                continue;
            }

            // toys are placed by ToyRandomizer, characters walk by themselves
            if (t.GetComponentInParent<Collectible>() != null || t.GetComponentInParent<NavMeshAgent>() != null || t.GetComponentInParent<CharacterController>() != null)
            {
                continue;
            }

            // part of another movable piece
            bool other = false;
            for (int i = 0; i < items.Count && !other; i++)
            {
                if (t == items[i].root || t.IsChildOf(items[i].root) || items[i].followers.Contains(t))
                {
                    other = true;
                }
            }

            if (other)
            {
                continue;
            }

            riders.Add(t);
        }

        // a rider inside another rider moves with it already
        for (int i = riders.Count - 1; i >= 0; i--)
        {
            for (int j = 0; j < riders.Count; j++)
            {
                if (i != j && riders[i].IsChildOf(riders[j]))
                {
                    riders.RemoveAt(i);
                    break;
                }
            }
        }
    }

    // world box around every mesh of a piece
    private static bool GetFootprint(Transform root, out Vector3 min, out Vector3 max)
    {
        min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        bool any = false;

        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>();
        for (int i = 0; i < filters.Length; i++)
        {
            MeshRenderer rend = filters[i].GetComponent<MeshRenderer>();
            if (filters[i].sharedMesh == null || rend == null || !rend.enabled)
            {
                continue;
            }

            Bounds b = filters[i].sharedMesh.bounds;
            Matrix4x4 m = filters[i].transform.localToWorldMatrix;

            // eight corners of the mesh box
            for (int c = 0; c < 8; c++)
            {
                float sx = (c & 1) == 0 ? -1f : 1f;
                float sy = (c & 2) == 0 ? -1f : 1f;
                float sz = (c & 4) == 0 ? -1f : 1f;
                Vector3 corner = b.center + new Vector3(sx * b.extents.x, sy * b.extents.y, sz * b.extents.z);
                Vector3 world = m.MultiplyPoint3x4(corner);
                min = Vector3.Min(min, world);
                max = Vector3.Max(max, world);
                any = true;
            }
        }

        return any;
    }

    // tries up to maxTries layouts, leaves the pieces moved when it finds one
    public static bool Layout(FurnitureLayout layout, List<Item> items, System.Random rng, Dictionary<string, int> reasons, out int tries)
    {
        tries = 0;
        int limit = Mathf.Max(1, layout.maxTries);

        for (int i = 0; i < items.Count; i++)
        {
            items[i].locked = false;
        }

        for (int attempt = 1; attempt <= limit; attempt++)
        {
            tries = attempt;

            if (!ChoosePoses(layout, items, rng))
            {
                // the piece that found no place stays where it was from now on
                if (_failedItem != null)
                {
                    Count(reasons, "no free place left for " + _failedItem.data.label);
                    _failedItem.locked = true;
                }

                continue;
            }

            for (int i = 0; i < items.Count; i++)
            {
                Place(items[i], items[i].data.poses[items[i].pose]);
            }

            Physics.SyncTransforms();

            string why;
            Item bad;
            if (PhysicsClear(items, out why, out bad))
            {
                return true;
            }

            Count(reasons, why);

            // the piece that hit something stays where it was from now on
            if (bad != null)
            {
                bad.locked = true;
            }

            Restore(items);
        }

        return false;
    }

    // picks a pose for every piece on paper, no objects move here
    private static bool ChoosePoses(FurnitureLayout layout, List<Item> items, System.Random rng)
    {
        List<int> order = new List<int>();
        for (int i = 0; i < items.Count; i++)
        {
            order.Add(i);
            items[i].pose = -1;
        }

        Shuffle(order, rng);

        // big pieces first, small ones fill the gaps, the stable sort keeps the random order inside a size group
        // pieces that stay near an anchor come after all the others so the anchor is placed first
        order = order.OrderBy(index => items[index].locked ? -1000 : AnchorDepth(items, items[index]) * 10000 - Mathf.FloorToInt(items[index].half.x * items[index].half.y * 4f / 0.4f)).ToList();
        _failedItem = null;

        List<Item> placed = new List<Item>();
        for (int o = 0; o < order.Count; o++)
        {
            Item item = items[order[o]];
            List<int> candidates = new List<int>();
            for (int p = 0; p < item.data.poses.Length; p++)
            {
                candidates.Add(p);

                // locked pieces only keep their original place
                if (item.locked)
                {
                    break;
                }
            }

            Shuffle(candidates, rng);

            bool found = false;

            // a pinned piece just stays where it was, the original place is never a clash
            if (item.locked)
            {
                item.pose = 0;
                found = true;
            }

            for (int c = 0; c < candidates.Count && !found; c++)
            {
                Vector3 pose = item.data.poses[candidates[c]];
                Vector2 center;
                Vector2 half;
                GetRect(item, pose, out center, out half);

                if (!item.locked && HitsReserved(layout, center, half))
                {
                    continue;
                }

                if (!item.locked)
                {
                    // spots inside walls or fixed furniture are skipped right away
                    if (PoseBlocked(item, candidates[c], center, half))
                    {
                        continue;
                    }

                    // stays close to its anchor, a chair by its table
                    if (!string.IsNullOrEmpty(item.data.anchor))
                    {
                        Item anchorItem = null;
                        for (int k = 0; k < placed.Count; k++)
                        {
                            if (placed[k].data.label == item.data.anchor)
                            {
                                anchorItem = placed[k];
                            }
                        }

                        if (anchorItem != null)
                        {
                            Vector2 anchorCenter;
                            Vector2 anchorHalf;
                            GetRect(anchorItem, anchorItem.data.poses[anchorItem.pose], out anchorCenter, out anchorHalf);
                            if (Vector2.Distance(center, anchorCenter) > item.data.anchorDistance)
                            {
                                continue;
                            }
                        }
                    }
                }

                bool clash = false;
                int neighbors = 0;
                for (int k = 0; k < placed.Count && !clash; k++)
                {
                    Vector2 otherCenter;
                    Vector2 otherHalf;
                    GetRect(placed[k], placed[k].data.poses[placed[k].pose], out otherCenter, out otherHalf);

                    if (Mathf.Abs(center.x - otherCenter.x) < half.x + otherHalf.x + layout.pieceGap
                        && Mathf.Abs(center.y - otherCenter.y) < half.y + otherHalf.y + layout.pieceGap)
                    {
                        clash = true;
                    }

                    // same room and close counts as a neighbor
                    if (placed[k].data.room == item.data.room && Vector2.Distance(center, otherCenter) < layout.spreadRadius)
                    {
                        neighbors++;
                    }
                }

                // too crowded around this spot
                if (!item.locked && layout.spreadMax > 0 && neighbors >= layout.spreadMax)
                {
                    clash = true;
                }

                if (!clash)
                {
                    item.pose = candidates[c];
                    found = true;
                }
            }

            if (!found)
            {
                _failedItem = item;
                return false;
            }

            placed.Add(item);
        }

        return true;
    }

    // 0 for a piece with no anchor, 1 when its anchor has none, 2 when its anchor has one too
    private static int AnchorDepth(List<Item> items, Item item)
    {
        int depth = 0;
        Item current = item;
        while (current != null && !string.IsNullOrEmpty(current.data.anchor) && depth < 5)
        {
            depth++;
            Item next = null;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].data.label == current.data.anchor)
                {
                    next = items[i];
                }
            }

            current = next;
        }

        return depth;
    }

    // colliders that belong to the movable pieces, they do not count as blockers
    private static HashSet<Collider> _ownColliders = new HashSet<Collider>();

    // answers already known, per piece and pose, 0 unknown, 1 free, -1 blocked
    private static Dictionary<Item, sbyte[]> _poseCache = new Dictionary<Item, sbyte[]>();

    // call before a new set of layouts, the pieces are at their original places then
    public static void ClearCache(List<Item> items)
    {
        _poseCache.Clear();
        _ownColliders.Clear();

        for (int i = 0; i < items.Count; i++)
        {
            Collider[] cols = items[i].root.GetComponentsInChildren<Collider>();
            for (int c = 0; c < cols.Length; c++)
            {
                _ownColliders.Add(cols[c]);
            }

            for (int f = 0; f < items[i].followers.Count; f++)
            {
                Collider[] fcols = items[i].followers[f].GetComponentsInChildren<Collider>();
                for (int c = 0; c < fcols.Length; c++)
                {
                    _ownColliders.Add(fcols[c]);
                }
            }
        }
    }

    // true when a wall or a fixed piece of furniture sits inside the piece at this pose
    private static bool PoseBlocked(Item item, int poseIndex, Vector2 center, Vector2 half)
    {
        // the original place is always fine
        if (poseIndex == 0)
        {
            return false;
        }

        sbyte[] known;
        if (!_poseCache.TryGetValue(item, out known))
        {
            known = new sbyte[item.data.poses.Length];
            _poseCache[item] = known;
        }

        if (known[poseIndex] != 0)
        {
            return known[poseIndex] < 0;
        }

        bool blocked = false;
        float height = item.topY - item.bottomY;

        // flat pieces have nothing to hit
        if (height >= 0.12f)
        {
            float low = item.bottomY + 0.06f;
            float high = item.topY - 0.03f;
            Vector3 boxCenter = new Vector3(center.x, (low + high) * 0.5f, center.y);
            Vector3 boxHalf = new Vector3(Mathf.Max(0.02f, half.x - 0.04f), Mathf.Max(0.02f, (high - low) * 0.5f), Mathf.Max(0.02f, half.y - 0.04f));

            Collider[] hits = Physics.OverlapBox(boxCenter, boxHalf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hits.Length && !blocked; h++)
            {
                if (_ownColliders.Contains(hits[h]))
                {
                    continue;
                }

                if (hits[h].GetComponentInParent<Collectible>() != null || hits[h].GetComponentInParent<NavMeshAgent>() != null || hits[h].GetComponentInParent<CharacterController>() != null)
                {
                    continue;
                }

                blocked = true;
            }
        }

        known[poseIndex] = (sbyte)(blocked ? -1 : 1);
        return blocked;
    }

    // footprint on the floor for a pose, turns are multiples of 90 so the box stays square to the axes
    private static void GetRect(Item item, Vector3 pose, out Vector2 center, out Vector2 half)
    {
        center = new Vector2(pose.x, pose.y);
        bool quarter = Mathf.RoundToInt(pose.z / 90f) % 2 != 0;
        half = quarter ? new Vector2(item.half.y, item.half.x) : item.half;
    }

    // true when the box touches a keep clear zone
    private static bool HitsReserved(FurnitureLayout layout, Vector2 center, Vector2 half)
    {
        if (layout.reserved == null)
        {
            return false;
        }

        for (int r = 0; r < layout.reserved.Length; r++)
        {
            Vector4 zone = layout.reserved[r];
            if (center.x + half.x > zone.x && center.x - half.x < zone.z && center.y + half.y > zone.y && center.y - half.y < zone.w)
            {
                return true;
            }
        }

        return false;
    }

    // moves a piece so its footprint middle lands on the pose
    private static void Place(Item item, Vector3 pose)
    {
        Quaternion turn = Quaternion.Euler(0f, pose.z, 0f);
        Vector3 rotated = turn * new Vector3(item.offset.x, 0f, item.offset.y);
        item.root.position = new Vector3(pose.x - rotated.x, item.startPos.y, pose.y - rotated.z);
        item.root.rotation = turn * item.startRot;

        // riders keep their place relative to the root
        Quaternion turnOnly = item.root.rotation * Quaternion.Inverse(item.startRot);
        for (int f = 0; f < item.followers.Count; f++)
        {
            Vector3 rel = item.followerPos[f] - item.startPos;
            item.followers[f].position = item.root.position + turnOnly * rel;
            item.followers[f].rotation = turnOnly * item.followerRot[f];
        }
    }

    // puts every piece back where it was found
    public static void Restore(List<Item> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            items[i].root.position = items[i].startPos;
            items[i].root.rotation = items[i].startRot;
            items[i].pose = 0;
            for (int f = 0; f < items[i].followers.Count; f++)
            {
                items[i].followers[f].position = items[i].followerPos[f];
                items[i].followers[f].rotation = items[i].followerRot[f];
            }
        }

        Physics.SyncTransforms();
    }

    // footprint where the piece is right now
    private static void CurrentRect(Item item, out Vector2 center, out Vector2 half)
    {
        Quaternion turn = item.root.rotation * Quaternion.Inverse(item.startRot);
        Vector3 rotated = turn * new Vector3(item.offset.x, 0f, item.offset.y);
        center = new Vector2(item.root.position.x + rotated.x, item.root.position.z + rotated.z);

        bool quarter = Mathf.RoundToInt(turn.eulerAngles.y / 90f) % 2 != 0;
        half = quarter ? new Vector2(item.half.y, item.half.x) : item.half;
    }

    // true when no other solid thing sits inside any moved piece
    // walls, other fixed furniture and the floor count, other moved pieces and characters do not
    private static bool PhysicsClear(List<Item> items, out string why, out Item bad)
    {
        HashSet<Collider> own = new HashSet<Collider>();
        for (int i = 0; i < items.Count; i++)
        {
            Collider[] cols = items[i].root.GetComponentsInChildren<Collider>();
            for (int c = 0; c < cols.Length; c++)
            {
                own.Add(cols[c]);
            }

            for (int f = 0; f < items[i].followers.Count; f++)
            {
                Collider[] fcols = items[i].followers[f].GetComponentsInChildren<Collider>();
                for (int c = 0; c < fcols.Length; c++)
                {
                    own.Add(fcols[c]);
                }
            }
        }

        for (int i = 0; i < items.Count; i++)
        {
            float height = items[i].topY - items[i].bottomY;

            // pieces kept at their original place are not checked
            if (items[i].locked)
            {
                continue;
            }

            // flat pieces such as rugs have nothing to check
            if (height < 0.12f)
            {
                continue;
            }

            Vector2 center;
            Vector2 half;
            CurrentRect(items[i], out center, out half);

            // box shrunk so walls and floor under or beside the piece do not count
            float low = items[i].bottomY + 0.06f;
            float high = items[i].topY - 0.03f;
            Vector3 boxCenter = new Vector3(center.x, (low + high) * 0.5f, center.y);
            Vector3 boxHalf = new Vector3(Mathf.Max(0.02f, half.x - 0.04f), Mathf.Max(0.02f, (high - low) * 0.5f), Mathf.Max(0.02f, half.y - 0.04f));

            Collider[] hits = Physics.OverlapBox(boxCenter, boxHalf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hits.Length; h++)
            {
                if (own.Contains(hits[h]))
                {
                    continue;
                }

                // hand placed toys are moved by ToyRandomizer afterwards
                if (hits[h].GetComponentInParent<Collectible>() != null)
                {
                    continue;
                }

                // characters walk around, they are not part of the layout
                if (hits[h].GetComponentInParent<NavMeshAgent>() != null || hits[h].GetComponentInParent<CharacterController>() != null)
                {
                    continue;
                }

                why = items[i].data.label + " hits " + hits[h].name;
                bad = items[i];
                return false;
            }
        }

        why = "";
        bad = null;
        return true;
    }

    // one carving obstacle per piece, at the place it ended up
    private static void AddObstacles(List<Item> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            Vector2 center;
            Vector2 half;
            CurrentRect(items[i], out center, out half);

            float height = Mathf.Max(0.3f, items[i].topY - items[i].bottomY);
            float bottom = items[i].bottomY;

            // turned or tipped pieces use the box they really fill
            if (items[i].hasBounds)
            {
                center = new Vector2(items[i].bounds.center.x, items[i].bounds.center.z);
                half = new Vector2(items[i].bounds.extents.x, items[i].bounds.extents.z);
                height = Mathf.Max(0.3f, items[i].bounds.size.y);
                bottom = items[i].bounds.min.y;
            }

            GameObject holder = new GameObject("FurnitureObstacle_" + items[i].data.label);
            holder.transform.position = new Vector3(center.x, bottom, center.y);

            NavMeshObstacle obstacle = holder.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, height * 0.5f, 0f);
            obstacle.size = new Vector3(half.x * 2f, height, half.y * 2f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }
    }

    // saved transform of a piece and its riders, so a try can be undone
    private struct Saved
    {
        public Vector3 position;
        public Quaternion rotation;
    }

    // nightmare mode, some pieces turn a little and a few small ones fall over
    // checks are loose on purpose, a piece only goes back when it would sit inside something solid or in a keep clear zone
    private static void Nightmare(FurnitureLayout layout, List<Item> items, System.Random rng)
    {
        int tipped = 0;
        int turned = 0;
        string fell = "";

        // 3 or 4 pieces may fall over
        int maxTipped = 3 + rng.Next(2);

        List<Item> order = new List<Item>(items);
        Shuffle(order, rng);

        for (int i = 0; i < order.Count; i++)
        {
            Item item = order[i];

            // pieces kept at their place stay
            if (item.locked)
            {
                continue;
            }

            Bounds box;
            if (!GetBox(item, out box))
            {
                continue;
            }

            // flat pieces such as rugs stay
            if (box.size.y < 0.2f)
            {
                continue;
            }

            // small piece standing on the floor, no riders, can fall over
            bool small = box.size.y < 1.1f && Mathf.Max(box.size.x, box.size.z) < 0.9f && item.followers.Count == 0 && box.min.y < item.bottomY + 0.1f;
            if (small && tipped < maxTipped && rng.NextDouble() < 0.6)
            {
                if (TryTip(layout, item, rng))
                {
                    tipped++;
                    fell += item.data.label + " ";
                    continue;
                }
            }

            // most others turn a bit
            if (rng.NextDouble() < 0.7)
            {
                if (TryTurn(layout, item, rng))
                {
                    turned++;
                }
            }
        }

        Physics.SyncTransforms();
        Debug.Log("FurnitureRandomizer nightmare: turned " + turned + ", fell over " + tipped + ": " + fell);
    }

    // turns a piece and its riders around a point
    private static void Spin(Item item, Vector3 pivot, Vector3 axis, float angle)
    {
        item.root.RotateAround(pivot, axis, angle);
        for (int f = 0; f < item.followers.Count; f++)
        {
            item.followers[f].RotateAround(pivot, axis, angle);
        }
    }

    // saves the transforms of a piece and its riders
    private static Saved[] Save(Item item)
    {
        Saved[] saved = new Saved[item.followers.Count + 1];
        saved[0].position = item.root.position;
        saved[0].rotation = item.root.rotation;
        for (int f = 0; f < item.followers.Count; f++)
        {
            saved[f + 1].position = item.followers[f].position;
            saved[f + 1].rotation = item.followers[f].rotation;
        }

        return saved;
    }

    // puts a piece and its riders back from a save
    private static void Load(Item item, Saved[] saved)
    {
        item.root.position = saved[0].position;
        item.root.rotation = saved[0].rotation;
        for (int f = 0; f < item.followers.Count; f++)
        {
            item.followers[f].position = saved[f + 1].position;
            item.followers[f].rotation = saved[f + 1].rotation;
        }

        item.hasBounds = false;
    }

    // box around the piece and its riders, from the renderers
    private static bool GetBox(Item item, out Bounds box)
    {
        box = new Bounds();
        bool found = false;

        Renderer[] parts = item.root.GetComponentsInChildren<Renderer>();
        for (int r = 0; r < parts.Length; r++)
        {
            if (!found)
            {
                box = parts[r].bounds;
                found = true;
            }
            else
            {
                box.Encapsulate(parts[r].bounds);
            }
        }

        for (int f = 0; f < item.followers.Count; f++)
        {
            Renderer[] riderParts = item.followers[f].GetComponentsInChildren<Renderer>();
            for (int r = 0; r < riderParts.Length; r++)
            {
                if (!found)
                {
                    box = riderParts[r].bounds;
                    found = true;
                }
                else
                {
                    box.Encapsulate(riderParts[r].bounds);
                }
            }
        }

        return found;
    }

    // true when nothing solid sits inside the box and it stays out of keep clear zones
    private static bool LooseClear(FurnitureLayout layout, Item item, Bounds box)
    {
        Vector2 center = new Vector2(box.center.x, box.center.z);
        Vector2 half = new Vector2(box.extents.x, box.extents.z);
        if (HitsReserved(layout, center, half))
        {
            return false;
        }

        // box shrunk so the floor and walls beside it do not count
        float low = box.min.y + 0.06f;
        float high = box.max.y - 0.03f;
        if (high <= low)
        {
            return true;
        }

        Vector3 boxCenter = new Vector3(box.center.x, (low + high) * 0.5f, box.center.z);
        Vector3 boxHalf = new Vector3(Mathf.Max(0.02f, box.extents.x - 0.04f), (high - low) * 0.5f, Mathf.Max(0.02f, box.extents.z - 0.04f));

        // colliders of this piece and its riders do not count
        HashSet<Collider> own = new HashSet<Collider>(item.root.GetComponentsInChildren<Collider>());
        for (int f = 0; f < item.followers.Count; f++)
        {
            Collider[] riderCols = item.followers[f].GetComponentsInChildren<Collider>();
            for (int c = 0; c < riderCols.Length; c++)
            {
                own.Add(riderCols[c]);
            }
        }

        Physics.SyncTransforms();
        Collider[] hits = Physics.OverlapBox(boxCenter, boxHalf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        for (int h = 0; h < hits.Length; h++)
        {
            if (own.Contains(hits[h]))
            {
                continue;
            }

            if (hits[h].GetComponentInParent<Collectible>() != null)
            {
                continue;
            }

            if (hits[h].GetComponentInParent<NavMeshAgent>() != null || hits[h].GetComponentInParent<CharacterController>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    // turns a piece 12 to 40 degrees off the wall, smaller turns if the big one does not fit
    private static bool TryTurn(FurnitureLayout layout, Item item, System.Random rng)
    {
        Vector2 center;
        Vector2 half;
        CurrentRect(item, out center, out half);
        Vector3 pivot = new Vector3(center.x, item.bottomY, center.y);

        // random side and size
        float sign = rng.Next(2) == 0 ? -1f : 1f;
        float angle = sign * (12f + (float)rng.NextDouble() * 28f);
        float[] scales = { 1f, 0.6f, 0.35f };

        Saved[] before = Save(item);
        for (int s = 0; s < scales.Length; s++)
        {
            Spin(item, pivot, Vector3.up, angle * scales[s]);

            Bounds box;
            if (GetBox(item, out box) && LooseClear(layout, item, box))
            {
                item.hasBounds = true;
                item.bounds = box;
                return true;
            }

            Load(item, before);
        }

        return false;
    }

    // lays a small piece on its side, tries all four directions in random order
    private static bool TryTip(FurnitureLayout layout, Item item, System.Random rng)
    {
        Vector2 center;
        Vector2 half;
        CurrentRect(item, out center, out half);
        Vector3 pivot = new Vector3(center.x, item.bottomY, center.y);

        List<Vector3> axes = new List<Vector3>();
        axes.Add(Vector3.right);
        axes.Add(Vector3.left);
        axes.Add(Vector3.forward);
        axes.Add(Vector3.back);
        Shuffle(axes, rng);

        Saved[] before = Save(item);
        for (int a = 0; a < axes.Count; a++)
        {
            Spin(item, pivot, axes[a], 90f);

            // set the lowest point back on the floor
            Bounds box;
            if (!GetBox(item, out box))
            {
                Load(item, before);
                continue;
            }

            float drop = item.bottomY - box.min.y;
            item.root.position += Vector3.up * drop;
            for (int f = 0; f < item.followers.Count; f++)
            {
                item.followers[f].position += Vector3.up * drop;
            }

            if (GetBox(item, out box) && LooseClear(layout, item, box))
            {
                item.hasBounds = true;
                item.bounds = box;
                return true;
            }

            Load(item, before);
        }

        return false;
    }

    // counts a failure reason
    private static void Count(Dictionary<string, int> reasons, string why)
    {
        if (reasons.ContainsKey(why))
        {
            reasons[why]++;
        }
        else
        {
            reasons[why] = 1;
        }
    }

    // reasons as one line, most common first
    private static string Describe(Dictionary<string, int> reasons)
    {
        if (reasons.Count == 0)
        {
            return "none";
        }

        List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>(reasons);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));

        StringBuilder text = new StringBuilder();
        for (int i = 0; i < list.Count && i < 6; i++)
        {
            if (i > 0)
            {
                text.Append("; ");
            }

            text.Append(list[i].Key + " x" + list[i].Value);
        }

        return text.ToString();
    }

    // random order, same seed gives the same order
    private static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }
}
