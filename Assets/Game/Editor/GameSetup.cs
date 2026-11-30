using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// menu Tools > Game > Add Game Rules and Win Zone
// adds GameRules and WinZone to the open scene, safe to run twice
public static class GameSetup
{
    [MenuItem("Tools/Game/Add Game Rules and Win Zone")]
    public static void AddAll()
    {
        // GameRules object holds the floor timer and manager
        GameObject rules = null;
        FloorTimer existingTimer = Object.FindAnyObjectByType<FloorTimer>();
        if (existingTimer != null)
        {
            rules = existingTimer.gameObject;
        }

        if (rules == null)
        {
            rules = new GameObject("GameRules");
            Undo.RegisterCreatedObjectUndo(rules, "Create GameRules");
            rules.AddComponent<FloorTimer>();
        }

        if (rules.GetComponent<GameManager>() == null)
        {
            Undo.AddComponent<GameManager>(rules);
        }

        // chase lighting lives on the same object
        if (rules.GetComponent<ChaseAtmosphere>() == null)
        {
            Undo.AddComponent<ChaseAtmosphere>(rules);
        }

        // WinZone covers the bedroom, x 16.5 to 21.5 and z 0.5 to 5.5
        WinZone existingZone = Object.FindAnyObjectByType<WinZone>();
        if (existingZone == null)
        {
            GameObject zone = new GameObject("WinZone");
            Undo.RegisterCreatedObjectUndo(zone, "Create WinZone");
            zone.transform.position = new Vector3(19f, 1.5f, 3f);

            BoxCollider box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(5f, 3f, 5f);

            zone.AddComponent<WinZone>();
        }

        // FallZone is a big flat trigger under the whole house
        FallZone existingFall = Object.FindAnyObjectByType<FallZone>();
        if (existingFall == null)
        {
            GameObject fall = new GameObject("FallZone");
            Undo.RegisterCreatedObjectUndo(fall, "Create FallZone");
            fall.transform.position = new Vector3(10f, -3f, 8f);

            BoxCollider fallBox = fall.AddComponent<BoxCollider>();
            fallBox.isTrigger = true;
            fallBox.size = new Vector3(80f, 1f, 80f);

            fall.AddComponent<FallZone>();
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("GameSetup: GameRules and WinZone ready, save the scene");
    }

    // menu Tools > Game > Add Collectible Manager
    // puts the toy rules on GameRules, safe to run twice
    [MenuItem("Tools/Game/Add Collectible Manager")]
    public static void AddCollectibleManager()
    {
        // GameRules is the object that holds the floor timer
        FloorTimer timer = Object.FindAnyObjectByType<FloorTimer>();
        if (timer == null)
        {
            Debug.LogWarning("GameSetup: no GameRules found, run Add Game Rules and Win Zone first");
            return;
        }

        GameObject rules = timer.gameObject;
        if (rules.GetComponent<CollectibleManager>() == null)
        {
            Undo.AddComponent<CollectibleManager>(rules);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("GameSetup: CollectibleManager ready, save the scene");
    }

    // menu Tools > Game > Make Selected Into Collectibles
    // select toy objects in the Hierarchy first
    [MenuItem("Tools/Game/Make Selected Into Collectibles")]
    public static void MakeSelectedCollectibles()
    {
        int count = 0;

        foreach (GameObject toy in Selection.gameObjects)
        {
            // add the pickup script once
            if (toy.GetComponent<Collectible>() == null)
            {
                Undo.AddComponent<Collectible>(toy);
            }

            // find the visible size of the toy, so the pickup area fits it
            Renderer[] renderers = toy.GetComponentsInChildren<Renderer>();
            Bounds bounds = new Bounds(toy.transform.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            // trigger sphere centered on the toy, at least 0.25 wide so it is easy to grab
            SphereCollider sphere = toy.GetComponent<SphereCollider>();
            if (sphere == null)
            {
                sphere = Undo.AddComponent<SphereCollider>(toy);
            }

            sphere.isTrigger = true;
            sphere.center = toy.transform.InverseTransformPoint(bounds.center);

            // radius is in local units, so divide by the toy scale
            float scale = Mathf.Max(toy.transform.lossyScale.x, 0.0001f);
            sphere.radius = Mathf.Max(bounds.extents.magnitude, 0.25f) / scale;

            count++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("GameSetup: " + count + " collectible(s) ready, save the scene");
    }

    // menu Tools > Game > Add Deposit Zone
    // makes a trigger box, drag it onto the bed afterward
    [MenuItem("Tools/Game/Add Deposit Zone")]
    public static void AddDepositZone()
    {
        if (Object.FindAnyObjectByType<DepositZone>() != null)
        {
            Debug.Log("GameSetup: a DepositZone already exists");
            return;
        }

        GameObject zone = new GameObject("DepositZone");
        Undo.RegisterCreatedObjectUndo(zone, "Create DepositZone");

        // starts in the bedroom, move it onto the bed
        zone.transform.position = new Vector3(18f, 0.6f, 3f);

        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.5f, 1f, 1.5f);

        zone.AddComponent<DepositZone>();

        Selection.activeGameObject = zone;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("GameSetup: DepositZone made, move it onto the bed and save the scene");
    }
}
