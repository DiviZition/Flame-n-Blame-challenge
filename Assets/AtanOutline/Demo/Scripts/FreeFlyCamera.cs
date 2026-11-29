using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace AtanOutline.Demo
{
    public class FreeFlyCamera : MonoBehaviour
    {
        [Header("Movement")]
        public float movementSpeed   = 10f;
        public float boostMultiplier =  2f;
        [Header("Look")]
        public float lookSensitivity =  2f;
        public float pitchMin        = -90f;
        public float pitchMax        =  90f;

        [Header("Smooth Mode")]
        public bool smoothMode;
        [Tooltip("Lower values result in smoother, heavier movement.")]
        public float smoothResponsiveness = 5f;
        [Tooltip("Speed multiplier applied when Smooth Mode is active.")]
        public float smoothSpeedMultiplier = 0.1f;

        Vector3 currentSmoothVelocity;
        
        float yaw;
        float pitch;

        #if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        // all InputAction objects created in code
        InputAction lookAction;
        InputAction moveAction;
        InputAction upAction;
        InputAction downAction;
        InputAction boostAction;
        InputAction toggleCursorAction;

        void CreateActions()
        {
            // mouse-look
            lookAction = new InputAction("Look", InputActionType.Value);
            lookAction.AddBinding("<Mouse>/delta");

            // WASD / gamepad stick
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up",    "<Keyboard>/w")
                .With("Down",  "<Keyboard>/s")
                .With("Left",  "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddBinding("<Gamepad>/leftStick");

            // vertical
            upAction   = new InputAction("Up",   InputActionType.Button, "<Keyboard>/e");
            downAction = new InputAction("Down", InputActionType.Button, "<Keyboard>/q");

            // boost
            boostAction = new InputAction("Boost", InputActionType.Button, "<Keyboard>/leftShift");

            // lock‐cursor on left‐click
            toggleCursorAction = new InputAction("ToggleCursor", InputActionType.Button, "<Mouse>/leftButton");

            // enable
            lookAction.Enable();
            moveAction.Enable();
            upAction.Enable();
            downAction.Enable();
            boostAction.Enable();
            toggleCursorAction.Enable();

            // **remove** toggleCursorAction.performed subscription
        }
#endif


        void Start()
        {
            var e = transform.eulerAngles;
            yaw   = e.y;
            pitch = e.x;
            LockCursor();
        }


        void LateUpdate()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
                UnlockCursor();
#else
    if (Input.GetKeyDown(KeyCode.Escape))
        UnlockCursor();
#endif

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            // instead of in the callback, check trigger here:
            if (toggleCursorAction.triggered &&
                !(EventSystem.current?.IsPointerOverGameObject() ?? false))
                LockCursor();
#else
    if (Input.GetMouseButtonDown(0) &&
        !(EventSystem.current?.IsPointerOverGameObject() ?? false))
        LockCursor();
#endif

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                HandleMouseLook();
                HandleMovement();
            }
        }

        void HandleMouseLook()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Vector2 delta = lookAction.ReadValue<Vector2>();
            yaw   += delta.x * lookSensitivity * 0.1f;
            pitch -= delta.y * lookSensitivity * 0.1f;
#else
    yaw   += Input.GetAxis("Mouse X") * lookSensitivity;
    pitch -= Input.GetAxis("Mouse Y") * lookSensitivity;
#endif

            pitch = Mathf.Clamp(pitch, pitchMin, pitchMax);

            if (smoothMode)
            {
                // Interpolate rotation for smooth cinematic look
                Quaternion targetRotation = Quaternion.Euler(pitch, yaw, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * smoothResponsiveness);
            }
            else
            {
                transform.eulerAngles = new Vector3(pitch, yaw, 0f);
            }
        }
        
        void HandleMovement()
        {
            float speed = movementSpeed;
            Vector3 dir;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            if (boostAction.IsPressed())
                speed *= boostMultiplier;

            Vector2 mv = moveAction.ReadValue<Vector2>();
            dir = transform.forward * mv.y + transform.right * mv.x;
            if (upAction.IsPressed())   dir += transform.up;
            if (downAction.IsPressed()) dir -= transform.up;
#else
    if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        speed *= boostMultiplier;

    dir = transform.forward * Input.GetAxis("Vertical") 
        + transform.right   * Input.GetAxis("Horizontal");
    if (Input.GetKey(KeyCode.E)) dir += transform.up;
    if (Input.GetKey(KeyCode.Q)) dir -= transform.up;
#endif

            if (smoothMode)
            {
                speed *= smoothSpeedMultiplier;
        
                // Calculate target velocity and interpolate current velocity towards it
                Vector3 targetVelocity = dir * speed;
                currentSmoothVelocity = Vector3.Lerp(currentSmoothVelocity, targetVelocity, Time.deltaTime * smoothResponsiveness);
        
                transform.position += currentSmoothVelocity * Time.deltaTime;
            }
            else
            {
                // Reset smooth velocity to prevent drift when switching modes
                currentSmoothVelocity = Vector3.zero; 
                transform.position += dir * (speed * Time.deltaTime);
            }
        }

        void OnEnable()
        {
            #if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            CreateActions();
            #endif
        }

        void OnDisable()
        {
            #if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            lookAction.Disable();   lookAction.Dispose();
            moveAction.Disable();   moveAction.Dispose();
            upAction.Disable();     upAction.Dispose();
            downAction.Disable();   downAction.Dispose();
            boostAction.Disable();  boostAction.Dispose();
            toggleCursorAction.Disable();
            toggleCursorAction.Dispose();
            #endif
        }

        void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }
    }
}
