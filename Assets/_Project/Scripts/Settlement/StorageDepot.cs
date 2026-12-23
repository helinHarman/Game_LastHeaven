using System.Collections.Generic;
using System.Text;
using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.ResourceManagement;
using LastHaven.SaveSystem;
using LastHaven.UI;
using TMPro;
using UnityEngine;

namespace LastHaven.Settlement
{
    /// <summary>
    /// Kasaba deposu sandığı. E'ye basınca depo penceresi açılır (DepotPanelUI):
    /// envanterdeki kabul edilen eşyalar kasaba stoklarına bırakılır ya da stoktan geri alınır.
    /// Phase 10: geri alma eklendi. Geri alınan eşya görev "topla" sayacını artırmaz.
    /// İki hazır prefab: "Malzeme Sandığı" (Odun, Metal) ve "Erzak Sandığı" (Yiyecek, Su, İlaç).
    /// Mermi hiçbir sandığa bırakılmaz; oyuncunun silahı onu kullanır.
    /// Bir şey bırakılınca "deposit_materials" görev sinyali yayınlanır.
    ///
    /// Güncelleme paketi: sandığın üstünde "DEPO" (erzak sandığında "ERZAK") yazısı durur.
    ///
    /// Konum: Prefabs/Environment/StorageDepot ve FoodCrate prefab'larının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    public class StorageDepot : MonoBehaviour, IInteractable
    {
        [SerializeField] private string displayName = "Malzeme Sandığı";

        [Tooltip("Bu sandığa bırakılabilen kaynak türleri.")]
        [SerializeField] private List<ResourceType> acceptedTypes = new List<ResourceType> { ResourceType.Wood, ResourceType.Metal };

        [Header("Üstündeki yazı (güncelleme paketi)")]
        [Tooltip("Boşsa kendiliğinden: odun/metal sandığında DEPO, diğerinde ERZAK.")]
        [SerializeField] private string worldLabel = "";
        [SerializeField] private float labelHeight = 1.35f;
        [SerializeField] private Color labelColor = new Color(1f, 0.85f, 0.45f, 1f);

        /// <summary>Depoya bir şey bırakılınca yayınlanan görev sinyali.</summary>
        public const string DepositSignal = "deposit_materials";

        private static readonly StringBuilder Builder = new StringBuilder();

        /// <summary>Depodan geri alınca hangi eşyanın verileceği (tür başına, önce bunlar denenir).</summary>
        private static readonly string[] PreferredWithdrawIds = { "wood", "metal", "canned_food", "water_bottle", "bandage" };

        public string DisplayName => displayName;
        public IReadOnlyList<ResourceType> AcceptedTypes => acceptedTypes;

        private void Start()
        {
            CreateLabel();
        }

        private void CreateLabel()
        {
            if (transform.Find("DepotLabel") != null) return;
            string text = !string.IsNullOrEmpty(worldLabel) ? worldLabel
                        : acceptedTypes.Contains(ResourceType.Wood) || acceptedTypes.Contains(ResourceType.Metal) ? "DEPO" : "ERZAK";

            GameObject go = new GameObject("DepotLabel");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, labelHeight, 0f);
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            UIStyle.ApplyFont(tmp, true);
            tmp.text = text;
            tmp.fontSize = 3.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = labelColor;
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = new Color32(20, 14, 8, 255);
            tmp.rectTransform.sizeDelta = new Vector2(4f, 0.8f);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sortingLayerName = "Overhead";
                renderer.sortingOrder = 5;
            }
        }

        public string GetPrompt()
        {
            Builder.Clear();
            Builder.Append($"Depo: {displayName} (");
            for (int i = 0; i < acceptedTypes.Count; i++)
            {
                if (i > 0) Builder.Append(", ");
                Builder.Append(acceptedTypes[i].ToDisplayName());
            }
            Builder.Append(")");
            return Builder.ToString();
        }

        public bool CanInteract(PlayerInteractor interactor) => SettlementStorage.Instance != null;

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null || interactor.Inventory == null) return;
            if (DepotPanelUI.Open(this, interactor)) return;

            // Pencere açılamazsa (TextMeshPro eksik vb.) eski davranış: hepsini bırak.
            string summary = Deposit(interactor.Inventory, acceptedTypes);
            interactor.Inventory.Notify(summary);
            interactor.RefreshFocus();
        }

        /// <summary>Bu tür depodan alınınca envantere girecek eşya (değeri 1 olan). Yoksa null.</summary>
        public static ItemData FindWithdrawItem(ResourceType type)
        {
            GameDatabase database = SaveManager.Instance != null ? SaveManager.Instance.Database : null;
            if (database == null || type == ResourceType.None) return null;

            foreach (string id in PreferredWithdrawIds)
            {
                ItemData item = database.FindItem(id);
                if (item != null && item.ResourceType == type && item.ResourceValue == 1) return item;
            }
            foreach (ItemData item in database.Items)
            {
                if (item != null && item.ResourceType == type && item.ResourceValue == 1) return item;
            }
            return null;
        }

        /// <summary>Kasaba stoğundan en fazla "count" adet eşya alır ve sonucu yazı olarak döner.</summary>
        public static string Withdraw(PlayerInventory inventory, ResourceType type, int count)
        {
            SettlementStorage storage = SettlementStorage.Instance;
            if (storage == null) return "Kasaba deposu bulunamadı (_Systems'ta SettlementStorage yok).";
            if (inventory == null || count <= 0) return "";

            ItemData item = FindWithdrawItem(type);
            if (item == null) return $"{type.ToDisplayName()} için eşya bulunamadı. 'LAST HAVEN > Dev > Kayıt Veritabanını Yenile' çalıştır.";

            int inStock = storage.Get(type);
            if (inStock <= 0) return $"Depoda {type.ToDisplayName()} yok.";

            int space = inventory.Inventory.SpaceFor(item);
            if (space <= 0) return "Envanter dolu!";

            int amount = Mathf.Min(count, Mathf.Min(inStock, space));
            int taken = storage.RemoveUpTo(type, amount);
            int added = inventory.Inventory.TryAdd(item, taken);
            if (added < taken) storage.Add(type, taken - added); // sığmayan geri döner
            return added > 0 ? $"Depodan alındı: {added} {item.DisplayName}" : "Envanter dolu!";
        }

        /// <summary>
        /// Envanterdeki kabul edilen eşyaları kasaba stoklarına aktarır ve sonucu yazı olarak döner.
        /// Depo yapısı da bunu kullanır.
        /// </summary>
        public static string Deposit(PlayerInventory inventory, IList<ResourceType> accepted)
        {
            SettlementStorage storage = SettlementStorage.Instance;
            if (storage == null) return "Kasaba deposu bulunamadı (_Systems'ta SettlementStorage yok).";
            if (inventory == null) return "";

            Dictionary<ResourceType, int> moved = new Dictionary<ResourceType, int>();
            bool full = false;

            foreach (ItemData item in inventory.Inventory.GetDistinctItems())
            {
                if (item == null || item.ResourceValue <= 0 || !accepted.Contains(item.ResourceType)) continue;

                int count = inventory.CountItem(item);
                int space = storage.SpaceFor(item.ResourceType);
                int itemsToMove = Mathf.Min(count, space / item.ResourceValue);
                if (itemsToMove < count) full = true;
                if (itemsToMove <= 0) continue;

                int units = itemsToMove * item.ResourceValue;
                storage.Add(item.ResourceType, units);
                inventory.Consume(item, itemsToMove);
                moved[item.ResourceType] = (moved.TryGetValue(item.ResourceType, out int m) ? m : 0) + units;
            }

            if (moved.Count == 0) return full ? "Depo dolu! Depo yapısını yükselt." : "Bırakacak malzeme yok.";
            GameEvents.RaiseQuestSignal(DepositSignal);

            Builder.Clear();
            Builder.Append("Depoya bırakıldı: ");
            bool first = true;
            foreach (KeyValuePair<ResourceType, int> pair in moved)
            {
                if (!first) Builder.Append(", ");
                Builder.Append($"{pair.Value} {pair.Key.ToDisplayName()}");
                first = false;
            }
            if (full) Builder.Append(" (depo doldu)");
            return Builder.ToString();
        }
    }
}
