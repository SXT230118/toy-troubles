using StarterAssets;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ToyTroubles.Player
{
    // Third-person walk / run / jump for the teddy bear.
    // Uses the Starter Assets input (StarterAssetsInputs + PlayerInput), so WASD/left stick moves,
    // Shift / left trigger runs (or click the left stick to toggle running), Space / A (Cross) jumps, and the
    // mouse / right stick turns the camera. A half-pushed stick walks slower.
    // The bear model with its Animator can sit on this object or on any child.
    //
    // Animator parameters (Bear.controller):
    //   Speed          float    horizontal speed in units/s (blends Idle at 0, Walk at MoveSpeed, Run at SprintSpeed)
    //   Grounded       bool
    //   Jump           trigger  fired on take-off
    //   FreeFall       bool     true after falling off a ledge for FallTimeout seconds
    //   JumpAnimSpeed  float    stretches the Jump clip to the time spent in the air
    //   LocomotionAnimSpeed  float  playback speed of the idle/walk/run blend (WalkCycleSpeed..RunCycleSpeed)
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(StarterAssetsInputs))]
    public class BearController : MonoBehaviour
    {
        [Header("Movement")]
        [Tooltip("Walk speed in units/s")]
        public float MoveSpeed = 2.0f;

        [Tooltip("Run speed (sprint held) in units/s")]
        public float SprintSpeed = 4.5f;

        [Tooltip("How fast speed changes. Higher = snappier")]
        public float SpeedChangeRate = 10.0f;

        [Tooltip("Time to turn to face the move direction")]
        [Range(0.0f, 0.3f)]
        public float RotationSmoothTime = 0.1f;

        [Tooltip("How much the bear can steer while in the air (0 = none, 1 = full)")]
        [Range(0f, 1f)]
        public float AirControl = 0.6f;

        [Header("Stamina")]
        [Tooltip("Sprinting drains stamina. Off = unlimited sprint")]
        public bool UseStamina = true;

        [Tooltip("Seconds of non-stop sprinting from a full bar to empty")]
        public float SprintDuration = 3f;

        [Tooltip("Seconds after you stop sprinting before stamina starts coming back")]
        public float RegenDelay = 0.5f;

        [Tooltip("Seconds to refill from empty to full")]
        public float RegenDuration = 2.5f;

        [Tooltip("After running out, the bear can't sprint again until stamina is back to this fraction")]
        [Range(0f, 1f)] public float RecoverThreshold = 0.35f;

        [Tooltip("Show a small stamina bar at the bottom of the screen")]
        public bool ShowStaminaBar = true;

        [Header("Jump")]
        [Tooltip("Jump height in units")]
        public float JumpHeight = 1.2f;

        [Tooltip("Gravity in units/s². Engine default is -9.81")]
        public float Gravity = -15.0f;

        [Tooltip("Still allowed to jump this long after walking off an edge")]
        public float CoyoteTime = 0.1f;

        [Tooltip("A jump pressed this long before landing still happens on landing")]
        public float JumpBufferTime = 0.15f;

        [Tooltip("Minimum time between jumps")]
        public float JumpCooldown = 0.1f;

        [Tooltip("Time in the air before the fall animation plays (stops it flickering on steps)")]
        public float FallTimeout = 0.15f;

        [Header("Ground check")]
        public bool Grounded = true;

        [Tooltip("Optional extra check below the feet. Leave empty to use only the CharacterController")]
        public LayerMask GroundLayers;

        public float GroundedOffset = -0.05f;
        public float GroundedRadius = 0.2f;

        [Header("Camera")]
        [Tooltip("The object the Cinemachine camera follows (PlayerCameraRoot)")]
        public GameObject CinemachineCameraTarget;

        public float TopClamp = 70.0f;
        public float BottomClamp = -30.0f;
        public bool LockCameraPosition;

        [Header("Animation")]
        [Tooltip("Found on this object or its children if empty")]
        public Animator Animator;

        [Tooltip("Speed the jump clip up or down so it lasts exactly as long as the jump")]
        public bool MatchJumpAnimationToAirTime = true;

        [Tooltip("Playback speed of the walk cycle. Higher = quicker steps, so even short moves show both legs")]
        [Range(0.5f, 3f)] public float WalkCycleSpeed = 1.8f;

        [Tooltip("Playback speed of the run cycle")]
        [Range(0.5f, 3f)] public float RunCycleSpeed = 1.4f;

        // state
        float _speed;
        float _animSpeed;
        float _verticalVelocity;

        // true only when the controller really rests on something below, not when the wide ground sphere just touches a wall or ledge
        bool _supported;
        float _targetRotation;
        float _rotationVelocity;
        Vector3 _moveDirection;
        float _lastGroundedTime = float.NegativeInfinity;
        float _lastJumpPressedTime = float.NegativeInfinity;
        float _lastJumpTime = float.NegativeInfinity;
        float _airTime;
        bool _jumping;
        float _cameraYaw;
        float _cameraPitch;
        const float TerminalVelocity = -53f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int JumpId = Animator.StringToHash("Jump");
        static readonly int FreeFallId = Animator.StringToHash("FreeFall");
        static readonly int JumpAnimSpeedId = Animator.StringToHash("JumpAnimSpeed");
        static readonly int LocomotionAnimSpeedId = Animator.StringToHash("LocomotionAnimSpeed");
        float _jumpClipLength = -1f;
        bool _stickRunToggled;
        float _stamina = 1f;
        float _lastSprintTime = float.NegativeInfinity;
        bool _exhausted;

        // 0..1, for UI
        public float Stamina01 => _stamina;
        // true from running out until stamina is back to RecoverThreshold
        public bool Exhausted => _exhausted;

        CharacterController _controller;
        StarterAssetsInputs _input;
        Transform _camera;
#if ENABLE_INPUT_SYSTEM
        PlayerInput _playerInput;
#endif

        bool IsMouse
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return _playerInput != null && _playerInput.currentControlScheme == "KeyboardMouse";
#else
                return false;
#endif
            }
        }

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<StarterAssetsInputs>();
#if ENABLE_INPUT_SYSTEM
            _playerInput = GetComponent<PlayerInput>();
