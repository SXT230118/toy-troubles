using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

// roomba enemy
// states: patrol -> chase -> lurk or search -> patrol
// chases bear only while bear is on the floor and in view
// needs baked NavMesh in the scene
[RequireComponent(typeof(NavMeshAgent))]
public class VacuumEnemy : MonoBehaviour
{
    // behavior states
    private enum State
    {
        // wandering around start point
        Patrol,

        // following bear
        Chase,

        // bear is on furniture, waiting near it
        Lurk,

        // checking the last place bear was seen
        Search,

        // touched bear, game over
        Caught
    }

    [Header("Speeds")]

    // wander speed -> bear walks at 0.55 so patrol is a bit slower
    public float patrolSpeed = 0.45f;

    // chase speed -> a bit above the 1.47 sprint so sprinting alone cannot escape, use furniture
    public float chaseSpeed = 1.6f;

    // speed while checking last seen spot, near patrol speed so it looks calm again
    public float investigateSpeed = 0.5f;

    // speed while travelling toward bear from too far away, faster than patrol
    public float searchSpeed = 1.4f;

    [Header("Ranges")]

    // start chasing inside this flat distance
    public float detectRange = 4.5f;

    // give up chase past this flat distance
    public float loseRange = 10f;

    // flat distance that counts as touching bear
    public float catchDistance = 0.35f;

    // bear feet must be this close to roomba height to be caught
    public float catchHeight = 0.12f;

    [Header("Hunting")]

    // seconds ahead of the bear to aim, 0 means aim straight at it like a pet
    public float leadSeconds = 0.6f;

    // speed while prowling around furniture the bear is on
    public float lurkSpeed = 0.7f;

    // prowl points are picked within this radius of the bear
    public float prowlRadius = 1.2f;

    // seconds between prowl points
    public float prowlInterval = 1.5f;

    [Header("Dash")]

    // flat distance where a lunge can start
    public float dashRange = 1.5f;

    // lunge speed, faster than a sprinting bear
    public float dashSpeed = 2.4f;

    // seconds a lunge lasts
    public float dashSeconds = 0.5f;

    // seconds before the next lunge is allowed
    public float dashCooldown = 4f;

    [Header("Sight")]

    // true means walls block sight, bear cannot be spotted through them
    public bool requireLineOfSight = true;

    [Header("Senses")]

    // true means the bear is noticed over a moment, not the instant it is seen
    public bool useSuspicion = true;

    // seconds in view to notice the bear at the edge of detect range, closer and louder is faster
    public float noticeSeconds = 0.2f;

    // seconds for the suspicion to drain once the bear is out of sight
    public float suspicionDecaySeconds = 3f;

    // true means a loud bear close by is heard without line of sight
    public bool useHearing = true;

    // flat distance where sprinting and jumping can be heard
    public float hearRange = 2.5f;

    // bear flat speed above this is loud, walk is about 0.55 and sprint about 1.5
    public float hearSpeed = 1f;

    // other roombas on patrol this close check the spot where one roomba started a chase
    public float alertRadius = 6f;

    // true means the roomba only spots the bear when it could actually drive there without a long detour
    public bool requirePathNearby = true;

    // longest walk to the bear as a multiple of the straight distance, bigger means more detours still count
    public float maxPathRatio = 1.8f;

    // seconds between walking distance checks, the check costs more than a ray
    public float pathCheckInterval = 0.25f;

    // height of the sight line, above box tops but below walls
    public float sightHeight = 0.35f;

    [Header("Tether")]

    // flat distance from bear that counts as too far away
    public float tetherRange = 12f;

    // seconds spent too far before roomba moves near bear
    public float tetherSeconds = 8f;

    // new patrol area is picked within this radius of bear
    public float relocateRadius = 3f;

    // while hunting from far away, stop closing in and patrol once this close
    public float huntStopDistance = 5f;

    [Header("Timing")]

    // seconds between path refreshes while chasing
    public float repathInterval = 0.2f;

    // seconds to wait near furniture before giving up
    public float lurkSeconds = 6f;

    // seconds to wait at last seen spot before patrolling again
    public float searchSeconds = 1.5f;

    // seconds it freezes after losing the bear, then carries on as if nothing happened
    public float lostBeatSeconds = 0.8f;

    // patrol wander radius around start point
    public float patrolRadius = 3f;

    // seconds to pause at each patrol point
    public float patrolPause = 1f;

    [Header("Visuals")]

