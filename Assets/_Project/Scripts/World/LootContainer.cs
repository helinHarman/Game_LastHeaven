using System;
using System.Collections;
using System.Collections.Generic;
using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.Settlement;
using UnityEngine;

namespace LastHaven.World
{
    /// <summary>
    /// Aranabilir kaynak noktası: sandık, dolap, çöp kutusu, market rafı...
    /// E'ye basınca kısa bir süre aranır, sonra ganimet listesine göre rastgele eşya verir.
    /// Bir kez aranır; görseli "açık" sprite'a döner. Envantere sığmayanlar yanına düşer.
    /// Phase 7: Aranan sandık haritaya geri dönülünce de boş kalır (GameSession).
    /// Refill After Days > 0 ise o kadar gün (SettlementManager günü) sonra yeniden dolar.
    ///
    /// Konum: Prefabs/Environment/LootCrate prefab'ının KÖK nesnesi. Etkileşim için
    /// "Interactable" katmanında trigger collider'lı bir alt nesne (InteractArea) gerekir.
    /// </summary>
    [DisallowMultipleComponent]
    public class LootContainer : MonoBehaviour, IInteractable
    {
        [Serializable]
        public class LootEntry
        {
            public ItemData item;
            [Min(0)] public int minAmount = 1;
            [Min(0)] public int maxAmount = 1;
            [Tooltip("Bu eşyanın çıkma olasılığı (0-1). 1 = her zaman.")]
            [Range(0f, 1f)] public float chance = 1f;
        }

        [SerializeField] private string containerName = "Sandık";

        [SerializeField] private List<LootEntry> loot = new List<LootEntry>();

        [Tooltip("Arama süresi (saniye). Oyuncu bu sürede uzaklaşırsa arama iptal olur.")]
        [SerializeField, Min(0f)] private float searchTime = 1f;

        [Tooltip("Oyuncu bu mesafeden uzaklaşırsa arama iptal olur.")]
        [SerializeField, Min(0.5f)] private float cancelDistance = 1.8f;

        [Header("Görsel")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite closedSprite;
        [SerializeField] private Sprite openedSprite;

        [Tooltip("Kaç gün sonra yeniden dolar? 0 = hiç dolmaz.")]
        [SerializeField, Min(0)] private int refillAfterDays = 0;

        [Tooltip("Envantere sığmayan eşyalar için (Prefabs/Items/ItemPickup).")]
        [SerializeField] private ItemPickup pickupPrefab;

        private Coroutine searchRoutine;
        private float searchProgress;
        private string worldKey;

        public bool IsSearched { get; private set; }
        public bool IsSearching => searchRoutine != null;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null && closedSprite != null) spriteRenderer.sprite = closedSprite;
        }

        private void Start()
        {
            worldKey = "searched:" + WorldKey.Of(this);
            RefreshSearchedState();
        }

        private static int CurrentDay => SettlementManager.Instance != null ? SettlementManager.Instance.Day : 1;

        /// <summary>GameSession'a bakıp sandığın boş mu dolu mu olduğunu belirler.</summary>
        private void RefreshSearchedState()
        {
            GameSession session = GameSession.Instance;
            if (session == null || worldKey == null) return;
            int searchedDay = session.GetInt(worldKey, -1);
            bool searched = searchedDay >= 0 && (refillAfterDays <= 0 || CurrentDay - searchedDay < refillAfterDays);
            if (searched == IsSearched) return;
            IsSearched = searched;
            if (spriteRenderer != null)
            {
                Sprite sprite = searched ? openedSprite : closedSprite;
                if (sprite != null) spriteRenderer.sprite = sprite;
            }
        }

        // ---------------- IInteractable ----------------

        public string GetPrompt()
        {
            return IsSearching ? $"Aranıyor... %{Mathf.RoundToInt(searchProgress * 100f)}" : $"Ara: {containerName}";
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (IsSearched && refillAfterDays > 0) RefreshSearchedState(); // Yeni gün geldiyse yeniden dolmuş olabilir.
            return !IsSearched;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (IsSearched || IsSearching || interactor == null) return;
            searchRoutine = StartCoroutine(SearchRoutine(interactor));
        }

        // ---------------- Arama ----------------

        private IEnumerator SearchRoutine(PlayerInteractor interactor)
        {
            float elapsed = 0f;
            searchProgress = 0f;

            while (elapsed < searchTime)
            {
                if (interactor == null || !interactor.isActiveAndEnabled ||
                    Vector2.Distance(interactor.transform.position, transform.position) > cancelDistance)
                {
                    if (interactor != null && interactor.Inventory != null) interactor.Inventory.Notify("Arama yarıda kaldı");
                    StopSearch(interactor);
                    yield break;
                }

                elapsed += Time.deltaTime;
                searchProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, searchTime));
                interactor.RefreshFocus();
                yield return null;
            }

            GiveLoot(interactor);
            IsSearched = true;
            if (GameSession.Instance != null && worldKey != null) GameSession.Instance.SetInt(worldKey, CurrentDay);
            if (spriteRenderer != null && openedSprite != null) spriteRenderer.sprite = openedSprite;
            StopSearch(interactor);
        }

        private void StopSearch(PlayerInteractor interactor)
        {
            searchRoutine = null;
            searchProgress = 0f;
            if (interactor != null) interactor.RefreshFocus();
        }

        private void GiveLoot(PlayerInteractor interactor)
        {
            bool foundAnything = false;

            foreach (LootEntry entry in loot)
            {
                if (entry == null || entry.item == null) continue;
                if (UnityEngine.Random.value > entry.chance) continue;

                int amount = UnityEngine.Random.Range(entry.minAmount, Mathf.Max(entry.minAmount, entry.maxAmount) + 1);
                if (amount <= 0) continue;
                foundAnything = true;

                int taken = interactor.Inventory != null ? interactor.Inventory.Collect(entry.item, amount) : 0;
                int left = amount - taken;
                if (left > 0) DropNearby(entry.item, left);
            }

            if (!foundAnything && interactor.Inventory != null)
            {
                interactor.Inventory.Notify($"{containerName} boş çıktı");
            }
        }

        private void DropNearby(ItemData item, int amount)
        {
            if (pickupPrefab == null)
            {
                Debug.LogWarning($"[LootContainer] '{name}': envanter dolu ama Pickup Prefab boş; {amount} {item.DisplayName} kayboldu.", this);
                return;
            }
            Vector2 position = (Vector2)transform.position + Vector2.down * 0.6f + UnityEngine.Random.insideUnitCircle * 0.3f;
            ItemPickup.Spawn(pickupPrefab, item, amount, position);
        }

        private void OnDisable()
        {
            searchRoutine = null;
            searchProgress = 0f;
        }
    }
}
