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
}