    // child that spins while moving
    public Transform spinRoot;

    // degrees per second of spin
    public float spinSpeed = 180f;

    // small lamp renderer, cyan calm, red chasing, yellow lurking, orange searching
    public Renderer lampRenderer;

    [Header("Debug, read only while playing")]

    // current behavior as text
    public string currentState;

    // true while hunting the bear from far away
    public bool hunting;

    // flat distance to the bear
    public float debugDistance;

    [Header("Events")]

    // fires once when roomba catches bear
    public UnityEvent OnCaughtPlayer;

    // NavMesh agent on this object
    private NavMeshAgent _agent;

    // bear found by Player tag
    private GameObject _player;

    // tells whether bear is on floor, can be missing
    private FloorTimer _floorTimer;

    // current behavior
    private State _state = State.Patrol;

    // patrol center, set at spawn and moved by relocate
    private Vector3 _startPos;

    // last place bear was in view
    private Vector3 _lastSeen;

    // counts up to repathInterval
    private float _repathTimer;

    // counts up to lurkSeconds
    private float _lurkTimer;

    // counts up to searchSeconds
    private float _searchTimer;

    // seconds left in the frozen beat after losing the bear
    private float _beatTimer;

    // counts up to patrolPause
    private float _pauseTimer;

    // counts up to tetherSeconds
    private float _farTimer;

    // 0 nothing noticed, 1 the bear is spotted
    private float _suspicion;

    // true while frozen and watching, so the stop is undone when the suspicion drains
    private bool _watching;

    // every roomba in the scene, used to pass on alerts
    private static List<VacuumEnemy> _all = new List<VacuumEnemy>();

    void OnEnable()
    {
        _all.Add(this);
    }

    void OnDisable()
    {
        _all.Remove(this);
    }

    // bear position last frame, for working out its velocity
    private Vector3 _prevBearPos;

    // true once _prevBearPos holds a real value
    private bool _hasPrevBearPos;

    // smoothed flat velocity of the bear
    private Vector3 _bearVelocity;

    // counts up to prowlInterval
    private float _prowlTimer;

    // seconds left in the current lunge, 0 means not lunging
    private float _dashTimer;

    // seconds left before another lunge is allowed
    private float _dashCooldownTimer;

    // agent acceleration from the prefab, restored after a lunge
    private float _baseAcceleration;

    // true while travelling toward bear from too far away
    private bool _relocating;

    // true while this roomba is chasing bear, read by lighting script
    public bool IsChasing
    {
        get
        {
            return _state == State.Chase;
        }
    }

    // setup agent and patrol center
    void Start()
    {
        // agent on this object
        _agent = GetComponent<NavMeshAgent>();

        // start slow
        _agent.speed = patrolSpeed;

        // remember acceleration for lunges
        _baseAcceleration = _agent.acceleration;

        // each roomba gets its own avoidance priority so two never stack
        // lower number wins the right of way
        // spawn position differs per roomba so it makes a stable id
        int spawnId = Mathf.FloorToInt(Mathf.Abs(transform.position.x * 100f + transform.position.z * 37f));
        _agent.avoidancePriority = 30 + (spawnId % 40);

        // remember spawn point for patrol
        _startPos = transform.position;

        // floor timer says whether bear is on floor
        _floorTimer = FindAnyObjectByType<FloorTimer>();

        // calm color
        SetLamp(Color.cyan);
    }

    // runs every frame, checks catch first then runs current state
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

        // spin the visual, slower when the roomba is slower
        if (spinRoot != null)
        {
            float speedRatio = _agent.velocity.magnitude / chaseSpeed;
            float spin = spinSpeed * Mathf.Clamp(speedRatio, 0.2f, 1f);
            spinRoot.Rotate(0f, spin * Time.deltaTime, 0f);
        }

        // work out how fast the bear moves, smoothed so it does not jitter
        if (_hasPrevBearPos && Time.deltaTime > 0f)
        {
            Vector3 moved = _player.transform.position - _prevBearPos;
            moved.y = 0f;
            Vector3 instant = moved / Time.deltaTime;
            _bearVelocity = Vector3.Lerp(_bearVelocity, instant, 0.2f);
        }

        _prevBearPos = _player.transform.position;
        _hasPrevBearPos = true;

        // vector to bear, y is the height gap
        Vector3 toBear = _player.transform.position - transform.position;

        // height gap ignoring up or down
        float heightGap = Mathf.Abs(toBear.y);

