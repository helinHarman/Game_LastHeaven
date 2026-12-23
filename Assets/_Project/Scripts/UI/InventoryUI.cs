using System;
using System.Collections.Generic;
using System.Text;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.ResourceManagement;
using LastHaven.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    public enum InventoryFilter
    {
        All,
        Food,
        Medical,
        Materials,
        Ammo,
        Weapons
    }

    /// <summary>
    /// Envanter ekranı (Tab ile açılır/kapanır, ESC de kapatır).
    /// - Kutular: sol tık seç, sağ tık kullan. Klavye/gamepad: Enter ya da X seçer, tekrar basınca kullanır.
    /// - Sağda seçili eşyanın adı, kategorisi, açıklaması ve etkileri.
    /// - Butonlar: Kullan / Eline Al, 1 Bırak, Hepsini Bırak.
    /// - Üstte kategori sekmeleri: seçilmeyen kategorideki eşyalar soluklaşır.
    /// Ekran açıkken oyun durmaz (GameState.InGameMenu): hareket ve saldırı kapalı, zombiler gelmeye devam eder.
    ///
    /// Konum: "LAST HAVEN > Create Inventory UI" menüsünün oluşturduğu GameplayUI Canvas'ı.
    /// </summary>
    [DisallowMultipleComponent]
    public class InventoryUI : MonoBehaviour
    {
        [Serializable]
        public class FilterTab
        {
            public InventoryFilter filter;
            public Button button;
        }

        [Header("Panel")]
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform slotContainer;
        [SerializeField] private InventorySlotUI slotTemplate;
        [SerializeField] private TMP_Text capacityText;

        [Header("Kategori sekmeleri")]
        [SerializeField] private List<FilterTab> filterTabs = new List<FilterTab>();
        [SerializeField] private Color tabNormalColor = new Color(0.2f, 0.21f, 0.22f, 1f);
        [SerializeField] private Color tabSelectedColor = new Color(0.55f, 0.4f, 0.18f, 1f);

        [Header("Eşya detayı")]
        [SerializeField] private GameObject detailsRoot;
        [SerializeField] private Image detailIcon;
        [SerializeField] private TMP_Text detailName;
        [SerializeField] private TMP_Text detailCategory;
        [SerializeField] private TMP_Text detailDescription;
        [SerializeField] private TMP_Text detailStats;

        [Header("Butonlar")]
        [SerializeField] private Button useButton;
        [SerializeField] private TMP_Text useButtonLabel;
        [SerializeField] private Button dropOneButton;
        [SerializeField] private Button dropAllButton;

        private readonly List<InventorySlotUI> slotViews = new List<InventorySlotUI>();
        private readonly StringBuilder builder = new StringBuilder();
        private PlayerInventory playerInventory;
        private WeaponController weapons;
        private Health health;
        private InputReader input;
        private InventoryFilter filter = InventoryFilter.All;
        private int selectedSlot = -1;
        private float nextSearchTime;

        public bool IsOpen => panel != null && panel.activeSelf;

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
            if (slotTemplate != null) slotTemplate.gameObject.SetActive(false);

            if (useButton != null) useButton.onClick.AddListener(UseSelected);
            if (dropOneButton != null) dropOneButton.onClick.AddListener(() => DropSelected(false));
            if (dropAllButton != null) dropAllButton.onClick.AddListener(() => DropSelected(true));

            foreach (FilterTab tab in filterTabs)
            {
                if (tab == null || tab.button == null) continue;
                InventoryFilter tabFilter = tab.filter;
                tab.button.onClick.AddListener(() => SetFilter(tabFilter));
            }
        }

        private void Start()
        {
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null)
            {
                input.InventoryPressed += Toggle;
                input.PausePressed += OnPausePressed;
            }
            else
            {
                Debug.LogWarning("[InventoryUI] Sahnede _Systems yok; Tab tuşu çalışmaz.", this);
            }
            GameManager.StateChanged += OnGameStateChanged;
            TryBindPlayer();
        }

        private void OnDestroy()
        {
            if (input != null)
            {
                input.InventoryPressed -= Toggle;
                input.PausePressed -= OnPausePressed;
            }
            GameManager.StateChanged -= OnGameStateChanged;
            Unbind();
        }

        private void Update()
        {
            if (playerInventory == null && Time.unscaledTime >= nextSearchTime) TryBindPlayer();
        }

        // ---------------- Oyuncuya bağlanma ----------------

        private void TryBindPlayer()
        {
            nextSearchTime = Time.unscaledTime + 1f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;

            PlayerInventory found = player.GetComponent<PlayerInventory>();
            if (found == null) return;

            Unbind();
            playerInventory = found;
            weapons = player.GetComponent<WeaponController>();
            health = player.GetComponent<Health>();
            playerInventory.Inventory.Changed += OnInventoryChanged;
            if (weapons != null) weapons.WeaponChanged += OnWeaponChanged;
            BuildSlots();
        }

        private void Unbind()
        {
            if (playerInventory != null) playerInventory.Inventory.Changed -= OnInventoryChanged;
            if (weapons != null) weapons.WeaponChanged -= OnWeaponChanged;
            playerInventory = null;
            weapons = null;
            health = null;
        }

        private void BuildSlots()
        {
            if (slotTemplate == null || slotContainer == null) return;

            foreach (InventorySlotUI view in slotViews)
            {
                if (view != null) Destroy(view.gameObject);
            }
            slotViews.Clear();

            int capacity = playerInventory.Inventory.Capacity;
            for (int i = 0; i < capacity; i++)
            {
                InventorySlotUI view = Instantiate(slotTemplate, slotContainer);
                view.name = $"Slot_{i:00}";
                view.gameObject.SetActive(true);
                view.Setup(this, i);
                slotViews.Add(view);
            }
        }

        // ---------------- Açma / kapama ----------------

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (panel == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.CurrentState != GameState.Playing) return;
            if (playerInventory == null) TryBindPlayer();
            if (playerInventory == null || (health != null && health.IsDead)) return;

            panel.SetActive(true);
            gm.SetState(GameState.InGameMenu);
            if (selectedSlot >= 0 && playerInventory.Inventory.GetSlot(selectedSlot).IsEmpty) selectedSlot = -1;
            Refresh();
            if (slotViews.Count > 0) MenuNavigator.FocusFirst(slotViews[Mathf.Max(0, selectedSlot)].Selectable);
        }

        public void Close()
        {
            if (panel != null) panel.SetActive(false);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.InGameMenu) gm.SetState(GameState.Playing);
        }

        private void OnPausePressed()
        {
            // GameManager ESC'yi InGameMenu durumunda yok sayar; envanteri biz kapatırız.
            if (IsOpen) Close();
        }

        private void OnGameStateChanged(GameState oldState, GameState newState)
        {
            // Ör. oyuncu envanter açıkken ölürse panel kapansın.
            if (newState != GameState.InGameMenu && IsOpen && panel != null) panel.SetActive(false);
        }

        // ---------------- Yenileme ----------------

        private void OnInventoryChanged()
        {
            if (IsOpen) Refresh();
        }

        private void OnWeaponChanged(WeaponData weapon)
        {
            if (IsOpen) RefreshDetails();
        }

        private void Refresh()
        {
            if (playerInventory == null) return;
            Inventory inventory = playerInventory.Inventory;

            if (selectedSlot >= 0 && inventory.GetSlot(selectedSlot).IsEmpty) selectedSlot = -1;

            for (int i = 0; i < slotViews.Count; i++)
            {
                ItemStack stack = inventory.GetSlot(i);
                bool dimmed = !stack.IsEmpty && !Matches(stack.item, filter);
                slotViews[i].Show(stack, i == selectedSlot, dimmed);
            }

            if (capacityText != null) capacityText.text = $"{inventory.UsedSlots} / {inventory.Capacity}";

            foreach (FilterTab tab in filterTabs)
            {
                if (tab == null || tab.button == null || tab.button.targetGraphic == null) continue;
                tab.button.targetGraphic.color = tab.filter == filter ? tabSelectedColor : tabNormalColor;
            }

            RefreshDetails();
        }

        private void RefreshDetails()
        {
            ItemStack stack = selectedSlot >= 0 && playerInventory != null ? playerInventory.Inventory.GetSlot(selectedSlot) : null;
            bool hasItem = stack != null && !stack.IsEmpty;

            if (detailsRoot != null) detailsRoot.SetActive(hasItem);
            SetButton(useButton, hasItem && stack.item.IsUsable);
            SetButton(dropOneButton, hasItem);
            SetButton(dropAllButton, hasItem && stack.amount > 1);
            if (!hasItem) return;

            ItemData item = stack.item;
            if (detailIcon != null)
            {
                detailIcon.sprite = item.Icon;
                detailIcon.enabled = item.Icon != null;
            }
            if (detailName != null) detailName.text = stack.amount > 1 ? $"{item.DisplayName}  x{stack.amount}" : item.DisplayName;
            if (detailCategory != null) detailCategory.text = item.Category.ToDisplayName();
            if (detailDescription != null) detailDescription.text = item.Description;
            if (detailStats != null) detailStats.text = BuildStatsText(item);

            if (useButtonLabel != null)
            {
                bool equipped = item.IsWeapon && weapons != null && weapons.CurrentWeapon == item.Weapon;
                useButtonLabel.text = item.IsWeapon ? (equipped ? "Elinde" : "Eline Al") : "Kullan";
                if (equipped) SetButton(useButton, false);
            }
        }

        private string BuildStatsText(ItemData item)
        {
            builder.Clear();
            if (item.HealthRestore > 0f) builder.AppendLine($"Can +{item.HealthRestore:0}");
            if (item.HungerRestore > 0f) builder.AppendLine($"Açlık +{item.HungerRestore:0}");
            if (item.StaminaRestore > 0f) builder.AppendLine($"Dayanıklılık +{item.StaminaRestore:0}");
            if (item.IsWeapon)
            {
                builder.AppendLine($"Hasar {item.Weapon.Damage:0}");
                if (item.Weapon.IsRanged) builder.AppendLine($"Şarjör {item.Weapon.MagazineSize}");
            }
            if (item.ResourceType != ResourceType.None)
            {
                builder.AppendLine($"Kasaba kaynağı: {item.ResourceType.ToDisplayName()} ({item.ResourceValue})");
            }
            builder.Append($"Yığın: en fazla {item.MaxStack}");
            return builder.ToString();
        }

        private static bool Matches(ItemData item, InventoryFilter currentFilter)
        {
            switch (currentFilter)
            {
                case InventoryFilter.Food: return item.Category == ItemCategory.Food || item.Category == ItemCategory.Water;
                case InventoryFilter.Medical: return item.Category == ItemCategory.Medical;
                case InventoryFilter.Materials: return item.Category == ItemCategory.Material || item.Category == ItemCategory.Misc;
                case InventoryFilter.Ammo: return item.Category == ItemCategory.Ammo;
                case InventoryFilter.Weapons: return item.Category == ItemCategory.Weapon;
                default: return true;
            }
        }

        private static void SetButton(Button button, bool interactable)
        {
            if (button != null) button.interactable = interactable;
        }

        // ---------------- Kullanıcı işlemleri ----------------

        public void OnSlotClicked(int index, bool rightClick)
        {
            if (playerInventory == null) return;
            ItemStack stack = playerInventory.Inventory.GetSlot(index);
            selectedSlot = stack != null && !stack.IsEmpty ? index : -1;

            if (rightClick && selectedSlot >= 0) playerInventory.UseItemInSlot(selectedSlot);
            Refresh();
        }

        /// <summary>Enter / X: önce kutuyu seçer, zaten seçiliyse eşyayı kullanır.</summary>
        public void OnSlotSubmitted(int index) => OnSlotClicked(index, index == selectedSlot);

        public void SetFilter(InventoryFilter newFilter)
        {
            filter = newFilter;
            Refresh();
        }

        private void UseSelected()
        {
            if (playerInventory == null || selectedSlot < 0) return;
            playerInventory.UseItemInSlot(selectedSlot);
            Refresh();
        }

        private void DropSelected(bool all)
        {
            if (playerInventory == null || selectedSlot < 0) return;
            ItemStack stack = playerInventory.Inventory.GetSlot(selectedSlot);
            if (stack == null || stack.IsEmpty) return;
            playerInventory.DropFromSlot(selectedSlot, all ? stack.amount : 1);
            Refresh();
        }
    }
}
