using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// menu items under Tools > Furniture
public static class FurnitureTools
{
    // makes many layouts in the open scene and reports how often they work
    [MenuItem("Tools/Furniture/Test 200 Random Layouts")]
    private static void TestLayouts()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Furniture test: stop Play mode first");
            return;
        }

        Debug.Log(FurnitureRandomizer.Test(200));
    }

    // step 1 of the NavMesh bake, hides movable furniture and characters
    [MenuItem("Tools/Furniture/1 - Hide Furniture And Characters For NavMesh Bake")]
    private static void HideForBake()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Furniture bake: stop Play mode first");
            return;
        }

        FurnitureLayout layout = Resources.Load<FurnitureLayout>("FurnitureLayout");
        if (layout == null)
        {
            Debug.LogWarning("Furniture bake: no FurnitureLayout asset found");
            return;
        }

        List<GameObject> targets = new List<GameObject>();

        // movable pieces
        List<FurnitureRandomizer.Item> items = FurnitureRandomizer.Resolve(layout, Object.FindObjectsByType<Transform>());
        for (int i = 0; i < items.Count; i++)
        {
            targets.Add(items[i].root.gameObject);

            // riders too
            for (int f = 0; f < items[i].followers.Count; f++)
            {
                targets.Add(items[i].followers[f].gameObject);
            }
        }

        // characters
        ToyTroubles.Player.BearController[] bears = Object.FindObjectsByType<ToyTroubles.Player.BearController>();
        for (int i = 0; i < bears.Length; i++)
        {
            targets.Add(bears[i].gameObject);
        }

        CatEnemy[] cats = Object.FindObjectsByType<CatEnemy>();
        for (int i = 0; i < cats.Length; i++)
        {
            targets.Add(cats[i].gameObject);
        }

        VacuumEnemy[] vacuums = Object.FindObjectsByType<VacuumEnemy>();
        for (int i = 0; i < vacuums.Length; i++)
        {
            targets.Add(vacuums[i].gameObject);
        }

        int hidden = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            GameObject target = targets[i];
            if (!target.activeSelf)
            {
                continue;
            }

            // marker first, it stays on the object while it is off
            if (target.GetComponent<BakeHiddenMarker>() == null)
            {
                target.AddComponent<BakeHiddenMarker>();
            }

            target.SetActive(false);
            hidden++;
        }

        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("Furniture bake: hid " + hidden + " objects. Now bake the NavMesh, then run step 2.");
    }

    // step 2 of the NavMesh bake, shows everything step 1 hid
    [MenuItem("Tools/Furniture/2 - Show Furniture And Characters After NavMesh Bake")]
    private static void ShowAfterBake()
    {
        BakeHiddenMarker[] markers = Resources.FindObjectsOfTypeAll<BakeHiddenMarker>();
        int shown = 0;

        for (int i = 0; i < markers.Length; i++)
        {
            // skips assets, only scene objects count
            if (!markers[i].gameObject.scene.IsValid())
            {
                continue;
            }

            GameObject target = markers[i].gameObject;
            Object.DestroyImmediate(markers[i]);
            target.SetActive(true);
            shown++;
        }

        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("Furniture bake: showed " + shown + " objects again.");
    }

    // draws all places in the Scene view
    [MenuItem("Tools/Furniture/Show Places In Scene View")]
    private static void ShowPlaces()
    {
        FurnitureDebugView existing = Object.FindAnyObjectByType<FurnitureDebugView>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            return;
        }

        GameObject holder = new GameObject("FurnitureDebugView");

        // never saved into the scene
        holder.hideFlags = HideFlags.DontSave;
        holder.AddComponent<FurnitureDebugView>();
        Selection.activeGameObject = holder;
    }

    // removes the Scene view drawing
    [MenuItem("Tools/Furniture/Hide Places In Scene View")]
    private static void HidePlaces()
    {
        FurnitureDebugView[] views = Object.FindObjectsByType<FurnitureDebugView>();
        for (int i = 0; i < views.Length; i++)
        {
            Object.DestroyImmediate(views[i].gameObject);
        }
    }
}
