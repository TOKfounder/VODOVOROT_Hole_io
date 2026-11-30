using UnityEngine;
using UnityEngine.UI;
using YG;

namespace PinePie.SimpleJoystick.Examples.DemoScript
{
    public class MovementScript : MonoBehaviour
    {
        [Header("References")]
        public GameObject WithoutCamera;
        public Button[] boostButtons;
        private Button boostButton;

        [Header("Movement Settings")]
        public float rotationSpeed = 10f;
        public float[] levelSpeeds = { 6f, 6.89f, 7.78f, 8.67f, 9.56f, 10.44f, 13.83f, 15.22f, 20f, 25f };

        [SerializeField] private JoystickController mobileJoystick;
        [SerializeField] private JoystickController desktopJoystick;
        private JoystickController joystickController;
        [SerializeField] private GamingManager gamingManager;
        private BoostButton boostControl;
        private Rigidbody rb;
        private bool isBoosting = false;
        private bool focused = true;
        private bool inputSuspended;
        private bool applicationPaused;
        private Vector2Int viewport;
        private Rect safeArea;
        public float BaseSpeed
        {
            get
            {
                int level = playerHole != null ? playerHole.currentLevel : 0;
                return .5f * levelSpeeds[Mathf.Clamp(level, 0, levelSpeeds.Length - 1)];
            }
        }

        private BlackHoleController playerHole;   // ссылка на нашу дыру игрока
        public Vector3 IntentDirection { get; private set; }

        void Start()
        {
            // Выбираем кнопку буста в зависимости от платформы
            boostButton = YG2.envir.isMobile ? boostButtons[0] : boostButtons[1];
            joystickController = YG2.envir.isMobile ? mobileJoystick : desktopJoystick;

            rb = GetComponent<Rigidbody>();
            if (boostButton != null) boostControl = boostButton.GetComponent<BoostButton>();

            // Находим BlackHoleController один раз в Start
            playerHole = GetComponentInParent<BlackHoleController>();
            if (playerHole == null)
                Debug.LogError("MovementScript: Не найден BlackHoleController на родителе!");

            ObserveViewport();
        }

        void FixedUpdate()
        {
            ObserveViewport();
            if (playerHole == null || gamingManager == null || InputSuspended())
                return;

            HandleBoostUI();
            MovePlayer();
        }

        private void HandleBoostUI()
        {
            if (YG2.envir.isDesktop)
            {
                isBoosting = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                boostControl?.ShowKeyboardBoost(isBoosting);
            }
        }

        private void MovePlayer()
        {
            Vector3 movement = Vector3.zero;

            if (joystickController != null && joystickController.isPressed)
            {
                Vector2 input = joystickController.InputDirection;
                movement = new Vector3(input.x, 0f, input.y);
            }

            if (YG2.envir.isDesktop)
            {
                float horizontal = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) -
                    (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                float vertical = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) -
                    (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                if (horizontal != 0f || vertical != 0f)
                    movement = new Vector3(horizontal, 0f, vertical);
            }

            if (movement.magnitude > 1f)
                movement = movement.normalized;
            IntentDirection = movement;

            // Поворот WithoutCamera
            if (movement.magnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(movement);
                WithoutCamera.transform.rotation = Quaternion.Slerp(
                    WithoutCamera.transform.rotation, 
                    targetRotation, 
                    rotationSpeed * Time.deltaTime);
            }

            // Множитель скорости от буста
            float boostMultiplier = 1f;
            if (isBoosting || (boostControl != null && boostControl.isHolding))
                boostMultiplier = 2f;

            Vector3 newPosition = rb.position + movement * (boostMultiplier * BaseSpeed * Time.fixedDeltaTime);

            rb.MovePosition(ClampPositionToMap(newPosition));
        }

        private Vector3 ClampPositionToMap(Vector3 position)
        {
            // The whole visible rim stays on the floor; clamping only its center
            // allowed part of the hole to float beyond the outer road at a wall.
            float radius = Mathf.Max(playerHole.size.x, playerHole.size.z) * .5f + .5f;
            float insetX = Mathf.Min(radius, (gamingManager.maxX - gamingManager.minX) * .5f);
            float insetZ = Mathf.Min(radius, (gamingManager.maxZ - gamingManager.minZ) * .5f);
            position.x = Mathf.Clamp(position.x, gamingManager.minX + insetX, gamingManager.maxX - insetX);
            position.z = Mathf.Clamp(position.z, gamingManager.minZ + insetZ, gamingManager.maxZ - insetZ);
            return position;
        }

        private void OnEnable()
        {
            YG2.onFocusWindowGame += OnApplicationFocus;
            YG2.onOpenAnyAdv += ResetHeldInput;
        }

        private void OnDisable()
        {
            YG2.onFocusWindowGame -= OnApplicationFocus;
            YG2.onOpenAnyAdv -= ResetHeldInput;
            ResetHeldInput();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            ResetHeldInput();
        }

        private void OnApplicationPause(bool paused)
        {
            applicationPaused = paused;
            ResetHeldInput();
        }

        private void Update()
        {
            ObserveViewport();
            bool suspended = InputSuspended();
            if (suspended != inputSuspended)
                ResetHeldInput();
            inputSuspended = suspended;
        }

        private bool InputSuspended() =>
            !focused || applicationPaused || Time.timeScale <= 0f || YG2.nowAdsShow || YG2.isPauseGame;

        private void ObserveViewport()
        {
            var current = new Vector2Int(Screen.width, Screen.height);
            Rect currentSafeArea = Screen.safeArea;
            if (current == viewport && currentSafeArea == safeArea)
                return;
            viewport = current;
            safeArea = currentSafeArea;
            ResetHeldInput();
        }

        private void ResetHeldInput()
        {
            IntentDirection = Vector3.zero;
            isBoosting = false;
            boostControl?.ResetInput();
            if (joystickController != null) joystickController.ResetInput();
        }
    }
}
