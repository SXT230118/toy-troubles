// Editor only: when "Tools > Toy Troubles > Play From Title Screen" is ticked, pressing Play always starts on
// the title screen, whatever scene is open. Off by default; the setting is saved per computer, so it
// doesn't change anything for the rest of the team. Builds always start on the title screen anyway.
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class PlayFromTitle
{
    const string MenuPath = "Tools/Toy Troubles/Play From Title Screen";
    const string PrefKey = "ToyTroubles.PlayFromTitle";
    const string TitlePath = "Assets/ui/scenes/titleScreen.unity";

    static PlayFromTitle() => EditorApplication.delayCall += Apply;

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        EditorPrefs.SetBool(PrefKey, !EditorPrefs.GetBool(PrefKey, false));
        Apply();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PrefKey, false));
        return true;
    }

    static void Apply()
    {
        bool on = EditorPrefs.GetBool(PrefKey, false);
        EditorSceneManager.playModeStartScene = on ? AssetDatabase.LoadAssetAtPath<SceneAsset>(TitlePath) : null;
    }
}