        // flat distance means ignore height
        toBear.y = 0f;
        float flatDistance = toBear.magnitude;

        // true if no floor timer in scene, so roomba still works
        bool bearOnFloor = true;
        if (_floorTimer != null)
        {
            bearOnFloor = _floorTimer.BearOnFloor;
        }

        // touching bear at roomba height ends the run
        if (flatDistance < catchDistance && heightGap < catchHeight)
        {
            CatchBear();
            return;
        }

        // standing on top of roomba ends the run too
        if (BearIsOnTopOfMe())
        {
            CatchBear();
            return;
        }

        // update the inspector readout
        currentState = _state.ToString();
        hunting = _relocating;
        debugDistance = flatDistance;

        // run the current state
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

            case State.Search:
                UpdateSearch(bearOnFloor, flatDistance);
                break;
        }
    }

    // wander around patrol center, chase if bear is close, on floor and in view
    private void UpdatePatrol(bool bearOnFloor, float flatDistance)
    {
        // spotted bear
        bool spotted = CanSpotBear(bearOnFloor, flatDistance);
        if (!useSuspicion)
        {
            if (spotted)
            {
                EnterChase();
                return;
            }
        }
        else
        {
            if (spotted)
            {
                // closer bear is noticed faster, a loud one faster still
                float rate = 1f / Mathf.Max(noticeSeconds, 0.05f);
                float closeness = Mathf.Clamp01(1f - flatDistance / Mathf.Max(detectRange, 0.1f));
                rate = rate * (1f + closeness * 2f);
                if (_bearVelocity.magnitude > hearSpeed)
                {
                    rate = rate * 2f;
                }

                _suspicion = Mathf.Min(1f, _suspicion + rate * Time.deltaTime);
            }
            else
            {
                _suspicion = Mathf.Max(0f, _suspicion - Time.deltaTime / Mathf.Max(suspicionDecaySeconds, 0.05f));
            }

            // full means the chase starts
            if (_suspicion >= 1f)
            {
                _suspicion = 0f;
                _watching = false;
                EnterChase();
                return;
            }

            // lamp warms from cyan to red as the suspicion grows
            if (_suspicion > 0.05f)
            {
                SetLamp(Color.Lerp(Color.cyan, Color.red, _suspicion));
            }

            // a lot of suspicion means stop and watch, a little keeps it patrolling
            if (_suspicion > 0.3f)
            {
                _watching = true;
                _agent.isStopped = true;
                return;
            }

            // suspicion dropped, carry on patrolling
            if (_watching)
            {
                _watching = false;
                _agent.isStopped = false;
            }

            // fully calm again
            if (_suspicion <= 0.05f)
            {
                SetLamp(Color.cyan);
            }
        }

        // count time spent far away from bear
        if (flatDistance > tetherRange)
        {
            _farTimer += Time.deltaTime;
        }
        else
        {
            _farTimer = 0f;
        }

        // too far for too long, travel toward bear
        if (_farTimer >= tetherSeconds && !_relocating)
        {
            StartRelocate();
            return;
        }

        // while hunting from far away, keep heading to where the bear is now
        if (_relocating)
        {
            RefreshPathToBear(false);

            // close enough, patrol around here and let sight take over
            if (flatDistance < huntStopDistance)
            {
                FinishRelocate();
            }

            return;
        }

        // at a patrol point, wait then pick the next one
        if (ReachedDestination())
        {
            _pauseTimer += Time.deltaTime;

            if (_pauseTimer >= patrolPause)
            {
                _pauseTimer = 0f;
                PickPatrolPoint();
            }
        }
    }

    // follow bear while it stays on the floor
    private void UpdateChase(bool bearOnFloor, float flatDistance)
    {
        // bear climbed furniture, lurk near it
        if (!bearOnFloor)
        {
            EndDash();
            _state = State.Lurk;
            _lurkTimer = 0f;
            _prowlTimer = prowlInterval;
            _agent.speed = lurkSpeed;
            _agent.autoBraking = true;
            SetLamp(Color.yellow);
            return;
        }

        // remember where bear was last in view
        if (CanSeeBear())
        {
            _lastSeen = _player.transform.position;
        }

        // bear got far away, go check last seen spot
        if (flatDistance > loseRange)
        {
            EndDash();
            EnterSearch();
            return;
        }

        // lunge when close with a clear view
        UpdateDash(flatDistance);

        // aim ahead of the bear so it cuts it off
        RefreshPathToBear(true);
    }

    // short burst of speed when close, then a cooldown
    private void UpdateDash(float flatDistance)
    {
        // cooldown ticks down
        if (_dashCooldownTimer > 0f)
        {
            _dashCooldownTimer -= Time.deltaTime;
        }

        // lunge in progress
        if (_dashTimer > 0f)
        {
            _dashTimer -= Time.deltaTime;

            // lunge over, back to normal chase
            if (_dashTimer <= 0f)
            {
                EndDash();
            }

            return;
        }

        // start a lunge if close, in view and off cooldown
        if (_dashCooldownTimer <= 0f && flatDistance < dashRange && CanSeeBear())
        {
            _dashTimer = dashSeconds;
            _dashCooldownTimer = dashCooldown;
            _agent.speed = dashSpeed;

            // high acceleration so the burst is instant
            _agent.acceleration = _baseAcceleration * 4f;

            // white means lunge
            SetLamp(Color.white);
        }
    }

    // go back to chase speed after a lunge
    private void EndDash()
    {
        _dashTimer = 0f;
        _agent.speed = chaseSpeed;
        _agent.acceleration = _baseAcceleration;
        SetLamp(Color.red);
    }

    // bear is on furniture, go to the closest reachable point and wait
    private void UpdateLurk(bool bearOnFloor, float flatDistance)
    {
        // bear came back down close by and in view
        if (CanSpotBear(bearOnFloor, flatDistance))
        {
            EnterChase();
            return;
        }

        // far from the bear, close in first
        if (flatDistance > prowlRadius * 2f)
        {
            RefreshPathToBear(false);
        }
        else
        {
            // close, circle around under the bear instead of sitting still
            Prowl();
        }

        // give up after a while
        _lurkTimer += Time.deltaTime;
        if (_lurkTimer >= lurkSeconds)
        {
            EnterSearch();
        }
    }

    // pick a new point near the bear every prowlInterval seconds
    private void Prowl()
    {
        _prowlTimer += Time.deltaTime;

        if (_prowlTimer < prowlInterval)
        {
            return;
        }

        _prowlTimer = 0f;

        // random point around the bear on the roomba floor height
        Vector2 circle = Random.insideUnitCircle * prowlRadius;
        Vector3 bearPos = _player.transform.position;
        Vector3 target = new Vector3(bearPos.x + circle.x, transform.position.y, bearPos.z + circle.y);

        NavMeshHit hit;
        if (NavMesh.SamplePosition(target, out hit, 1.5f, NavMesh.AllAreas))
        {
            _agent.SetDestination(hit.position);
        }
    }

    // walk to last seen spot, wait there, then patrol again
    private void UpdateSearch(bool bearOnFloor, float flatDistance)
    {
        // spotted bear again
        if (CanSpotBear(bearOnFloor, flatDistance))
        {
            EnterChase();
            return;
        }

        // frozen beat right after losing the bear
        if (_beatTimer > 0f)
        {
            _beatTimer -= Time.deltaTime;

            // beat over, walk off calmly as if nothing happened
            if (_beatTimer <= 0f)
            {
                _agent.isStopped = false;
                SetLamp(Color.cyan);
            }

            return;
        }

        // wait once at the spot
        if (ReachedDestination())
        {
            _searchTimer += Time.deltaTime;

            if (_searchTimer >= searchSeconds)
            {
                EnterPatrol();
            }
        }
    }

    // switch to chase
    private void EnterChase()
    {
        // chase starts with bear in view
        _lastSeen = _player.transform.position;

        // tell roombas on patrol nearby where the bear is
        AlertOthers(_lastSeen);
        _suspicion = 0f;
        _watching = false;

        _relocating = false;
        _farTimer = 0f;
        _beatTimer = 0f;
        _agent.isStopped = false;
        _state = State.Chase;
        _agent.speed = chaseSpeed;

        // no easing off near the target, it charges
        _agent.autoBraking = false;

        // makes the first path refresh happen right away
        _repathTimer = repathInterval;

        SetLamp(Color.red);
    }

    // sends nearby patrolling roombas to the spot where the bear was seen
    private void AlertOthers(Vector3 spot)
    {
        for (int i = 0; i < _all.Count; i++)
        {
            VacuumEnemy other = _all[i];
            if (other == null || other == this)
            {
                continue;
            }

            // only roombas that are just wandering
            if (other._state != State.Patrol)
            {
                continue;
            }

            Vector3 gap = other.transform.position - transform.position;
            gap.y = 0f;
            if (gap.magnitude > alertRadius)
            {
                continue;
            }

            other.ReceiveAlert(spot);
        }
    }

    // goes to check the spot another roomba reported, at searching speed and without the calm pause
    private void ReceiveAlert(Vector3 spot)
    {
        _lastSeen = spot;
        _suspicion = 0f;
        _watching = false;
        EnterSearch();

        // still in search means a path was found
        if (_state == State.Search)
        {
            _beatTimer = 0f;
            _agent.isStopped = false;
            _agent.speed = searchSpeed;
        }
    }

    // switch to patrol
    private void EnterPatrol()
    {
        _relocating = false;
        _farTimer = 0f;
        _beatTimer = 0f;
        _agent.isStopped = false;
        _state = State.Patrol;
        _agent.speed = patrolSpeed;
        _agent.autoBraking = true;
        _pauseTimer = 0f;

        SetLamp(Color.cyan);
        PickPatrolPoint();
    }

    // switch to search, head to last place bear was seen
    private void EnterSearch()
    {
        _relocating = false;
        _farTimer = 0f;
        _state = State.Search;
        _searchTimer = 0f;
        _agent.speed = investigateSpeed;
        _agent.autoBraking = true;

        // stop dead for a moment, the calm after the chase
        _beatTimer = lostBeatSeconds;
        _agent.isStopped = true;

        // orange
        SetLamp(new Color(1f, 0.5f, 0f));

        // nearest NavMesh point to last seen spot
        NavMeshHit hit;
        if (NavMesh.SamplePosition(_lastSeen, out hit, 2f, NavMesh.AllAreas))
        {
            _agent.SetDestination(hit.position);
        }
        else
        {
            // nowhere to go, just patrol
            EnterPatrol();
        }
    }

    // bear is far away, head toward it at searchSpeed and keep tracking it
    private void StartRelocate()
    {
        _relocating = true;
        _agent.speed = searchSpeed;
        _farTimer = 0f;

        // first path right away
        _repathTimer = repathInterval;
    }

    // arrived near the bear, make this area the new patrol area
    private void FinishRelocate()
    {
        _relocating = false;
        _farTimer = 0f;
        _agent.speed = patrolSpeed;

        // random offset around bear
        Vector2 circle = Random.insideUnitCircle * relocateRadius;
        Vector3 bearPos = _player.transform.position;
        Vector3 target = new Vector3(bearPos.x + circle.x, transform.position.y, bearPos.z + circle.y);

        // patrol center moves too, so wandering stays near the bear
        NavMeshHit hit;
        if (NavMesh.SamplePosition(target, out hit, 3f, NavMesh.AllAreas))
        {
            _startPos = hit.position;
        }
        else
        {
            _startPos = transform.position;
        }

        PickPatrolPoint();
    }

    // pick a random reachable point near patrol center
    private void PickPatrolPoint()
    {
        // random offset around patrol center
        Vector2 circle = Random.insideUnitCircle * patrolRadius;
        Vector3 target = _startPos + new Vector3(circle.x, 0f, circle.y);

        NavMeshHit hit;
        if (NavMesh.SamplePosition(target, out hit, 2f, NavMesh.AllAreas))
        {
            _agent.SetDestination(hit.position);
        }
    }

    // true if bear is on floor, close enough and in view
    private bool CanSpotBear(bool bearOnFloor, float flatDistance)
    {
        // must be on floor
        if (!bearOnFloor)
        {
            return false;
        }

        // must be close
        if (flatDistance >= detectRange)
        {
            return false;
        }

        // a loud bear close by is heard through walls, but still has to be reachable
        if (CanHearBear(flatDistance))
        {
            return PathIsShort(flatDistance);
        }

        // must be in view
        if (!CanSeeBear())
        {
            return false;
        }

        // must be reachable without a long detour
        return PathIsShort(flatDistance);
    }

    // true if the bear is close and moving fast over the ground, sprinting makes the noise
    private bool CanHearBear(float flatDistance)
    {
        if (!useHearing)
        {
            return false;
        }

        if (flatDistance >= hearRange)
        {
            return false;
        }

        return _bearVelocity.magnitude > hearSpeed;
    }

    // last answer of the walking distance check and the time left until the next one
    private bool _pathShort = true;
    private float _pathTimer;

    // true if the walk to the bear is not much longer than the straight distance
    // checked every pathCheckInterval seconds, in between the last answer is used
    private bool PathIsShort(float flatDistance)
    {
        if (!requirePathNearby)
        {
            return true;
        }

        _pathTimer -= Time.deltaTime;
        if (_pathTimer > 0f)
        {
            return _pathShort;
        }

        _pathTimer = pathCheckInterval;

        // bear spot on the NavMesh, if there is none close by do not block the spot
        NavMeshHit bearHit;
        if (!NavMesh.SamplePosition(_player.transform.position, out bearHit, 0.5f, NavMesh.AllAreas))
        {
            _pathShort = true;
            return true;
        }

        // path for this agent type, the roombas have their own small type
        NavMeshQueryFilter filter = new NavMeshQueryFilter();
        filter.agentTypeID = _agent.agentTypeID;
        filter.areaMask = _agent.areaMask;

        NavMeshPath path = new NavMeshPath();
        bool found = NavMesh.CalculatePath(transform.position, bearHit.position, filter, path);

        // no full path means it cannot get there
        if (!found || path.status != NavMeshPathStatus.PathComplete)
        {
            _pathShort = false;
            return false;
        }

        // add up the legs of the path
        float length = 0f;
        for (int i = 1; i < path.corners.Length; i++)
        {
            length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        }

        // small extra so a bear right next to it never fails on rounding
        _pathShort = length <= flatDistance * maxPathRatio + 0.5f;
        return _pathShort;
    }

    // true if nothing solid sits between roomba and bear
    private bool CanSeeBear()
    {
        // sight check turned off
        if (!requireLineOfSight)
        {
            return true;
        }

        // line from roomba to bear at sight height
        Vector3 from = transform.position + Vector3.up * sightHeight;
        Vector3 to = _player.transform.position + Vector3.up * sightHeight;

        // nothing in the way
        RaycastHit hit;
        if (!Physics.Linecast(from, to, out hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return true;
        }

        // hitting roomba itself or bear still counts as clear
        if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(_player.transform))
        {
            return true;
        }

        // hit a wall or a prop
        return false;
    }

    // true if bear is standing on this roomba
    private bool BearIsOnTopOfMe()
    {
        // ray starts just above bear feet
        Vector3 feet = _player.transform.position + Vector3.up * 0.05f;

        // roomba sits on Ignore Raycast layer so check all layers
        RaycastHit under;
        if (!Physics.Raycast(feet, Vector3.down, out under, 0.15f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        // true if the thing under bear belongs to this roomba
        return under.transform.IsChildOf(transform);
    }

    // true when agent finished its path
    private bool ReachedDestination()
    {
        return !_agent.pathPending && _agent.remainingDistance <= 0.3f;
    }

    // send agent toward bear every repathInterval seconds
    // aimAhead true means aim where the bear is heading, not where it is
    private void RefreshPathToBear(bool aimAhead)
    {
        _repathTimer += Time.deltaTime;

        if (_repathTimer < repathInterval)
        {
            return;
        }

        _repathTimer = 0f;

        // default is straight at the bear
        Vector3 target = _player.transform.position;

        if (aimAhead)
        {
            // lead shrinks when close so it never overshoots
            float distance = Vector3.Distance(transform.position, target);
            float lead = Mathf.Min(leadSeconds, distance / chaseSpeed);
            Vector3 ahead = target + _bearVelocity * lead;

            // use the point only if it is on the NavMesh close by
            NavMeshHit hit;
            if (NavMesh.SamplePosition(ahead, out hit, 0.5f, NavMesh.AllAreas))
            {
                target = hit.position;
            }
        }

        _agent.SetDestination(target);
    }

    // stop and tell the game manager
    private void CatchBear()
    {
        _state = State.Caught;
        _agent.ResetPath();
        SetLamp(Color.red);

        Debug.Log("VacuumEnemy: caught the bear");

        // game manager listens to this
        OnCaughtPlayer.Invoke();
    }

    // set lamp emission and base color
    private void SetLamp(Color color)
    {
        // no lamp assigned
        if (lampRenderer == null)
        {
            return;
        }

        lampRenderer.material.EnableKeyword("_EMISSION");
        lampRenderer.material.SetColor("_EmissionColor", color * 2f);
        lampRenderer.material.SetColor("_BaseColor", color);
    }

    // show ranges when selected in editor
    void OnDrawGizmosSelected()
    {
        // yellow is detect range
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);

        // red is catch range
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, catchDistance);
    }
}
