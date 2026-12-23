using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastHaven.Core
{
    /// <summary>
    /// Oyundaki TEK input okuma noktası. Diğer scriptler klavye/fareyi doğrudan okumaz,
    /// buradaki değerleri ve eventleri kullanır. Tuşlar "LastHavenControls" input
    /// asset'inden gelir; tuş değiştirmek için kod değil sadece o asset düzenlenir.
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

        [Tooltip("Settings/Input/LastHavenControls asset'ini buraya sürükle.")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("Açıksa her tuş basışı Console'a yazılır. Sadece test için.")]
        [SerializeField] private bool logInput;

        // ---- Sürekli okunan değerler (her karede güncellenir) ----
        public Vector2 Move { get; private set; }
        public Vector2 PointerScreenPosition { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool AttackHeld { get; private set; }
        public bool GameplayEnabled => gameplayMap != null && gameplayMap.enabled;

        // ---- Tek seferlik basışlar ----
        public event Action AttackPressed;
        public event Action InteractPressed;
        public event Action ReloadPressed;
        public event Action SwitchWeaponPressed;
        public event Action InventoryPressed;
        public event Action PausePressed;

        private InputActionMap gameplayMap;
        private InputActionMap menuMap;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction attackAction;
        private InputAction sprintAction;
        private InputAction interactAction;
        private InputAction reloadAction;
        private InputAction switchWeaponAction;
        private InputAction inventoryAction;
        private InputAction pauseAction;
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
            attackAction = gameplayMap.FindAction("Attack", true);
            sprintAction = gameplayMap.FindAction("Sprint", true);
            interactAction = gameplayMap.FindAction("Interact", true);
            reloadAction = gameplayMap.FindAction("Reload", true);
            switchWeaponAction = gameplayMap.FindAction("SwitchWeapon", true);
            inventoryAction = menuMap.FindAction("Inventory", true);
            pauseAction = menuMap.FindAction("Pause", true);

            isReady = true;
        }

        private void OnEnable()
        {
            if (!isReady) return;

            attackAction.performed += OnAttack;
            interactAction.performed += OnInteract;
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
            reloadAction.performed -= OnReload;
            switchWeaponAction.performed -= OnSwitchWeapon;
            inventoryAction.performed -= OnInventory;
            pauseAction.performed -= OnPause;

            gameplayMap.Disable();
            menuMap.Disable();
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

            PointerScreenPosition = lookAction.ReadValue<Vector2>();

            if (gameplayMap.enabled)
            {
                Move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
                SprintHeld = sprintAction.IsPressed();
                AttackHeld = attackAction.IsPressed();
            }

            if (logInput && Move != lastLoggedMove)
            {
                lastLoggedMove = Move;
                Debug.Log($"[InputReader] Move = {Move}  Sprint = {SprintHeld}");
            }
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
