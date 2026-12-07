using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

// cat enemy
// patrols near its start point, chases the bear while the bear is on the floor
// speeds up when the bear sprints or jumps
// needs a baked NavMesh in the scene
[RequireComponent(typeof(NavMeshAgent))]
public class CatEnemy : MonoBehaviour
{
    [Header("Speeds")]
    public float patrolSpeed = 1.2f;
    public float chaseSpeed = 2.2f;
    public float sprintJumpBoostSpeed = 3.2f;

    [Header("Patrol")]
    public float patrolRadius = 3.5f;
    public float repickSeconds = 3f;
    // each new patrol point first moves the patrol center this far toward where the cat stands now
    // 0 keeps it around its start, around 0.5 lets it wander slowly across the house
    [Range(0f, 1f)] public float wanderDrift = 0.15f;

    [Header("Chase")]
    public float detectRange = 6f;
    public float loseRange = 9f;
    public float repathInterval = 0.15f;
    // keeps chasing this long after BearOnFloor turns false, so a hop does not end the chase
    public float airGraceSeconds = 0.8f;
    public bool requireLineOfSight = true;
    public float sightHeight = 0.35f;

    [Header("Sprint / Jump Detection")]
    // bear walks about 0.55 and sprints about 1.47
    public float sprintSpeedThreshold = 1.0f;
    public float jumpSpeedThreshold = 0.35f;
    public float boostHoldSeconds = 0.6f;
    // speed is measured over this window, so physics steps do not look like sprinting
    public float sampleSeconds = 0.15f;

    [Header("Catch")]
    public float catchDistance = 0.35f;
    public float catchHeight = 0.3f;
    // also caught when the bear is this close to the cat model, about the bear's radius
    public float touchPadding = 0.1f;
    // no catching this soon after the intro ends
    public float startGraceSeconds = 1f;

    [Header("Animation")]
    // float parameters in the Kitty Animator Controller, copy the names exactly
    // moveParameter: 0 stands, 1 walks. runParameter: 0 walks, 1 runs, leave empty if there is none
    public string moveParameter = "Vert";
    public string runParameter = "State";
    // agent speed under this counts as standing still
    public float idleSpeedThreshold = 0.1f;
    // agent speed where each clip plays at normal speed, raise it if the feet slide
    public float walkClipSpeed = 1.2f;
    public float runClipSpeed = 2.2f;
    // seconds to ease between idle, walk and run
    public float paramDampSeconds = 0.1f;

    [Header("Events")]
    public UnityEvent OnCaughtPlayer = new UnityEvent();

    [Header("Debug, read only while playing")]
    public string currentState;
    public string debugTarget;
    public NavMeshPathStatus debugPath;
    public float debugDistance;
    public float debugBearSpeed;
    public bool debugBoosted;

    private NavMeshAgent _agent;
    private Animator[] _animators;
    private int _moveHash;
    private int _runHash;
    private bool _hasMove;
    private bool _hasRun;
    private FloorTimer _floorTimer;
    private Transform _player;
    private Renderer[] _renderers;
    private Vector3 _homePos;
    private Vector3 _samplePos;
    private float _sampleTimer;
    private float _boostTimer;
    private float _airTimer;
    private float _repathTimer;
    private float _patrolTimer;
    private float _graceTimer;
    private bool _chasing;
    private bool _caught;

    public bool IsChasing => _chasing && !_caught;

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _renderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        if (_renderers.Length == 0) _renderers = GetComponentsInChildren<MeshRenderer>();
        // stay off until placed on the NavMesh
        _agent.enabled = false;

        // physics and animation must not fight the agent
        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;

        _animators = GetComponentsInChildren<Animator>();
        foreach (Animator animator in _animators)
        {
            animator.applyRootMotion = false;
        }

