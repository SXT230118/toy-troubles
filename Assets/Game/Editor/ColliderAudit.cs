using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Tools > Furniture > Audit Colliders
// compares the box around each prop's models with the box around its colliders
// logs the worst mismatches and selects them in the scene, changes nothing
public static class ColliderAudit
{
    // props bigger than this on any side are treated as a container, not a prop
    private const float MaxPropSize = 4f;

    // smallest gap that counts, meters, and the share of the prop size that also counts
    private const float MinGap = 0.04f;
    private const float GapShare = 0.12f;

    // one prop with its numbers
    private class Finding
    {
        public Transform root;
        public string text;
        public float worst;
    }

    // box around every visible model under a transform, false when there is none
    private static bool GetModelBox(Transform root, out Bounds box)
    {
        box = new Bounds();
        bool found = false;

        Renderer[] parts = root.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < parts.Length; i++)
        {
            // particles, trails and lines are not models
            if (parts[i] is ParticleSystemRenderer || parts[i] is TrailRenderer || parts[i] is LineRenderer)
            {
                continue;
            }

            if (!found)
            {
                box = parts[i].bounds;
                found = true;
            }
            else
            {
                box.Encapsulate(parts[i].bounds);
            }
        }

        return found;
    }

    // box around every solid collider under a transform, false when there is none
    private static bool GetColliderBox(Transform root, out Bounds box, out int count, out int convexCount)
    {
        box = new Bounds();
        count = 0;
        convexCount = 0;
        bool found = false;

        Collider[] cols = root.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
        {
            // triggers are zones, not solid
            if (cols[i].isTrigger)
            {
                continue;
            }

            count++;
            MeshCollider mesh = cols[i] as MeshCollider;
            if (mesh != null && mesh.convex)
            {
                convexCount++;
            }

            if (!found)
            {
                box = cols[i].bounds;
                found = true;
            }
            else
            {
                box.Encapsulate(cols[i].bounds);
            }
        }

        return found;
    }

    // fences, baseboards, wallpaper, lights and thin trim, nothing the bear walks into
    private static bool IsDecor(Transform t, Bounds model)
    {
        string path = HierarchyPath(t).ToLower();
        string[] words = { "outside", "decor", "baseboard", "wallpaper", "lighting", "ceiling", "trim", "curtain" };
        for (int i = 0; i < words.Length; i++)
        {
            if (path.Contains(words[i]))
            {
                return true;
            }
        }

        // thin things such as pickets and trim
        float thinSide = Mathf.Min(model.size.x, model.size.z);
        if (thinSide < 0.1f)
        {
            return true;
        }

        // hanging above anything the bear can reach
        if (model.min.y > 2f)
        {
            return true;
        }

        return false;
    }

    // characters, toys and obstacle holders are not furniture
    private static bool Skip(Transform t)
    {
        if (!t.gameObject.activeInHierarchy)
        {
            return true;
        }

        if (t.GetComponentInParent<Collectible>() != null)
        {
            return true;
        }

        if (t.GetComponentInParent<NavMeshAgent>() != null || t.GetComponentInParent<CharacterController>() != null)
        {
            return true;
        }

        if (t.name.StartsWith("FurnitureObstacle_"))
        {
            return true;
        }

        return false;
    }

    // true when the transform is small enough to be one prop and has models
    private static bool IsProp(Transform t, Dictionary<Transform, bool> cache)
    {
        bool known;
        if (cache.TryGetValue(t, out known))
        {
            return known;
        }

        bool result = false;
        Bounds box;
        if (!Skip(t) && GetModelBox(t, out box))
        {
            result = box.size.x <= MaxPropSize && box.size.y <= MaxPropSize && box.size.z <= MaxPropSize;
        }

        cache[t] = result;
        return result;
    }

    // gap on one side, positive means the colliders stick out past the models
    private static float Gap(float colliderEdge, float modelEdge, bool upperSide)
    {
        if (upperSide)
        {
            return colliderEdge - modelEdge;
        }

        return modelEdge - colliderEdge;
    }

    [MenuItem("Tools/Furniture/Audit Colliders")]
    private static void Audit()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Collider audit: stop Play mode first, the layout moves things in Play mode");
            return;
        }

        Dictionary<Transform, bool> cache = new Dictionary<Transform, bool>();
        List<Finding> findings = new List<Finding>();
        int checkedProps = 0;
        int fine = 0;
        int decorSkipped = 0;

        Transform[] all = Object.FindObjectsByType<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (!IsProp(t, cache))
            {
                continue;
            }

            // only the top prop of a group, its children are part of it
            if (t.parent != null && IsProp(t.parent, cache))
            {
                continue;
            }

            Bounds model;
            GetModelBox(t, out model);

            // very flat things such as rugs and decals need no collider
            if (model.size.y < 0.03f)
            {
                continue;
            }

            checkedProps++;

            Bounds solid;
            int count;
            int convex;
            if (!GetColliderBox(t, out solid, out count, out convex))
            {
                // decor the bear cannot touch or stand on does not need a collider
                if (IsDecor(t, model))
                {
                    decorSkipped++;
                    continue;
                }

                Finding none = new Finding();
                none.root = t;

                // listed after the real mismatches
                none.worst = 0.001f;
                none.text = "NO COLLIDER  " + HierarchyPath(t) + "  size " + model.size.x.ToString("0.00") + " x " + model.size.y.ToString("0.00") + " x " + model.size.z.ToString("0.00");
                findings.Add(none);
                continue;
            }

            // gaps per side in meters, x and z both sides, y bottom and top
            float[] gaps = new float[6];
            string[] names = { "left", "right", "back", "front", "bottom", "top" };
            gaps[0] = Gap(solid.min.x, model.min.x, false);
            gaps[1] = Gap(solid.max.x, model.max.x, true);
            gaps[2] = Gap(solid.min.z, model.min.z, false);
            gaps[3] = Gap(solid.max.z, model.max.z, true);
            gaps[4] = Gap(solid.min.y, model.min.y, false);
            gaps[5] = Gap(solid.max.y, model.max.y, true);

            float[] sizes = { model.size.x, model.size.x, model.size.z, model.size.z, model.size.y, model.size.y };

            float worst = 0f;
            StringBuilder detail = new StringBuilder();
            for (int g = 0; g < 6; g++)
            {
                float allowed = Mathf.Max(MinGap, sizes[g] * GapShare);
                if (Mathf.Abs(gaps[g]) <= allowed)
                {
                    continue;
                }

                string kind = gaps[g] > 0f ? "sticks out" : "stops short";
                detail.Append(names[g] + " " + kind + " " + Mathf.Abs(gaps[g]).ToString("0.00") + " m; ");
                worst = Mathf.Max(worst, Mathf.Abs(gaps[g]));
            }

            if (worst <= 0f)
            {
                fine++;
                continue;
            }

            Finding f = new Finding();
            f.root = t;
            f.worst = worst;
            f.text = "MISMATCH  " + HierarchyPath(t) + "  " + detail + "(" + count + " colliders" + (convex > 0 ? ", " + convex + " convex" : "") + ")";
            findings.Add(f);
        }

        findings.Sort((a, b) => b.worst.CompareTo(a.worst));

        // full list in a text file next to the Assets folder
        StringBuilder report = new StringBuilder();
        for (int i = 0; i < findings.Count; i++)
        {
            report.AppendLine(findings[i].text);
        }

        string reportPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "ColliderAudit.txt"));
        System.IO.File.WriteAllText(reportPath, report.ToString());

        // worst few as clickable warnings, the rest are in the file
        int shown = Mathf.Min(findings.Count, 25);
        for (int i = 0; i < shown; i++)
        {
            Debug.LogWarning(findings[i].text, findings[i].root);
        }

        // flagged props selected so the scene view highlights them
        List<Object> picked = new List<Object>();
        for (int i = 0; i < findings.Count; i++)
        {
            picked.Add(findings[i].root.gameObject);
        }

        Selection.objects = picked.ToArray();

        Debug.Log("Collider audit: " + checkedProps + " props checked, " + fine + " line up, " + findings.Count + " flagged, " + decorSkipped + " decor pieces skipped. Full list written to " + reportPath + ". Flagged props are selected in the Hierarchy");
    }

    // lists every collider near the selected object, with its box, so an invisible one can be found by position
    // select the object in the Hierarchy, then Tools > Furniture > List Colliders Near Selected
    // report goes to ColliderNear.txt next to the Assets folder
    [MenuItem("Tools/Furniture/List Colliders Near Selected")]
    private static void ListNear()
    {
        if (Selection.activeTransform == null)
        {
            Debug.LogWarning("List colliders: select an object in the Hierarchy first");
            return;
        }

        // area is the selected object's models, grown by 1.5 m sideways and from just under the floor to 3 m up
        Bounds around;
        if (!GetModelBox(Selection.activeTransform, out around))
        {
            around = new Bounds(Selection.activeTransform.position, Vector3.one);
        }

        Vector3 center = new Vector3(around.center.x, 1.4f, around.center.z);
        Vector3 half = new Vector3(around.extents.x + 1.5f, 1.6f, around.extents.z + 1.5f);

        Physics.SyncTransforms();
        Collider[] hits = Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);

        StringBuilder report = new StringBuilder();
        report.AppendLine("selected: " + HierarchyPath(Selection.activeTransform) + "  models min " + around.min.ToString("0.00") + " max " + around.max.ToString("0.00"));
        report.AppendLine("area center " + center.ToString("0.00") + " half " + half.ToString("0.00"));
        report.AppendLine("colliders found: " + hits.Length);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            MeshCollider mesh = c as MeshCollider;
            string kind = c.GetType().Name;
            if (mesh != null && mesh.convex)
            {
                kind += " convex";
            }

            if (c.isTrigger)
            {
                kind += " TRIGGER";
            }

            report.AppendLine(HierarchyPath(c.transform) + "  [" + kind + (c.enabled ? "" : " DISABLED") + "]  min " + c.bounds.min.ToString("0.00") + " max " + c.bounds.max.ToString("0.00"));
        }

        string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "ColliderNear.txt"));
        System.IO.File.WriteAllText(path, report.ToString());
        Debug.Log("List colliders: " + hits.Length + " colliders near " + Selection.activeTransform.name + ", written to " + path);
    }

    // hierarchy path of a transform, shortened to the last four names
    private static string HierarchyPath(Transform t)
    {
        string path = t.name;
        Transform up = t.parent;
        int depth = 0;
        while (up != null && depth < 3)
        {
            path = up.name + "/" + path;
            up = up.parent;
            depth++;
        }

        return path;
    }
}
