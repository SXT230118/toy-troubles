using UnityEditor;
using UnityEngine;

public static class RemoveMissing
{
    [MenuItem("Tools/Remove Missing Scripts From Selection")]
    static void Run()
    {
        int removed = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            }
        }
        Debug.Log("Removed " + removed + " missing script(s)");
    }
}