#endif
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            if (Animator != null) Animator.applyRootMotion = false;
            if (UseStamina && ShowStaminaBar && GetComponent<StaminaBar>() == null)
                gameObject.AddComponent<StaminaBar>();
            if (GetComponent<ToyTroubles.Polish.BearDust>() == null)
                gameObject.AddComponent<ToyTroubles.Polish.BearDust>();

            var cam = GameObject.FindGameObjectWithTag("MainCamera");
            if (cam != null) _camera = cam.transform;
        }

        void Start()
        {
            if (CinemachineCameraTarget != null)
                _cameraYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;
            _targetRotation = transform.eulerAngles.y;
        }

        void Update()
        {
            GroundCheck();
            ReadJumpInput();
            JumpAndGravity();
            Move();
            UpdateAnimator();
        }

        void LateUpdate() => CameraRotation();

        void GroundCheck()
        {
            bool grounded = _controller.isGrounded;
            _supported = grounded;
            if (!grounded && GroundLayers.value != 0)
            {
                var p = transform.position + Vector3.up * -GroundedOffset;
                grounded = Physics.CheckSphere(p, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);
            }

            // Moving up through a jump doesn't count as grounded, even when brushing a ledge.
            if (_jumping && _verticalVelocity > 0f) grounded = false;

            Grounded = grounded;
            if (Grounded)
            {
                _lastGroundedTime = Time.time;
                _airTime = 0f;
                _jumping = false;
            }
            else
            {
                _airTime += Time.deltaTime;
            }
        }

        // Turns the held jump bool from the input into a single press, kept for JumpBufferTime.
        void ReadJumpInput()
        {
            if (_input.jump)
            {
                _lastJumpPressedTime = Time.time;
                _input.jump = false;
            }
        }

        void JumpAndGravity()
        {
            bool canJump = Time.time - _lastGroundedTime <= CoyoteTime
                           && Time.time - _lastJumpTime >= JumpCooldown
                           && !_jumping;
            bool wantsJump = Time.time - _lastJumpPressedTime <= JumpBufferTime;

            if (canJump && wantsJump)
            {
                // v = sqrt(2 * g * h) reaches exactly JumpHeight
                _verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                _jumping = true;
                Grounded = false;
                _lastJumpTime = Time.time;
                _lastJumpPressedTime = float.NegativeInfinity;
                _lastGroundedTime = float.NegativeInfinity;
                ToyTroubles.Audio.Sfx.Play(ToyTroubles.Audio.Sfx.Jump, 1f, Random.Range(0.95f, 1.08f));
                if (Animator != null)
                {
                    Animator.SetFloat(JumpAnimSpeedId, JumpAnimationSpeed());
                    Animator.SetTrigger(JumpId);
                }
            }
            else if (Grounded && _supported && _verticalVelocity < 0f)
            {
                // small push down keeps the controller snapped to the ground and isGrounded true
                // only when really standing, a ground sphere touching a ledge or wall must not hold the bear in the air
                _verticalVelocity = -2f;
            }

            // sphere only grounding still lets the bear jump, but gravity keeps pulling so it falls off ledges
            if (!Grounded || !_supported || _verticalVelocity > 0f)
                _verticalVelocity = Mathf.Max(_verticalVelocity + Gravity * Time.deltaTime, TerminalVelocity);

            // bonk: stop rising when the head hits a ceiling
            if (_verticalVelocity > 0f && (_controller.collisionFlags & CollisionFlags.Above) != 0)
                _verticalVelocity = 0f;
        }

        // Plays the jump clip over the real time in the air (up and back down to the same height),
        // so take-off and landing line up whatever JumpHeight and Gravity are.
        float JumpAnimationSpeed()
        {
            if (!MatchJumpAnimationToAirTime) return 1f;
            if (_jumpClipLength < 0f)
            {
                _jumpClipLength = 0f;
                var rac = Animator.runtimeAnimatorController;
                if (rac != null)
                    foreach (var clip in rac.animationClips)
                        if (clip.name.ToLowerInvariant().Contains("jump")) { _jumpClipLength = clip.length; break; }
            }
            if (_jumpClipLength <= 0f) return 1f;
            float airTime = 2f * Mathf.Sqrt(2f * JumpHeight / Mathf.Max(0.01f, -Gravity));
            return Mathf.Clamp(_jumpClipLength / Mathf.Max(airTime, 0.01f), 0.5f, 3f);
        }

        void Move()
        {
            Vector2 move = _input.move;
            bool hasInput = move.sqrMagnitude > 0.0001f;
            bool gamepad = !IsMouse;

            // gamepad: clicking the left stick toggles running until the stick is let go
            if (!hasInput) _stickRunToggled = false;
#if ENABLE_INPUT_SYSTEM
            else if (gamepad && Gamepad.current != null && Gamepad.current.leftStickButton.wasPressedThisFrame)
                _stickRunToggled = !_stickRunToggled;
#endif
            bool running = (_input.sprint || _stickRunToggled) && hasInput && !(UseStamina && _exhausted);
            UpdateStamina(running);
            if (UseStamina && _exhausted) { running = false; _stickRunToggled = false; }

            // a stick pushed halfway walks at half speed; keys are always full
            float inputMagnitude = _input.analogMovement || gamepad ? Mathf.Clamp01(move.magnitude) : 1f;
            float targetSpeed = hasInput ? (running ? SprintSpeed : MoveSpeed) * inputMagnitude : 0f;

            float rate = Grounded ? SpeedChangeRate : SpeedChangeRate * AirControl;
            _speed = Mathf.MoveTowards(_speed, targetSpeed, rate * Mathf.Max(SprintSpeed, 0.01f) * Time.deltaTime);

            if (hasInput)
            {
                float camYaw = _camera != null ? _camera.eulerAngles.y : 0f;
                _targetRotation = Mathf.Atan2(move.x, move.y) * Mathf.Rad2Deg + camYaw;
                float smooth = Grounded ? RotationSmoothTime : RotationSmoothTime / Mathf.Max(AirControl, 0.05f);
                float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity, smooth);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                Vector3 wanted = Quaternion.Euler(0f, _targetRotation, 0f) * Vector3.forward;
                // on the ground the bear goes where you point; in the air it only partly steers
                _moveDirection = Grounded
                    ? wanted
                    : Vector3.Slerp(_moveDirection, wanted, AirControl * 10f * Time.deltaTime).normalized;
            }

            Vector3 velocity = _moveDirection * _speed + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
        }

        // Sprinting drains the bar; it refills RegenDelay after letting go. Running it empty locks
        // sprint until it's back to RecoverThreshold, so tapping Shift can't keep a sprint going.
        void UpdateStamina(bool sprinting)
        {
            if (!UseStamina) { _stamina = 1f; _exhausted = false; return; }

            if (sprinting)
            {
                _lastSprintTime = Time.time;
                _stamina -= Time.deltaTime / Mathf.Max(SprintDuration, 0.01f);
                if (_stamina <= 0f) { _stamina = 0f; _exhausted = true; }
            }
            else if (Time.time - _lastSprintTime >= RegenDelay)
            {
                _stamina = Mathf.Min(1f, _stamina + Time.deltaTime / Mathf.Max(RegenDuration, 0.01f));
            }

            if (_exhausted && _stamina >= RecoverThreshold) _exhausted = false;
        }

        void UpdateAnimator()
        {
            if (Animator == null) return;
            _animSpeed = Mathf.Lerp(_animSpeed, _speed, Time.deltaTime * SpeedChangeRate);
            if (_animSpeed < 0.01f) _animSpeed = 0f;
            Animator.SetFloat(SpeedId, _animSpeed);
            // idle at normal speed, walk cycle at WalkCycleSpeed, sliding to RunCycleSpeed as it speeds up to a run
            float cycle = _animSpeed <= MoveSpeed
                ? Mathf.Lerp(1f, WalkCycleSpeed, Mathf.InverseLerp(0f, MoveSpeed, _animSpeed))
                : Mathf.Lerp(WalkCycleSpeed, RunCycleSpeed, Mathf.InverseLerp(MoveSpeed, SprintSpeed, _animSpeed));
            Animator.SetFloat(LocomotionAnimSpeedId, cycle);
            Animator.SetBool(GroundedId, Grounded);
            Animator.SetBool(FreeFallId, !Grounded && !_jumping && _airTime > FallTimeout);
        }

        void CameraRotation()
        {
            if (CinemachineCameraTarget == null) return;
            if (_input.look.sqrMagnitude >= 0.01f && !LockCameraPosition)
            {
                float mult = IsMouse ? 1f : Time.deltaTime;
                _cameraYaw += _input.look.x * mult;
                _cameraPitch += _input.look.y * mult;
            }

            _cameraYaw = ClampAngle(_cameraYaw, float.MinValue, float.MaxValue);
            _cameraPitch = ClampAngle(_cameraPitch, BottomClamp, TopClamp);
            CinemachineCameraTarget.transform.rotation = Quaternion.Euler(_cameraPitch, _cameraYaw, 0f);
        }

        static float ClampAngle(float a, float min, float max)
        {
            if (a < -360f) a += 360f;
            if (a > 360f) a -= 360f;
            return Mathf.Clamp(a, min, max);
        }

        void OnDrawGizmosSelected()
        {
            if (GroundLayers.value == 0) return;
            Gizmos.color = Grounded ? new Color(0f, 1f, 0f, 0.35f) : new Color(1f, 0f, 0f, 0.35f);
            Gizmos.DrawSphere(transform.position + Vector3.up * -GroundedOffset, GroundedRadius);
        }
    }
}
