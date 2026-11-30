using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

// roomba enemy
// patrols, chases bear while bear is on the floor, lurks under furniture
// needs baked NavMesh in the scene
[RequireComponent(typeof(NavMeshAgent))]
public class VacuumEnemy : MonoBehaviour
{
    // behavior states
    private enum State
    {
        Patrol,
        Chase,
        Lurk,
        Caught
    }

    [Header("Speeds")]

    // wander speed, bear walks at 1.2 with the tested values
    public float patrolSpeed = 0.8f;

    // chase speed, bear runs at 3.0 with the tested values so a running bear can still dodge
    public float chaseSpeed = 2.2f;

    [Header("Ranges")]

    // start chasing inside this flat distance
    public float detectRange = 4.5f;

    // walls block sight so it cannot spot the bear through them
    public bool requireLineOfSight = true;

    // height of the sight line, above box tops but below walls
    public float sightHeight = 0.35f;

    // give up chase past this flat distance
    public float loseRange = 10f;

    // flat distance that counts as touching the bear
    public float catchDistance = 0.45f;

    // bear feet must be this close to vacuum height to be caught
    public float catchHeight = 0.25f;

    [Header("Tether")]

    // flat distance from the bear that counts as too far away
    public float tetherRange = 12f;

    // seconds spent too far before the vacuum moves near the bear
    public float tetherSeconds = 8f;

    // new patrol area is picked within this radius of the bear
    public float relocateRadius = 3f;

    // speed while travelling toward the bear, faster than patrol
    public float searchSpeed = 1.4f;

    [Header("Timing")]

    // seconds before chase path refreshes
    public float repathInterval = 0.2f;

    // seconds to wait under furniture before giving up
    public float lurkSeconds = 6f;

    // patrol wander radius around start point
    public float patrolRadius = 3f;

    // pause at each patrol point
    public float patrolPause = 1f;

    [Header("Visuals")]

    // child that spins while moving
    public Transform spinRoot;

    // degrees per second of spin
    public float spinSpeed = 180f;

    // small lamp renderer, cyan when calm and red when chasing
    public Renderer lampRenderer;

    [Header("Events")]

    // fires once when vacuum touches the bear, hook game over here later
    public UnityEvent OnCaughtPlayer;

    private NavMeshAgent _agent;
    private GameObject _player;
    private FloorTimer _floorTimer;
    private State _state = State.Patrol;
    private Vector3 _startPos;
    private float _repathTimer;
    private float _lurkTimer;
    private float _pauseTimer;
    private float _farTimer;
    private bool _relocating;

    // true while this roomba is chasing the bear
    public bool IsChasing
    {
        get
        {
            return _state == State.Chase;
        }
    }

    void Start()
    {
        // agent on this object
        _agent = GetComponent<NavMeshAgent>();
        _agent.speed = patrolSpeed;

        // remember spawn for patrol
        _startPos = transform.position;

        // floor timer tells whether bear is on floor
        _floorTimer = FindAnyObjectByType<FloorTimer>();

        SetLamp(Color.cyan);
    }

