using UnityEngine;

// shakes the camera while a roomba or cat chases the bear
// stronger the closer the nearest chaser gets
// starts itself in any scene with an enemy, nothing to place
// runs after Cinemachine so it adds on top of the camera's own pose each frame
[DefaultExecutionOrder(1000)]
public class ChaseShake : MonoBehaviour
{
    [Header("Shake strength at full")]

    // pitch and yaw swing in degrees
    public float maxDegrees = 0.9f;

    // roll swing in degrees
    public float maxRollDegrees = 0.5f;

    // sideways and up nudge in meters
    public float maxNudge = 0.006f;

    // how fast the shake jitters
    public float shakeSpeed = 12f;

    [Header("Distance")]

    // flat distance to the chaser where the shake is strongest
    public float closeDistance = 1.5f;

    // flat distance where the shake is weakest, it stays on while chased
    public float farDistance = 5f;

    // share of the full shake when the chaser is at far distance
    [Range(0f, 1f)]
    public float farStrength = 0.3f;

    // how fast the shake fades in and out
    public float fadeSpeed = 3f;

    // enemies in the scene
    private VacuumEnemy[] _vacuums;
    private CatEnemy[] _cats;

    // bear found by Player tag
    private Transform _bear;

    // camera that renders the game
    private Camera _camera;

    // 0 calm, 1 full shake
    private float _blend;

    // makes the object by itself so no scene setup is needed
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => CreateIfNeeded();
        CreateIfNeeded();
    }

    static void CreateIfNeeded()
    {
        if (FindAnyObjectByType<ChaseShake>() != null)
        {
            return;
        }

        bool hasEnemy = FindAnyObjectByType<VacuumEnemy>() != null || FindAnyObjectByType<CatEnemy>() != null;
        if (!hasEnemy)
        {
            return;
        }

        new GameObject("ChaseShake").AddComponent<ChaseShake>();
    }

    void Start()
    {
        _vacuums = FindObjectsByType<VacuumEnemy>();
        _cats = FindObjectsByType<CatEnemy>();
    }

    // runs after the camera has its pose for this frame
    void LateUpdate()
    {
        if (_bear == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _bear = player.transform;
            }
        }

        // flat distance to the closest chaser, no value means nobody is chasing
        float nearest = NearestChaserDistance();
        bool chased = _bear != null && nearest < float.MaxValue;

        // calm while paused and once the round is over
        if (Time.timeScale == 0f)
        {
            chased = false;
        }

        if (GameManager.Instance != null && GameManager.Instance.Current != GameManager.State.Playing)
        {
            chased = false;
        }

        // closer chaser means stronger shake
        float target = 0f;
        if (chased)
        {
            float closeness = 1f - Mathf.InverseLerp(closeDistance, farDistance, nearest);
            target = Mathf.Lerp(farStrength, 1f, closeness);
        }

        // unscaled so it still fades while paused
        _blend = Mathf.MoveTowards(_blend, target, fadeSpeed * Time.unscaledDeltaTime);
        if (_blend <= 0.001f)
        {
            return;
        }

        if (_camera == null)
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                return;
            }
        }

        // smooth random values between -1 and 1, a different spot in the noise for each axis
        float t = Time.unscaledTime * shakeSpeed;
        float pitch = Wiggle(t, 0f);
        float yaw = Wiggle(t, 10f);
        float roll = Wiggle(t, 20f);
        float nudgeX = Wiggle(t, 30f);
        float nudgeY = Wiggle(t, 40f);

        // adds to the pose Cinemachine just set, so nothing builds up between frames
        Transform cam = _camera.transform;
        Quaternion shake = Quaternion.Euler(pitch * maxDegrees * _blend, yaw * maxDegrees * _blend, roll * maxRollDegrees * _blend);
        cam.rotation = cam.rotation * shake;
        cam.position += (cam.right * nudgeX + cam.up * nudgeY) * maxNudge * _blend;
    }

    // perlin noise remapped to -1..1, seed picks which stretch of noise to read
    private float Wiggle(float time, float seed)
    {
        return Mathf.PerlinNoise(time, seed) * 2f - 1f;
    }

    // closest flat distance from the bear to any enemy that is chasing
    private float NearestChaserDistance()
    {
        float nearest = float.MaxValue;
        if (_bear == null || _vacuums == null || _cats == null)
        {
            return nearest;
        }

        for (int i = 0; i < _vacuums.Length; i++)
        {
            if (_vacuums[i] != null && _vacuums[i].IsChasing)
            {
                nearest = Mathf.Min(nearest, FlatDistance(_vacuums[i].transform));
            }
        }

        for (int i = 0; i < _cats.Length; i++)
        {
            if (_cats[i] != null && _cats[i].IsChasing)
            {
                nearest = Mathf.Min(nearest, FlatDistance(_cats[i].transform));
            }
        }

        return nearest;
    }

    // distance ignoring height
    private float FlatDistance(Transform other)
    {
        Vector3 gap = other.position - _bear.position;
        gap.y = 0f;
        return gap.magnitude;
    }
}
