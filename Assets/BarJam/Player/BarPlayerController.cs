using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BarJam
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(BarWeapons), typeof(BarRunState))]
    public sealed class BarPlayerController : MonoBehaviour
    {
        private const float MaxMovementFrame = 0.1f;
        private const float MaxMovementStep = 1f / 30f;
        private const float MaxFallSpeed = 35f;

        [SerializeField] private InputActionAsset input;
        [SerializeField] private Camera view;

        [Header("Visée")]
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;
        [SerializeField, Min(1f)] private float stickTurnSpeed = 180f;

        [Header("Déplacement")]
        [SerializeField, Min(0f)] private float walkSpeed = 5.7f;
        [SerializeField, Min(0f)] private float sprintSpeed = 8.5f;
        [SerializeField, Min(0.01f)] private float gravity = 22f;

        [Header("Glissade")]
        [SerializeField, Min(0.01f)] private float slideSpeed = 11f;
        [SerializeField, Min(0.1f)] private float slideHeight = 0.9f;
        [SerializeField, Min(0f)] private float slideReach = 0.6f;
        [SerializeField, Min(0f)] private float maxTableHeight = 1.25f;

        private readonly Collider[] nearbySurfaces = new Collider[16];
        private CharacterController motor;
        private BarWeapons weapons;
        private BarRunState run;
        private InputActionAsset actions;
        private InputActionMap playerMap;
        private InputAction move;
        private InputAction look;
        private InputAction slide;
        private InputAction sprint;
        private InputAction fire;
        private InputAction aim;
        private InputAction previous;
        private InputAction next;
        private InputAction cycleWeapon;
        private float standingHeight;
        private float standingEyeHeight;
        private float pitch;
        private float verticalSpeed;
        private float slideDistance;
        private float slideRequestedUntil = float.NegativeInfinity;
        private Vector3 slideDirection;
        private bool restarting;

        private void Awake()
        {
            motor = GetComponent<CharacterController>();
            // Moving scene colliders can overlap the capsule. Use the movement sweep without native depenetration.
            motor.enableOverlapRecovery = false;
            weapons = GetComponent<BarWeapons>();
            run = GetComponent<BarRunState>();
            standingHeight = motor.height;
            standingEyeHeight = view.transform.localPosition.y;

            actions = Instantiate(input);
            playerMap = actions.FindActionMap("Player", true);
            move = playerMap.FindAction("Move", true);
            look = playerMap.FindAction("Look", true);
            slide = playerMap.FindAction("Slide", true);
            sprint = playerMap.FindAction("Sprint", true);
            fire = playerMap.FindAction("Attack", true);
            aim = playerMap.FindAction("Aim", true);
            previous = playerMap.FindAction("Previous", true);
            next = playerMap.FindAction("Next", true);
            cycleWeapon = playerMap.FindAction("CycleWeapon", true);
        }

        private void OnEnable()
        {
            playerMap.Enable();
            SetCursorLock(true);
        }

        private void OnDisable()
        {
            playerMap.Disable();
            weapons.ResetAim();
            SetCursorLock(false);
        }

        private void OnDestroy()
        {
            Destroy(actions);
        }

        private void Update()
        {
            KeepOnGround();
            if (run.IsGameOver)
            {
                weapons.ResetAim();
                SetCursorLock(false);
                if (!restarting && (Keyboard.current?.rKey.wasPressedThisFrame == true ||
                                    Gamepad.current?.startButton.wasPressedThisFrame == true))
                {
                    int sceneIndex = gameObject.scene.buildIndex;
                    if (sceneIndex >= 0)
                    {
                        restarting = true;
                        SceneManager.LoadSceneAsync(sceneIndex);
                    }
                }

                return;
            }

            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                SetCursorLock(false);

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                weapons.ResetAim();
                if (Mouse.current?.leftButton.wasPressedThisFrame == true)
                    SetCursorLock(true);

                return;
            }

            if (Time.timeScale <= 0f)
                return;

            float deltaTime = Time.unscaledDeltaTime;
            float wheel = cycleWeapon.ReadValue<float>();
            if (wheel != 0f)
                weapons.SelectRelative(wheel > 0f ? 1 : -1);
            else if (previous.WasPressedThisFrame())
                weapons.SelectRelative(-1);
            else if (next.WasPressedThisFrame())
                weapons.SelectRelative(1);

            weapons.UpdateAim(aim.IsPressed(), deltaTime);
            RotateView(deltaTime);
            Move(deltaTime);
            weapons.TryFire(fire.WasPressedThisFrame(), fire.IsPressed());
        }

        private void RotateView(float deltaTime)
        {
            Vector2 aim = look.ReadValue<Vector2>();
            float sensitivity = (look.activeControl?.device is Pointer ? mouseSensitivity : stickTurnSpeed * deltaTime) *
                weapons.AimSensitivity;
            transform.Rotate(0f, aim.x * sensitivity, 0f);
            pitch = Mathf.Clamp(pitch - aim.y * sensitivity, -85f, 85f);
            view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void Move(float deltaTime)
        {
            if (!float.IsFinite(deltaTime) || deltaTime <= 0f)
                return;

            deltaTime = Mathf.Min(deltaTime, 0.05f);          // a long frame must not push the controller through the floor

            Vector2 inputDirection = move.ReadValue<Vector2>();
            Vector3 direction = Vector3.ClampMagnitude(transform.right * inputDirection.x + transform.forward * inputDirection.y, 1f);
            if (slideDistance <= 0f && slide.WasPressedThisFrame())
                slideRequestedUntil = Time.unscaledTime + 0.15f;

            if (motor.isGrounded && Time.unscaledTime <= slideRequestedUntil)
            {
                Vector3 approach = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
                TryStartTableSlide(approach);
            }

            float remaining = Mathf.Min(deltaTime, MaxMovementFrame);
            while (remaining > 0f)
            {
                float step = Mathf.Min(remaining, MaxMovementStep);
                MoveStep(direction, step);
                remaining -= step;
            }
        }

        private void MoveStep(Vector3 direction, float deltaTime)
        {
            if (slideDistance > 0f)
            {
                float step = Mathf.Min(slideDistance, slideSpeed * deltaTime);
                CollisionFlags collision = MoveMotor(slideDirection * step);
                slideDistance = (collision & CollisionFlags.Sides) != 0 ? 0f : slideDistance - step;
                return;
            }

            StandUp(deltaTime);
            float speed = motor.height < standingHeight ? walkSpeed * 0.65f : sprint.IsPressed() ? sprintSpeed : walkSpeed;
            if (!hasGroundedPosition)
            {
                lastGroundedPosition = transform.position;            // the starting place is a safe one
                hasGroundedPosition = true;
            }
            if (motor.isGrounded)
                verticalSpeed = -2f;
            verticalSpeed = Mathf.Max(-MaxFallSpeed, verticalSpeed - gravity * deltaTime);
            MoveMotor((direction * speed + Vector3.up * verticalSpeed) * deltaTime);
        }

        private CollisionFlags MoveMotor(Vector3 displacement)
        {
            if (!float.IsFinite(displacement.sqrMagnitude))
            {
                verticalSpeed = 0f;
                slideDistance = 0f;
                return CollisionFlags.Sides;
            }

            Vector3 previousPosition = transform.position;
            CollisionFlags flags = motor.Move(displacement);
            if (float.IsFinite(motor.velocity.sqrMagnitude) && (transform.position - previousPosition).sqrMagnitude <= 16f)
                return flags;

            // Recreate the native controller at its last position if the physics move corrupts its pose.
            motor.enabled = false;
            transform.position = previousPosition;
            motor.enabled = true;
            verticalSpeed = 0f;
            slideDistance = 0f;
            return CollisionFlags.Sides;
        }

        private Vector3 lastGroundedPosition;
        private bool hasGroundedPosition;

        // remembers the last place the player stood on, and brings him back there if he ever falls out of the world
        private void KeepOnGround()
        {
            if (!hasGroundedPosition)
            {
                lastGroundedPosition = transform.position;            // the starting place is a safe one
                hasGroundedPosition = true;
            }

            if (transform.position.y < -5f)
            {
                motor.enabled = false;
                transform.position = lastGroundedPosition;
                motor.enabled = true;
                verticalSpeed = 0f;
                Physics.SyncTransforms();
            }
            else if (motor.isGrounded && transform.position.y > -1f)
            {
                lastGroundedPosition = transform.position;
            }
        }

        /// <summary>Cancels the fall speed (after a teleport).</summary>
        public void StopFalling() => verticalSpeed = 0f;

        private void TryStartTableSlide(Vector3 approach)
        {
            Vector3 feet = transform.position;
            float reach = motor.radius + slideReach;
            int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * motor.radius,
                feet + Vector3.up * (standingHeight - motor.radius), reach, nearbySurfaces,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float closestEdge = float.PositiveInfinity;
            float rise = 0f;
            float travel = 0f;
            Vector3 across = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider surface = nearbySurfaces[i];
                if (!surface.TryGetComponent(out BarSlideTable table) || !table.isActiveAndEnabled ||
                    !table.TryGetSlide(surface, feet, approach, reach, maxTableHeight,
                        out Vector3 entry, out Vector3 direction, out float distance))
                    continue;

                Vector3 toEdge = Vector3.ProjectOnPlane(entry - feet, Vector3.up);
                if (toEdge.sqrMagnitude >= closestEdge)
                    continue;

                closestEdge = toEdge.sqrMagnitude;
                across = direction;
                rise = entry.y - feet.y + motor.skinWidth + 0.01f;
                travel = distance + motor.radius + 2f * motor.skinWidth;
            }

            if (travel <= 0f)
                return;

            float lowHeight = Mathf.Clamp(slideHeight, 2f * motor.radius, standingHeight);
            float radius = Mathf.Max(0.01f, motor.radius - motor.skinWidth);
            Vector3 lowerCap = feet + Vector3.up * motor.radius;
            Vector3 upperCap = feet + Vector3.up * (lowHeight - motor.radius);
            if (Physics.CapsuleCast(lowerCap, upperCap, radius, Vector3.up, out _, rise,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;

            SetHeight(lowHeight);
            MoveMotor(Vector3.up * rise);
            if (transform.position.y < feet.y + rise - 0.02f)
            {
                MoveMotor(Vector3.up * (feet.y - transform.position.y));
                return;
            }

            slideDirection = across;
            slideDistance = travel;
            slideRequestedUntil = float.NegativeInfinity;
            verticalSpeed = 0f;
            Vector3 eye = view.transform.localPosition;
            eye.y = standingEyeHeight - (standingHeight - motor.height);
            view.transform.localPosition = eye;
        }

        private void StandUp(float deltaTime)
        {
            if (motor.height < standingHeight)
            {
                Vector3 upperCap = transform.TransformPoint(motor.center + Vector3.up * (motor.height * 0.5f - motor.radius));
                float radius = Mathf.Max(0.01f, motor.radius - motor.skinWidth);
                if (!Physics.SphereCast(upperCap, radius, Vector3.up, out _, standingHeight - motor.height + motor.skinWidth,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    SetHeight(standingHeight);
            }

            Vector3 eye = view.transform.localPosition;
            float eyeHeight = standingEyeHeight - (standingHeight - motor.height);
            eye.y = Mathf.MoveTowards(eye.y, eyeHeight, 9f * deltaTime);
            view.transform.localPosition = eye;
        }

        private void SetHeight(float height)
        {
            motor.height = height;
            Vector3 center = motor.center;
            center.y = height * 0.5f;
            motor.center = center;
        }

        private static void SetCursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