    void Update()
    {
        // stop everything after catch
        if (_state == State.Caught)
        {
            return;
        }

        // wait while intro plays
        if (IntroSequence.Playing)
        {
            return;
        }

        // look for bear until found
        if (_player == null)
        {
            _player = GameObject.FindGameObjectWithTag("Player");
            return;
        }

        // spin visual
        if (spinRoot != null)
        {
            spinRoot.Rotate(0f, spinSpeed * Time.deltaTime, 0f);
        }

        // flat distance and height gap to bear
        Vector3 toBear = _player.transform.position - transform.position;
        float heightGap = Mathf.Abs(toBear.y);
        toBear.y = 0f;
        float flatDistance = toBear.magnitude;

        // true if no timer in scene, so enemy still works
        bool bearOnFloor = true;
        if (_floorTimer != null)
        {
            bearOnFloor = _floorTimer.BearOnFloor;
        }

        // touching the bear on the floor level ends the run
        if (flatDistance < catchDistance && heightGap < catchHeight)
        {
            CatchBear();
            return;
        }

        // standing on top of the roomba also counts as caught
        // roomba sits on Ignore Raycast layer so check all layers
        RaycastHit under;
        Vector3 feet = _player.transform.position + Vector3.up * 0.05f;
        if (Physics.Raycast(feet, Vector3.down, out under, 0.15f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (under.transform.IsChildOf(transform))
            {
                CatchBear();
                return;
            }
        }

        switch (_state)
        {
            case State.Patrol:
                UpdatePatrol(bearOnFloor, flatDistance);
                break;

            case State.Chase:
                UpdateChase(bearOnFloor, flatDistance);
                break;

            case State.Lurk:
                UpdateLurk(bearOnFloor, flatDistance);
                break;
        }
    }

    // wander around start point, switch to chase when bear is close on the floor
    private void UpdatePatrol(bool bearOnFloor, float flatDistance)
    {
        if (bearOnFloor && flatDistance < detectRange && CanSeeBear())
        {
            EnterChase();
            return;
        }

        // time spent far away from the bear
        if (flatDistance > tetherRange)
        {
            _farTimer += Time.deltaTime;
        }
        else
        {
            _farTimer = 0f;
        }

        // too far for too long, go toward the bear
        if (_farTimer >= tetherSeconds && !_relocating)
        {
            StartRelocate();
            return;
        }

        // travelling toward the bear, patrol again once there
        if (_relocating)
        {
            bool reached = !_agent.pathPending && _agent.remainingDistance <= 0.3f;
            if (reached)
            {
                _relocating = false;
                _farTimer = 0f;
                _agent.speed = patrolSpeed;
                PickPatrolPoint();
            }

            return;
        }

        // wait at point then pick the next one
        bool arrived = !_agent.pathPending && _agent.remainingDistance <= 0.3f;
        if (arrived)
        {
            _pauseTimer += Time.deltaTime;

            if (_pauseTimer >= patrolPause)
            {
                _pauseTimer = 0f;
                PickPatrolPoint();
            }
        }
    }

    // true if nothing solid sits between roomba and bear
    private bool CanSeeBear()
    {
        if (!requireLineOfSight)
        {
            return true;
        }

        // line from roomba to bear at sight height
        Vector3 from = transform.position + Vector3.up * sightHeight;
        Vector3 to = _player.transform.position + Vector3.up * sightHeight;

        RaycastHit hit;
        if (!Physics.Linecast(from, to, out hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return true;
        }

        // hitting the bear or the roomba itself still counts as clear
        if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(_player.transform) || hit.transform == _player.transform)
        {
            return true;
        }

        return false;
    }

    // follow the bear while it stays on the floor
    private void UpdateChase(bool bearOnFloor, float flatDistance)
    {
        // bear climbed furniture, wait under it
        if (!bearOnFloor)
        {
            _state = State.Lurk;
            _lurkTimer = 0f;
            SetLamp(Color.yellow);
            return;
        }

        // bear got far away
        if (flatDistance > loseRange)
        {
            EnterPatrol();
            return;
        }

        // refresh path on a short timer
        _repathTimer += Time.deltaTime;
        if (_repathTimer >= repathInterval)
        {
            _repathTimer = 0f;
            _agent.SetDestination(_player.transform.position);
        }
    }

    // bear is on furniture, go to the closest reachable point and wait
    private void UpdateLurk(bool bearOnFloor, float flatDistance)
    {
        // bear came back down
        if (bearOnFloor && flatDistance < detectRange)
        {
            EnterChase();
            return;
        }

        // unreachable target gives a partial path to the closest point
        _repathTimer += Time.deltaTime;
        if (_repathTimer >= repathInterval)
        {
            _repathTimer = 0f;
            _agent.SetDestination(_player.transform.position);
        }

        // give up after a while
        _lurkTimer += Time.deltaTime;
        if (_lurkTimer >= lurkSeconds)
        {
            EnterPatrol();
        }
    }

    // move the patrol area to the floor near the bear
    private void StartRelocate()
    {
        // floor point under the bear plus a random offset
        Vector2 circle = Random.insideUnitCircle * relocateRadius;
        Vector3 bearPos = _player.transform.position;
        Vector3 target = new Vector3(bearPos.x + circle.x, transform.position.y, bearPos.z + circle.y);

        NavMeshHit hit;
        if (NavMesh.SamplePosition(target, out hit, 3f, NavMesh.AllAreas))
        {
            // patrol anchor moves too, so later wandering stays near the bear
            _startPos = hit.position;
            _agent.speed = searchSpeed;
            _agent.SetDestination(hit.position);
            _relocating = true;
        }

        // try again later if no spot was found
        _farTimer = 0f;
    }

    private void EnterChase()
    {
        _relocating = false;
        _farTimer = 0f;
        _state = State.Chase;
        _agent.speed = chaseSpeed;
        _repathTimer = repathInterval;
        SetLamp(Color.red);
    }

    private void EnterPatrol()
    {
        _relocating = false;
        _farTimer = 0f;
        _state = State.Patrol;
        _agent.speed = patrolSpeed;
        _pauseTimer = 0f;
        SetLamp(Color.cyan);
        PickPatrolPoint();
    }

    // random reachable point near start
    private void PickPatrolPoint()
    {
        Vector2 circle = Random.insideUnitCircle * patrolRadius;
        Vector3 target = _startPos + new Vector3(circle.x, 0f, circle.y);

        NavMeshHit hit;
        if (NavMesh.SamplePosition(target, out hit, 2f, NavMesh.AllAreas))
        {
            _agent.SetDestination(hit.position);
        }
    }

    private void CatchBear()
    {
        _state = State.Caught;
        _agent.ResetPath();
        SetLamp(Color.red);
        Debug.Log("VacuumEnemy: caught the bear");
        OnCaughtPlayer.Invoke();
    }

    // set lamp emission color
    private void SetLamp(Color color)
    {
        if (lampRenderer == null)
        {
            return;
        }

        lampRenderer.material.EnableKeyword("_EMISSION");
        lampRenderer.material.SetColor("_EmissionColor", color * 2f);
        lampRenderer.material.SetColor("_BaseColor", color);
    }

    // show ranges when selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, catchDistance);
    }
}