        // find out which of the two animator parameters the controller really has
        _moveHash = Animator.StringToHash(moveParameter);
        _runHash = Animator.StringToHash(runParameter);
        foreach (Animator animator in _animators)
        {
            if (animator.runtimeAnimatorController == null) continue;

            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.nameHash == _moveHash) _hasMove = true;
                if (p.nameHash == _runHash) _hasRun = true;
            }
        }

        if (!_hasMove)
        {
            Debug.LogWarning("CatEnemy: no animator parameter named '" + moveParameter + "'. Check the Animation fields.", this);
        }
    }

    void Start()
    {
        _floorTimer = FindAnyObjectByType<FloorTimer>();
        _graceTimer = startGraceSeconds;
        _airTimer = airGraceSeconds;

        if (!SnapToNavMesh())
        {
            Debug.LogError("CatEnemy: no NavMesh for this agent type within 5 units of " + name, this);
            enabled = false;
            return;
        }

        _homePos = transform.position;
        _agent.speed = patrolSpeed;
        _agent.stoppingDistance = 0f;
        PickPatrolPoint();
    }

    // try small radii first so it does not jump up onto furniture
    private bool SnapToNavMesh()
    {
        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = _agent.agentTypeID,
            areaMask = _agent.areaMask
        };

        float[] radii = { 0.25f, 0.75f, 2f, 5f };
        foreach (float radius in radii)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, radius, filter))
            {
                transform.position = hit.position;
                _agent.enabled = true;
                return _agent.Warp(hit.position);
            }
        }

        return false;
    }

    void Update()
    {
        if (_caught || IntroSequence.Playing || Time.deltaTime <= 0f) return;

        if (_player == null)
        {
            FindPlayer();
            return;
        }

        if (!_agent.isOnNavMesh && !SnapToNavMesh()) return;

        UpdateBoost();

        Vector3 toBear = _player.position - transform.position;
        float heightGap = Mathf.Abs(toBear.y);
        toBear.y = 0f;
        float dist = toBear.magnitude;

        if (_graceTimer > 0f)
        {
            _graceTimer -= Time.deltaTime;
        }
        else if ((dist <= catchDistance && heightGap <= catchHeight) || BearTouchesCat())
        {
            CatchBear();
            return;
        }

        // only reads FloorTimer, never changes it
        bool onFloorNow = _floorTimer == null || _floorTimer.BearOnFloor;
        _airTimer = onFloorNow ? 0f : _airTimer + Time.deltaTime;
        bool onFloor = _airTimer < airGraceSeconds;

        if (_chasing)
        {
            if (!onFloor || dist > loseRange) StopChase();
        }
        else if (onFloorNow && dist <= detectRange && CanSeeBear())
        {
            _chasing = true;
            _repathTimer = repathInterval;
            _agent.autoBraking = false;
        }

        bool boosted = _boostTimer > 0f;
        float normalSpeed = _chasing ? chaseSpeed : patrolSpeed;
        _agent.speed = boosted ? sprintJumpBoostSpeed : normalSpeed;

        if (_chasing) UpdateChase();
        else UpdatePatrol();

        currentState = _chasing ? "Chase" : "Patrol";
        debugDistance = dist;
        debugPath = _agent.pathStatus;
        debugBoosted = boosted;

        UpdateAnimation();
    }

    // the blend tree picks idle, walk or run from two floats, the clip speed follows the agent speed
    private void UpdateAnimation()
    {
        float speed = _agent.velocity.magnitude;
        bool moving = speed > idleSpeedThreshold;
        bool running = moving && _chasing;

        float playback = 1f;
        if (moving)
        {
            float reference = running ? runClipSpeed : walkClipSpeed;
            playback = Mathf.Clamp(speed / Mathf.Max(reference, 0.01f), 0.6f, 2f);
        }

        foreach (Animator animator in _animators)
        {
            if (animator.runtimeAnimatorController == null) continue;

            if (_hasMove) animator.SetFloat(_moveHash, moving ? 1f : 0f, paramDampSeconds, Time.deltaTime);
            if (_hasRun) animator.SetFloat(_runHash, running ? 1f : 0f, paramDampSeconds, Time.deltaTime);
            animator.speed = playback;
        }
    }

    // same lookup as VacuumEnemy: the Player tag marks the body that actually moves
    private void FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            _player = p.transform;
        }
        else
        {
            p = GameObject.Find("BearPlayer");
            if (p == null) return;

            // BearPlayer may only be a container, so prefer the child that moves
            CharacterController controller = p.GetComponentInChildren<CharacterController>();
            Rigidbody body = p.GetComponentInChildren<Rigidbody>();
            if (controller != null) _player = controller.transform;
            else if (body != null) _player = body.transform;
            else _player = p.transform;
        }

        _samplePos = _player.position;
        _sampleTimer = 0f;
        debugTarget = _player.name;
    }

    // true if the bear is right against the visible cat model
    // uses each part's own mesh box, turned and stretched with the part, not Renderer.bounds
    // Renderer.bounds sits square to the world, so it grew when the cat ran diagonally,
    // and on a skinned mesh it is padded to fit every animation pose, far bigger than the cat
    private bool BearTouchesCat()
    {
        Vector3 bearBody = _player.position + Vector3.up * 0.1f;
        foreach (Renderer part in _renderers)
        {
            if (part == null || !part.enabled || !TryGetMeshBox(part, out Bounds box)) continue;

            // nearest point of the box to the bear, worked out in the part's own space, measured in the world
            Transform space = part.transform;
            Vector3 nearest = space.TransformPoint(box.ClosestPoint(space.InverseTransformPoint(bearBody)));
            if ((nearest - bearBody).sqrMagnitude <= touchPadding * touchPadding)
            {
                return true;
            }
        }

        return false;
    }

    // the mesh's own box in the part's local space, the snug standing pose box
    private static bool TryGetMeshBox(Renderer part, out Bounds box)
    {
        Mesh mesh = null;
        if (part is SkinnedMeshRenderer skin)
        {
            mesh = skin.sharedMesh;
        }
        else
        {
            MeshFilter filter = part.GetComponent<MeshFilter>();
            if (filter != null) mesh = filter.sharedMesh;
        }

        box = mesh != null ? mesh.bounds : default;
        return mesh != null;
    }

    private void UpdateBoost()
    {
        if (_boostTimer > 0f) _boostTimer -= Time.deltaTime;

        _sampleTimer += Time.deltaTime;
        if (_sampleTimer < sampleSeconds) return;

        Vector3 moved = _player.position - _samplePos;
        float horizontal = new Vector2(moved.x, moved.z).magnitude / _sampleTimer;
        // only upward movement counts as a jump, so dropping off a ledge does not
        float upward = moved.y / _sampleTimer;

        _samplePos = _player.position;
        _sampleTimer = 0f;
        debugBearSpeed = horizontal;

        if (horizontal >= sprintSpeedThreshold || upward >= jumpSpeedThreshold)
        {
            _boostTimer = boostHoldSeconds;
        }
    }

    private void UpdateChase()
    {
        _repathTimer += Time.deltaTime;
        if (_repathTimer < repathInterval) return;

        _repathTimer = 0f;
        _agent.SetDestination(_player.position);
    }

    // finish walking to the last destination, then patrol
    private void StopChase()
    {
        _chasing = false;
        _patrolTimer = 0f;
        _agent.autoBraking = true;
    }

    private void UpdatePatrol()
    {
        _patrolTimer += Time.deltaTime;
        bool arrived = !_agent.pathPending && (!_agent.hasPath || _agent.remainingDistance <= 0.4f);
        if (arrived || _patrolTimer >= repickSeconds)
        {
            PickPatrolPoint();
        }
    }

    private void PickPatrolPoint()
    {
        _patrolTimer = 0f;
        if (!_agent.isOnNavMesh) return;

        // patrol center follows the cat a little, so it does not stay in one corner
        _homePos = Vector3.Lerp(_homePos, transform.position, wanderDrift);

        for (int i = 0; i < 8; i++)
        {
            Vector2 r = Random.insideUnitCircle * patrolRadius;
            Vector3 candidate = _homePos + new Vector3(r.x, 0f, r.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.75f, _agent.areaMask))
            {
                _agent.SetDestination(hit.position);
                return;
            }
        }
    }

    private bool CanSeeBear()
    {
        if (!requireLineOfSight) return true;

        Vector3 from = transform.position + Vector3.up * sightHeight;
        Vector3 to = _player.position + Vector3.up * sightHeight;

        if (!Physics.Linecast(from, to, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return true;
        }

        return hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(_player);
    }

    private void CatchBear()
    {
        _caught = true;
        _chasing = false;
        currentState = "Caught";

        if (_agent.isOnNavMesh)
        {
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        Debug.Log("CatEnemy: caught the bear");
        OnCaughtPlayer.Invoke();
    }

    void OnDrawGizmosSelected()
    {
        // line to whatever the cat thinks the bear is
        if (_player != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(transform.position, _player.position);
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, catchDistance);

        // the touch hitbox BearTouchesCat really uses, turned with the cat
        // orange is the mesh box, cyan is roughly where the bear's point counts as touching
        // (the real edge has rounded corners, cyan is the box grown by touchPadding)
        Renderer[] parts = _renderers;
        if (parts == null || parts.Length == 0)
        {
            parts = GetComponentsInChildren<SkinnedMeshRenderer>();
            if (parts.Length == 0) parts = GetComponentsInChildren<MeshRenderer>();
        }

        Matrix4x4 oldMatrix = Gizmos.matrix;
        foreach (Renderer part in parts)
        {
            if (part == null || !part.enabled || !TryGetMeshBox(part, out Bounds b)) continue;
            Gizmos.matrix = part.transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.55f, 0f);
            Gizmos.DrawWireCube(b.center, b.size);

            // padding is in world units, so divide by the part's scale on each axis
            Vector3 scale = part.transform.lossyScale;
            Vector3 pad = new Vector3(
                touchPadding * 2f / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
                touchPadding * 2f / Mathf.Max(Mathf.Abs(scale.y), 0.0001f),
                touchPadding * 2f / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(b.center, b.size + pad);
        }
        Gizmos.matrix = oldMatrix;

        // the point on the bear that gets tested
        if (_player != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(_player.position + Vector3.up * 0.1f, 0.03f);
        }
    }
}