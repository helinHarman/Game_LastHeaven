using System;
using System.Collections.Generic;
using LastHaven.Building;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.InventorySystem;
using UnityEngine;

namespace LastHaven.Player
{
    /// <summary>
    /// Oyuncunun yakınındaki etkileşilebilir nesneleri (IInteractable) bulur, en yakınını seçer
    /// ve E'ye (gamepad: X) basılınca onunla etkileşir. Gamepad'de Üçgen sadece inşa noktalarını açar.
    /// Seçili nesne değişince FocusChanged yayınlar;
    /// InteractionPromptUI ekrana "[E] Topla: ..." yazısını buna göre koyar.
    ///
    /// Konum: Player prefab'ının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerInteractor : MonoBehaviour
    {
        [Tooltip("Etkileşim mesafesi (birim). 1 birim = 1 kare.")]
        [SerializeField, Min(0.1f)] private float radius = 1.1f;

        [Tooltip("Etkileşilebilir nesnelerin katmanı (Interactable).")]
        [SerializeField] private LayerMask interactableMask;

        [Tooltip("Aramanın merkezi oyuncunun ayağından bu kadar yukarıda.")]
        [SerializeField] private Vector2 centerOffset = new Vector2(0f, 0.3f);

        [Tooltip("Saniyede kaç kez çevre taranır.")]
        [SerializeField, Min(1f)] private float scansPerSecond = 10f;

        private readonly List<Collider2D> results = new List<Collider2D>();
        private ContactFilter2D filter;
        private InputReader input;
        private Health health;
        private float nextScanTime;

        public PlayerInventory Inventory { get; private set; }
        public IInteractable Focused { get; private set; }

        /// <summary>Seçili nesne değişti (null = yakında bir şey yok).</summary>
        public event Action<IInteractable> FocusChanged;

        private Vector2 Center => (Vector2)transform.position + centerOffset;

        private void Awake()
        {
            Inventory = GetComponent<PlayerInventory>();
            health = GetComponent<Health>();
            filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(interactableMask);
        }

        private void Start()
        {
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null)
            {
                input.InteractPressed += OnInteractPressed;
                input.BuildPressed += OnBuildPressed;
            }

            if (interactableMask.value == 0)
            {
                Debug.LogWarning("[PlayerInteractor] 'Interactable Mask' boş. Inspector'da Interactable katmanını seç.", this);
            }
        }

        private void OnDestroy()
        {
            if (input != null)
            {
                input.InteractPressed -= OnInteractPressed;
                input.BuildPressed -= OnBuildPressed;
            }
        }

        private void OnDisable()
        {
            SetFocus(null);
        }

        private void Update()
        {
            if (Time.time < nextScanTime) return;
            nextScanTime = Time.time + 1f / scansPerSecond;
            SetFocus(FindBest());
        }

        private IInteractable FindBest(bool onlyBuildSlots = false)
        {
            if (health != null && health.IsDead) return null;

            results.Clear();
            Physics2D.OverlapCircle(Center, radius, filter, results);

            IInteractable best = null;
            float bestDistance = float.MaxValue;
            foreach (Collider2D col in results)
            {
                IInteractable candidate = col.GetComponentInParent<IInteractable>();
                if (candidate == null || !candidate.CanInteract(this)) continue;
                if (onlyBuildSlots && !(candidate is BuildSlot)) continue;

                float distance = ((Vector2)col.bounds.center - Center).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            return best;
        }

        private void SetFocus(IInteractable target)
        {
            // Yok edilmiş Unity nesnesi "null" sayılsın diye Object olarak da kontrol edilir.
            if (target is UnityEngine.Object obj && obj == null) target = null;
            if (ReferenceEquals(target, Focused)) return;

            Focused = target;
            FocusChanged?.Invoke(Focused);
        }

        private void OnInteractPressed()
        {
            if (!isActiveAndEnabled) return;

            InteractWith(FindBest());
        }

        private void OnBuildPressed()
        {
            if (!isActiveAndEnabled || (health != null && health.IsDead)) return;

            IInteractable slot = FindBest(true);
            if (slot == null) Inventory.Notify("Yakında inşa noktası yok");
            InteractWith(slot);
        }

        private void InteractWith(IInteractable target)
        {
            if (target == null) return;

            target.Interact(this);
            nextScanTime = 0f; // Bir sonraki karede seçimi yenile (eşya alındıysa yazı kaybolsun).
        }

        /// <summary>Yazının içeriği değişti (ör. yerde kalan miktar); UI'ın yenilemesi için.</summary>
        public void RefreshFocus()
        {
            FocusChanged?.Invoke(Focused);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.6f);
            Gizmos.DrawWireSphere(Center, radius);
        }
    }
}
