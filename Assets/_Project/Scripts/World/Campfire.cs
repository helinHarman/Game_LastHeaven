using System.Collections.Generic;
using System.Text;
using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.InventorySystem;
using LastHaven.Player;
using UnityEngine;

namespace LastHaven.World
{
    /// <summary>
    /// Sığınağın büyük kamp ateşi (Quest 1: Light the Fire).
    /// Gerekli eşyalar envanterdeyse E ile yakılır; eşyalar harcanır, alev animasyonu başlar
    /// ve "campfire_lit" sinyali yayınlanır (görev hedefi). Eksik varsa ne gerektiğini söyler.
    /// İsteğe bağlı: Fire Light alanına bir Light 2D sürüklenirse ateş yanınca açılır.
    ///
    /// Konum: Prefabs/Environment/Campfire prefab'ının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    public class Campfire : MonoBehaviour, IInteractable
    {
        [SerializeField] private string displayName = "Büyük Ateş";
        [SerializeField] private List<ItemStack> requiredItems = new List<ItemStack>();

        [Tooltip("Yanınca yayınlanan görev sinyali.")]
        [SerializeField] private string litSignalId = "campfire_lit";

        [Header("Görsel")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite unlitSprite;
        [SerializeField] private Sprite[] litFrames = new Sprite[0];
        [SerializeField, Min(1f)] private float framesPerSecond = 8f;
        [Tooltip("İsteğe bağlı: yanınca açılacak ışık (Light 2D).")]
        [SerializeField] private Behaviour fireLight;

        [SerializeField] private bool startLit;

        private readonly StringBuilder builder = new StringBuilder();
        private float animTime;

        public bool IsLit { get; private set; }

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            IsLit = startLit;
            ApplyVisual();
        }

        private void Start()
        {
            // Phase 7: Başka haritadan dönünce ateş yine yanıyor olsun.
            if (!IsLit && GameSession.Instance != null && GameSession.Instance.HasSignal(litSignalId)) Light();
        }

        private void Update()
        {
            if (!IsLit || spriteRenderer == null || litFrames.Length == 0) return;
            animTime += Time.deltaTime;
            int frame = (int)(animTime * framesPerSecond) % litFrames.Length;
            spriteRenderer.sprite = litFrames[frame];
        }

        private void ApplyVisual()
        {
            if (spriteRenderer != null)
            {
                if (IsLit && litFrames.Length > 0) spriteRenderer.sprite = litFrames[0];
                else if (!IsLit && unlitSprite != null) spriteRenderer.sprite = unlitSprite;
            }
            if (fireLight != null) fireLight.enabled = IsLit;
        }

        /// <summary>Ateşi yakar (eşya harcamadan). Kayıttan yükleme vb. için.</summary>
        public void Light()
        {
            if (IsLit) return;
            IsLit = true;
            animTime = 0f;
            ApplyVisual();
        }

        // ---------------- IInteractable ----------------

        public string GetPrompt()
        {
            builder.Clear();
            builder.Append($"Yak: {displayName}");
            if (requiredItems.Count > 0)
            {
                builder.Append(" (");
                for (int i = 0; i < requiredItems.Count; i++)
                {
                    ItemStack req = requiredItems[i];
                    if (req == null || req.IsEmpty) continue;
                    if (i > 0) builder.Append(", ");
                    builder.Append($"{req.amount} {req.item.DisplayName}");
                }
                builder.Append(")");
            }
            return builder.ToString();
        }

        public bool CanInteract(PlayerInteractor interactor) => !IsLit;

        public void Interact(PlayerInteractor interactor)
        {
            if (IsLit || interactor == null || interactor.Inventory == null) return;
            PlayerInventory inventory = interactor.Inventory;

            builder.Clear();
            foreach (ItemStack req in requiredItems)
            {
                if (req == null || req.IsEmpty) continue;
                int missing = req.amount - inventory.CountItem(req.item);
                if (missing <= 0) continue;
                if (builder.Length > 0) builder.Append(", ");
                builder.Append($"{missing} {req.item.DisplayName}");
            }
            if (builder.Length > 0)
            {
                inventory.Notify($"Eksik: {builder}");
                return;
            }

            foreach (ItemStack req in requiredItems)
            {
                if (req != null && !req.IsEmpty) inventory.Consume(req.item, req.amount);
            }

            Light();
            inventory.Notify($"{displayName} yandı!");
            if (!string.IsNullOrEmpty(litSignalId)) GameEvents.RaiseQuestSignal(litSignalId);
        }
    }
}
