using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.Player;
using LastHaven.World;
using UnityEngine;

namespace LastHaven.Items
{
    /// <summary>
    /// Yerde duran, E ile alınabilen eşya. Görseli eşyanın ikonudur (alt nesne "Visual").
    /// Envanter doluysa sığmayan miktar yerde kalır.
    /// Oyuncu eşya bırakınca da bu prefab'tan oluşturulur.
    ///
    /// Konum: Prefabs/Items/ItemPickup prefab'ının KÖK nesnesi (katman: Interactable,
    /// CircleCollider2D Is Trigger). Sahneye koyunca Inspector'dan Item ve Amount seçilir.
    /// Phase 7: Sahneye elle konmuş eşya bir kez alınınca, haritaya geri dönülse de tekrar çıkmaz (GameSession).
    /// GEÇİCİ: Oyuncunun yere bıraktığı eşyalar haritadan çıkınca kaybolur (Phase 9 kayıt sistemi).
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private ItemData item;
        [SerializeField, Min(1)] private int amount = 1;

        [Tooltip("İkonu gösterecek SpriteRenderer (alt nesne Visual).")]
        [SerializeField] private SpriteRenderer iconRenderer;

        [Header("Süzülme efekti")]
        [SerializeField, Min(0f)] private float bobHeight = 0.06f;
        [SerializeField, Min(0f)] private float bobSpeed = 2.5f;

        private Vector3 visualBasePosition;
        private float bobOffset;
        private bool spawnedAtRuntime;
        private string worldKey;

        public ItemData Item => item;
        public int Amount => amount;

        /// <summary>Kodla yere eşya koyar (oyuncu bırakınca, sandık taşınca).</summary>
        public static ItemPickup Spawn(ItemPickup prefab, ItemData item, int amount, Vector2 position)
        {
            if (prefab == null || item == null || amount <= 0) return null;
            ItemPickup pickup = Instantiate(prefab, position, Quaternion.identity);
            pickup.spawnedAtRuntime = true;
            pickup.Setup(item, amount);
            return pickup;
        }

        public void Setup(ItemData newItem, int newAmount)
        {
            item = newItem;
            amount = Mathf.Max(1, newAmount);
            RefreshVisual();
        }

        private void Awake()
        {
            if (iconRenderer == null) iconRenderer = GetComponentInChildren<SpriteRenderer>();
            if (iconRenderer != null) visualBasePosition = iconRenderer.transform.localPosition;
            bobOffset = Random.value * Mathf.PI * 2f;
            RefreshVisual();
        }

        private void Start()
        {
            if (item == null)
            {
                Debug.LogWarning($"[ItemPickup] '{name}' için Item seçilmemiş; yok ediliyor.", this);
                Destroy(gameObject);
                return;
            }
            if (!spawnedAtRuntime)
            {
                worldKey = "picked:" + WorldKey.Of(this);
                if (GameSession.Instance != null && GameSession.Instance.HasFlag(worldKey)) Destroy(gameObject); // Daha önce alındı.
            }
        }

        private void Update()
        {
            if (iconRenderer == null || bobHeight <= 0f) return;
            float y = Mathf.Sin(Time.time * bobSpeed + bobOffset) * bobHeight;
            iconRenderer.transform.localPosition = visualBasePosition + new Vector3(0f, y, 0f);
        }

        private void OnValidate()
        {
            // Editörde Item değiştirilince sahnede doğru ikon görünsün.
            if (iconRenderer == null) iconRenderer = GetComponentInChildren<SpriteRenderer>();
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            if (iconRenderer != null && item != null && item.Icon != null)
            {
                iconRenderer.sprite = item.Icon;
            }
        }

        // ---------------- IInteractable ----------------

        public string GetPrompt()
        {
            if (item == null) return "";
            return amount > 1 ? $"Topla: {item.DisplayName} x{amount}" : $"Topla: {item.DisplayName}";
        }

        public bool CanInteract(PlayerInteractor interactor) => item != null && amount > 0;

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null || interactor.Inventory == null || item == null) return;

            int taken = interactor.Inventory.Collect(item, amount);
            amount -= taken;

            if (amount <= 0)
            {
                if (worldKey != null && GameSession.Instance != null) GameSession.Instance.SetFlag(worldKey);
                Destroy(gameObject);
            }
            else
            {
                interactor.RefreshFocus(); // Yazıdaki miktar güncellensin.
            }
        }
    }
}
