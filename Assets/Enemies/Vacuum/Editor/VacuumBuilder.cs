using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// editor menu tools for the vacuum enemy
// Tools > Vacuum > Create Vacuum Prefab
// Tools > Vacuum > Build Test Scene
public static class VacuumBuilder
{
    private const string Root = "Assets/Enemies/Vacuum";
    private const string PrefabPath = Root + "/Vacuum.prefab";
    private const string ScenePath = Root + "/VacuumTest.unity";
    private const string BearPath = "Assets/Characters/Bear/BearPlayer.prefab";

    // agent type made in Project Settings > AI > Navigation, finds it by name
    // returns -1 if missing
    private static int FindAgentTypeId(string agentName)
    {
        int count = NavMesh.GetSettingsCount();
        for (int i = 0; i < count; i++)
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(i);
            string settingName = NavMesh.GetSettingsNameFromID(settings.agentTypeID);
            if (settingName == agentName)
            {
                return settings.agentTypeID;
            }
        }

        return -1;
    }

    // make a lit material and save it as an asset
    private static Material MakeMaterial(string name, Color color, bool emissive)
    {
        // folder for materials
        if (!AssetDatabase.IsValidFolder(Root + "/Materials"))
        {
            AssetDatabase.CreateFolder(Root, "Materials");
        }

        string path = Root + "/Materials/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            return existing;
        }

        // URP lit, fall back to standard
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Material mat = new Material(shader);
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        mat.SetFloat("_Smoothness", 0.2f);

        if (emissive)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2f);
        }

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // flat cylinder piece, diameter and height in meters
    // cylinder primitive is 1 wide and 2 tall so height is halved
    private static GameObject MakeDisc(string name, Transform parent, float diameter, float height, float centerY, Material mat)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = name;
        disc.transform.SetParent(parent, false);
        disc.transform.localPosition = new Vector3(0f, centerY, 0f);
        disc.transform.localScale = new Vector3(diameter, height / 2f, diameter);
        disc.GetComponent<Renderer>().sharedMaterial = mat;

        // physics comes from the root capsule only
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        return disc;
    }

    [MenuItem("Tools/Vacuum/Create Vacuum Prefab")]
    public static void CreateVacuumPrefab()
    {
        Material bodyMat = MakeMaterial("Vacuum_Body", new Color(0.85f, 0.85f, 0.87f), false);
        Material lidMat = MakeMaterial("Vacuum_Lid", new Color(0.17f, 0.17f, 0.2f), false);
        Material bumperMat = MakeMaterial("Vacuum_Bumper", new Color(0.45f, 0.45f, 0.5f), false);
        Material lampMat = MakeMaterial("Vacuum_Lamp", Color.cyan, true);

        // root holds agent, collider and logic
        GameObject root = new GameObject("Vacuum");

        // ignore raycast layer so the floor check looks through the vacuum
        root.layer = 2;

        // visuals under a spin child
        GameObject spin = new GameObject("Spin");
        spin.transform.SetParent(root.transform, false);

        // body 0.7 wide and 0.18 tall, lid and bumper on top
        MakeDisc("Body", spin.transform, 0.7f, 0.18f, 0.09f, bodyMat);
        MakeDisc("Bumper", spin.transform, 0.73f, 0.07f, 0.08f, bumperMat);
        MakeDisc("Lid", spin.transform, 0.63f, 0.03f, 0.195f, lidMat);
        MakeDisc("Button", spin.transform, 0.15f, 0.015f, 0.21f, bumperMat);
        GameObject lamp = MakeDisc("Lamp", spin.transform, 0.07f, 0.015f, 0.205f, lampMat);
        lamp.transform.localPosition = new Vector3(0f, 0.205f, 0.21f);

        // moving colliders need a kinematic rigidbody, agent moves the transform
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        // invisible cylinder collider with the same size as the disc
        // capsule cannot be flatter than it is wide, it would become a tall dome
        GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hull.name = "Collider";
        hull.transform.SetParent(root.transform, false);
        hull.transform.localPosition = new Vector3(0f, 0.105f, 0f);
        hull.transform.localScale = new Vector3(0.73f, 0.105f, 0.73f);

        // keep the mesh for the collider, drop the visuals and the default collider
        Object.DestroyImmediate(hull.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(hull.GetComponent<Collider>());
        MeshCollider hullCollider = hull.AddComponent<MeshCollider>();
        hullCollider.sharedMesh = hull.GetComponent<MeshFilter>().sharedMesh;
        hullCollider.convex = true;

        // agent sized to the disc
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.35f;
        agent.height = 0.22f;
        agent.acceleration = 10f;
        agent.angularSpeed = 300f;

        // roomba agent type has a tiny step height so it cannot climb onto furniture
        int roombaType = FindAgentTypeId("Roomba");
        if (roombaType != -1)
        {
            agent.agentTypeID = roombaType;
        }
        else
        {
            Debug.LogWarning("No Roomba agent type found, add one in Project Settings > AI > Navigation. Using Humanoid, which climbs 0.75 m");
        }

        // behavior script with visual links
        VacuumEnemy enemy = root.AddComponent<VacuumEnemy>();
        enemy.spinRoot = spin.transform;
        enemy.lampRenderer = lamp.GetComponent<Renderer>();

        // layer applies to all children too
        SetLayerRecursive(root, 2);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Vacuum prefab saved at " + PrefabPath);
    }

    private static void SetLayerRecursive(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursive(child.gameObject, layer);
        }
    }

    // box helper for test furniture
    private static GameObject MakeBox(string name, Vector3 center, Vector3 size, Color color)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.position = center;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = MakeMaterial("Test_" + name, color, false);
        return box;
    }

    [MenuItem("Tools/Vacuum/Build Test Scene")]
    public static void BuildTestScene()
    {
        // vacuum prefab must exist first
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            CreateVacuumPrefab();
        }

        // fresh scene saved first so the baked NavMesh lands beside it
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);

        // light
        GameObject lightObj = new GameObject("Directional Light");
        Light light = lightObj.AddComponent<Light>();
        light.type = LightType.Directional;
        lightObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // no camera added here, the bear prefab brings its own MainCamera and listener

        // floor top at y 0 like House.unity
        MakeBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(16f, 0.2f, 16f), new Color(0.75f, 0.65f, 0.5f));

        // furniture sized for the real bear jump of 0.33, each rise is under 0.3
        // step 0.28 then chair 0.5 then table 0.78
        MakeBox("Step", new Vector3(-1.3f, 0.14f, 1.35f), new Vector3(0.6f, 0.28f, 0.6f), new Color(0.7f, 0.5f, 0.3f));
        MakeBox("Chair", new Vector3(-1.3f, 0.25f, 2f), new Vector3(0.5f, 0.5f, 0.5f), new Color(0.6f, 0.4f, 0.25f));
        MakeBox("Table", new Vector3(0f, 0.39f, 2f), new Vector3(2.0f, 0.78f, 1.0f), new Color(0.55f, 0.35f, 0.2f));

        // low crate is a one jump safe spot, tall crate and counter are only obstacles
        MakeBox("Crate_Low", new Vector3(4f, 0.15f, -2f), new Vector3(1f, 0.3f, 1f), new Color(0.4f, 0.5f, 0.6f));
        MakeBox("Crate_Tall", new Vector3(-4f, 0.3f, 4f), new Vector3(1f, 0.6f, 1f), new Color(0.5f, 0.6f, 0.4f));
        MakeBox("Counter", new Vector3(-6f, 0.5175f, -6f), new Vector3(3f, 1.035f, 0.7f), new Color(0.8f, 0.8f, 0.8f));

        // scene rules object with floor timer
        GameObject rules = new GameObject("GameRules");
        rules.AddComponent<FloorTimer>();

        // navmesh surface collects every collider under it
        GameObject navObj = new GameObject("NavMesh");
        NavMeshSurface surface = navObj.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;

        // bake with the same agent type as the vacuum
        int roombaType = FindAgentTypeId("Roomba");
        if (roombaType != -1)
        {
            surface.agentTypeID = roombaType;
        }

        // bake before bear and vacuum exist so they are not part of the mesh
        surface.BuildNavMesh();

        // bear
        GameObject bearPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BearPath);
        if (bearPrefab != null)
        {
            GameObject bear = (GameObject)PrefabUtility.InstantiatePrefab(bearPrefab);
            // prefab root sits at zero with the bear body offset inside it
            // place root so the body lands on the spawn point
            Vector3 spawn = new Vector3(-1.3f, 0.05f, 0.4f);
            Transform armature = bear.transform.Find("PlayerArmature");
            Vector3 offset = Vector3.zero;
            if (armature != null)
            {
                offset = armature.position - bear.transform.position;
            }

            bear.transform.position = spawn - offset;

            // bear keeps its real prefab values, only the control scheme is pinned
            Component[] parts = bear.GetComponentsInChildren<Component>(true);
            foreach (Component part in parts)
            {
                // pin the control scheme so mouse look is not scaled down by frame time
                if (part != null && part.GetType().Name == "PlayerInput")
                {
                    SerializedObject inputObj = new SerializedObject(part);
                    SerializedProperty scheme = inputObj.FindProperty("m_DefaultControlScheme");
                    if (scheme != null)
                    {
                        scheme.stringValue = "KeyboardMouse";
                        inputObj.ApplyModifiedProperties();
                    }
                }
            }
        }
        else
        {
            Debug.LogError("Bear prefab missing at " + BearPath + ", restore the bear files first");
        }

        // vacuum
        GameObject vacPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject vac = (GameObject)PrefabUtility.InstantiatePrefab(vacPrefab);
        vac.transform.position = new Vector3(5f, 0f, 5f);

        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("Test scene built at " + ScenePath);
    }
}
