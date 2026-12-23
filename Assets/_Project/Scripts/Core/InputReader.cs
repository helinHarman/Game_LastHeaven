using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastHaven.Core
{
    /// <summary>
    /// Oyundaki TEK input okuma noktası (klavye, fare ve gamepad). Diğer scriptler cihazları doğrudan okumaz,
    /// buradaki değerleri ve eventleri kullanır. Tuşlar "LastHavenControls" input
    /// asset'inden gelir; tuş değiştirmek için kod değil sadece o asset düzenlenir.
    /// En son hangi cihazın kullanıldığını da takip eder (UsingGamepad, UsingPointer): nişan, menü ve ekrandaki
    /// tuş yazıları buna göre değişir.
    ///
    /// Erişim: GameManager.Instance.Input
    /// Konum: _Systems prefab'ının kök nesnesi.
    /// </summary>
    [DefaultExecutionOrder(-1100)]
    [DisallowMultipleComponent]
    public class InputReader : MonoBehaviour
    {
        private const string GameplayMapName = "Gameplay";
        private const string MenuMapName = "Menu";
        private const float StickThreshold = 0.3f;

        [Tooltip("Settings/Input/LastHavenControls asset'ini buraya sürükle.")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("Açıksa her tuş basışı Console'a yazılır. Sadece test için.")]
        [SerializeField] private bool logInput;

        // ---- Sürekli okunan değerler (her karede güncellenir) ----
        public Vector2 Move { get; private set; }
        public Vector2 PointerScreenPosition { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool AttackHeld { get; private set; }

        /// <summary>Sağ çubuğun yönü (sadece gamepad). Çubuk ortadayken sıfır.</summary>
        public Vector2 AimStick { get; private set; }

        /// <summary>En son kullanılan cihaz gamepad mi?</summary>
        public bool UsingGamepad { get; private set; }

        /// <summary>En son kullanılan cihaz fare mi? Değilse menülerde seçim çerçevesi gösterilir.</summary>
        public bool UsingPointer { get; private set; } = true;

        /// <summary>Gamepad'de X bu karede basıldı mı? (Konuşmayı ilerletmek için; durum ne olursa olsun okunur.)</summary>
        public bool ConfirmPressedThisFrame => isReady && confirmAction.WasPressedThisFrame();

        public bool GameplayEnabled => gameplayMap != null && gameplayMap.enabled;

        // ---- Tek seferlik basışlar ----
        public event Action AttackPressed;
        public event Action InteractPressed;
        public event Action BuildPressed;
        public event Action MapPressed;
        public event Action ReloadPressed;
        public event Action SwitchWeaponPressed;
        public event Action InventoryPressed;
        public event Action PausePressed;

        /// <summary>Gamepad ile klavye/fare arasında geçildi (ekrandaki tuş yazıları yenilensin).</summary>
        public event Action DeviceChanged;

        private InputActionMap gameplayMap;
        private InputActionMap menuMap;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction aimStickAction;
        private InputAction attackAction;
        private InputAction sprintAction;
        private InputAction interactAction;
        private InputAction buildAction;
        private InputAction mapAction;
        private InputAction reloadAction;
        private InputAction switchWeaponAction;
        private InputAction inventoryAction;
        private InputAction pauseAction;
        private InputAction confirmAction;
        private bool isReady;
        private Vector2 lastLoggedMove;

        private void Awake()
        {
            if (actions == null)
            {
                Debug.LogError("[InputReader] 'Actions' alanı boş. LastHavenControls asset'ini Inspector'dan ata.", this);
                enabled = false;
                return;
            }

            // Asset'in bir kopyasıyla çalışıyoruz; böylece orijinal dosya Play sırasında değişmez.
            actions = Instantiate(actions);

            gameplayMap = actions.FindActionMap(GameplayMapName, true);
            menuMap = actions.FindActionMap(MenuMapName, true);

            moveAction = gameplayMap.FindAction("Move", true);
            lookAction = gameplayMap.FindAction("Look", true);
            aimStickAction = gameplayMap.FindAction("AimStick", true);
            attackAction = gameplayMap.FindAction("Attack", true);
            sprintAction = gameplayMap.FindAction("Sprint", true);
            interactAction = gameplayMap.FindAction("Interact", true);
            buildAction = gameplayMap.FindAction("Build", true);
            mapAction = gameplayMap.FindAction("Map", true);
            reloadAction = gameplayMap.FindAction("Reload", true);
            switchWeaponAction = gameplayMap.FindAction("SwitchWeapon", true);
            inventoryAction = menuMap.FindAction("Inventory", true);
            pauseAction = menuMap.FindAction("Pause", true);
            confirmAction = menuMap.FindAction("Confirm", true);

            isReady = true;
        }

        private void OnEnable()
        {
            if (!isReady) return;

            attackAction.performed += OnAttack;
            interactAction.performed += OnInteract;
            buildAction.performed += OnBuild;
            mapAction.performed += OnMap;
            reloadAction.performed += OnReload;
            switchWeaponAction.performed += OnSwitchWeapon;
            inventoryAction.performed += OnInventory;
            pauseAction.performed += OnPause;

            menuMap.Enable();     // ESC ve Tab her zaman dinlenir.
            gameplayMap.Enable(); // GameManager duruma göre açıp kapatır.
        }

        private void OnDisable()
        {
            if (!isReady) return;

            attackAction.performed -= OnAttack;
            interactAction.performed -= OnInteract;
            buildAction.performed -= OnBuild;
            mapAction.performed -= OnMap;
            reloadAction.performed -= OnReload;
            switchWeaponAction.performed -= OnSwitchWeapon;
            inventoryAction.performed -= OnInventory;
            pauseAction.performed -= OnPause;

            gameplayMap.Disable();
            menuMap.Disable();
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            if (isReady && actions != null)
            {
                Destroy(actions); // Awake'te oluşturduğumuz kopyayı temizle.
            }
        }

        private void Update()
        {
            if (!isReady) return;

            DetectDevice();
            PointerScreenPosition = lookAction.ReadValue<Vector2>();

            if (gameplayMap.enabled)
            {
                Move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
                AimStick = aimStickAction.ReadValue<Vector2>();
                SprintHeld = sprintAction.IsPressed();
                AttackHeld = attackAction.IsPressed();
            }

            if (logInput && Move != lastLoggedMove)
            {
                lastLoggedMove = Move;
                Debug.Log($"[InputReader] Move = {Move}  Sprint = {SprintHeld}");
            }
        }

        // ---------------- Son kullanılan cihaz ----------------

        private void DetectDevice()
        {
            if (IsGamepadActive())
            {
                SetDevice(true, false);
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.isPressed || mouse.rightButton.isPressed))
            {
                SetDevice(false, true);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) SetDevice(false, false);
        }

        private static bool IsGamepadActive()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return false;

            float limit = StickThreshold * StickThreshold;
            return pad.leftStick.ReadValue().sqrMagnitude > limit
                   || pad.rightStick.ReadValue().sqrMagnitude > limit
                   || pad.dpad.ReadValue().sqrMagnitude > limit
                   || pad.buttonSouth.isPressed || pad.buttonEast.isPressed
                   || pad.buttonWest.isPressed || pad.buttonNorth.isPressed
                   || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed
                   || pad.leftTrigger.isPressed || pad.rightTrigger.isPressed
                   || pad.leftStickButton.isPressed || pad.rightStickButton.isPressed
                   || pad.startButton.isPressed || pad.selectButton.isPressed;
        }

        private void SetDevice(bool gamepad, bool pointer)
        {
            UsingPointer = pointer;
            if (UsingGamepad == gamepad) return;

            UsingGamepad = gamepad;
            Cursor.visible = !gamepad; // Kolla oynarken fare imleci ekranda kalmasın.
            DeviceChanged?.Invoke();
        }

        /// <summary>
        /// Oynanış tuşlarını (hareket, saldırı, etkileşim...) açar/kapatır.
        /// Menü tuşları (ESC, Tab) etkilenmez. GameManager tarafından çağrılır.
        /// </summary>
        public void SetGameplayEnabled(bool value)
        {
            if (!isReady) return;

            if (value)
            {
                gameplayMap.Enable();
            }
            else
            {
                gameplayMap.Disable();
                Move = Vector2.zero;
                AimStick = Vector2.zero;
                SprintHeld = false;
                AttackHeld = false;
            }
        }

        /// <summary>Fare imlecinin dünya üzerindeki konumu (nişan almak için).</summary>
        public Vector2 GetPointerWorldPosition(Camera worldCamera)
        {
            if (worldCamera == null) return Vector2.zero;
            Vector3 screen = PointerScreenPosition;
            screen.z = -worldCamera.transform.position.z;
            return worldCamera.ScreenToWorldPoint(screen);
        }

        private void OnAttack(InputAction.CallbackContext _) { Log("Attack"); AttackPressed?.Invoke(); }
        private void OnInteract(InputAction.CallbackContext _) { Log("Interact"); InteractPressed?.Invoke(); }
        private void OnBuild(InputAction.CallbackContext _) { Log("Build"); BuildPressed?.Invoke(); }
        private void OnMap(InputAction.CallbackContext _) { Log("Map"); MapPressed?.Invoke(); }
        private void OnReload(InputAction.CallbackContext _) { Log("Reload"); ReloadPressed?.Invoke(); }
        private void OnSwitchWeapon(InputAction.CallbackContext _) { Log("SwitchWeapon"); SwitchWeaponPressed?.Invoke(); }
        private void OnInventory(InputAction.CallbackContext _) { Log("Inventory"); InventoryPressed?.Invoke(); }
        private void OnPause(InputAction.CallbackContext _) { Log("Pause"); PausePressed?.Invoke(); }

        private void Log(string actionName)
        {
            if (logInput) Debug.Log($"[InputReader] {actionName} basıldı");
        }
    }
}
