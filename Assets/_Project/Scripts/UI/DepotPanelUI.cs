using System.Collections.Generic;
using LastHaven.Core;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Depo sandığı penceresi (Phase 10). Sandığa E ile basınca açılır.
    /// Her kaynak türü için: depoda ne kadar var, sende ne kadar var, "Bırak" ve "1 / 5 / 10 Al" düğmeleri.
    /// Açıkken oyun durmaz (GameState.InGameMenu); ESC ya da "Kapat" kapatır.
    ///
    /// Konum: hiçbir yere eklenmez. İlk açılışta kendini sahnede kodla kurar (MenuFactory).
    /// </summary>
    [DisallowMultipleComponent]
    public class DepotPanelUI : MonoBehaviour
    {
        private const int SortingOrder = 40;
        private static readonly int[] WithdrawAmounts = { 1, 5, 10 };

        private static DepotPanelUI instance;

        private class Row
        {
            public ResourceType type;
            public TMP_Text label;
            public Button depositButton;
            public List<Button> withdrawButtons = new List<Button>();
        }

        private Canvas canvas;
        private RectTransform panel;
        private TMP_Text titleText;
        private TMP_Text messageText;
        private Button depositAllButton;
        private readonly List<Row> rows = new List<Row>();

        private StorageDepot depot;
        private PlayerInteractor interactor;
        private PlayerInventory inventory;
        private SettlementStorage storage;
        private InputReader input;
        private bool subscribed;

        public static bool IsOpen => instance != null && instance.canvas != null && instance.canvas.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
        }

        /// <summary>Pencereyi açar. Açılamazsa false döner (çağıran eski davranışa düşer).</summary>
        public static bool Open(StorageDepot target, PlayerInteractor by)
        {
            GameManager gm = GameManager.Instance;
            if (target == null || by == null || by.Inventory == null || gm == null) return false;
            if (gm.CurrentState != GameState.Playing) return false;
            if (TMP_Settings.defaultFontAsset == null) return false;

            if (instance == null)
            {
                GameObject go = new GameObject("DepotPanelUI");
                instance = go.AddComponent<DepotPanelUI>();
            }
            instance.Show(target, by);
            return true;
        }

        private void OnDestroy()
        {
            Unbind();
            if (input != null) input.PausePressed -= OnPausePressed;
            GameManager.StateChanged -= OnStateChanged;
            if (instance == this) instance = null;
        }

        private void Show(StorageDepot target, PlayerInteractor by)
        {
            Unbind();
            depot = target;
            interactor = by;
            inventory = by.Inventory;
            storage = SettlementStorage.Instance;

            if (!subscribed && GameManager.Instance != null)
            {
                subscribed = true;
                input = GameManager.Instance.Input;
                if (input != null) input.PausePressed += OnPausePressed;
                GameManager.StateChanged += OnStateChanged;
            }

            Build(target.AcceptedTypes);
            titleText.text = target.DisplayName.ToUpperInvariant();
            SetMessage("", MenuFactory.MutedColor);

            if (inventory != null) inventory.Inventory.Changed += Refresh;
            if (storage != null) storage.Changed += Refresh;

            MenuFactory.EnsureEventSystem();
            canvas.gameObject.SetActive(true);
            GameManager.Instance.SetState(GameState.InGameMenu);
            Refresh();
        }

        private void Close()
        {
            Hide();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.InGameMenu) gm.SetState(GameState.Playing);
        }

        private void Hide()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
            Unbind();
            if (interactor != null) interactor.RefreshFocus();
            interactor = null;
            depot = null;
        }

        private void Unbind()
        {
            if (inventory != null) inventory.Inventory.Changed -= Refresh;
            if (storage != null) storage.Changed -= Refresh;
            inventory = null;
            storage = null;
        }

        private void OnPausePressed()
        {
            if (IsOpen) Close();
        }

        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.InGameMenu && IsOpen) Hide();
        }

        // ---------------- Kurulum ----------------

        private void Build(IReadOnlyList<ResourceType> types)
        {
            if (canvas != null) Destroy(canvas.gameObject);
            rows.Clear();

            canvas = MenuFactory.CreateCanvas(transform, "DepotCanvas", SortingOrder);
            MenuFactory.CreateOverlay(canvas.transform, "Overlay", new Color(0f, 0f, 0f, 0.45f));

            float height = 330f + types.Count * 140f;
            panel = MenuFactory.CreatePanel(canvas.transform, "DepotPanel", new Vector2(980f, height));
            titleText = MenuFactory.CreateText(panel, "Title", "DEPO", 42, TextAlignmentOptions.Center, MenuFactory.TitleColor, 56f);

            foreach (ResourceType type in types)
            {
                if (type == ResourceType.None) continue;
                Row row = new Row { type = type };
                row.label = MenuFactory.CreateText(panel, "Info_" + type, "", 28, TextAlignmentOptions.Left, MenuFactory.TextColor, 40f);

                RectTransform line = CreateButtonRow(panel, "Buttons_" + type);
                ResourceType captured = type;
                row.depositButton = MenuFactory.CreateButton(line, "Bırak", () => DepositType(captured), 56f);
                foreach (int amount in WithdrawAmounts)
                {
                    int capturedAmount = amount;
                    row.withdrawButtons.Add(MenuFactory.CreateButton(line, $"{amount} Al", () => WithdrawType(captured, capturedAmount), 56f));
                }
                rows.Add(row);
            }

            messageText = MenuFactory.CreateText(panel, "Message", "", 24, TextAlignmentOptions.Center, MenuFactory.MutedColor, 40f);
            RectTransform bottom = CreateButtonRow(panel, "Bottom");
            depositAllButton = MenuFactory.CreateButton(bottom, "Hepsini Bırak", DepositAll, 60f);
            MenuFactory.CreateButton(bottom, "Kapat (Esc)", Close, 60f);
        }

        private static RectTransform CreateButtonRow(Transform parent, string name)
        {
            RectTransform row = MenuFactory.CreateRect(name, parent);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            MenuFactory.SetHeight(row.gameObject, 60f);
            return row;
        }

        // ---------------- Düğmeler ----------------

        private void DepositType(ResourceType type)
        {
            if (inventory == null) return;
            string result = StorageDepot.Deposit(inventory, new[] { type });
            SetMessage(result, result.StartsWith("Depoya") ? MenuFactory.GoodColor : MenuFactory.DangerColor);
        }

        private void DepositAll()
        {
            if (inventory == null || depot == null) return;
            List<ResourceType> types = new List<ResourceType>(depot.AcceptedTypes);
            string result = StorageDepot.Deposit(inventory, types);
            SetMessage(result, result.StartsWith("Depoya") ? MenuFactory.GoodColor : MenuFactory.DangerColor);
        }

        private void WithdrawType(ResourceType type, int amount)
        {
            if (inventory == null) return;
            string result = StorageDepot.Withdraw(inventory, type, amount);
            SetMessage(result, result.StartsWith("Depodan") ? MenuFactory.GoodColor : MenuFactory.DangerColor);
        }

        // ---------------- Görünüm ----------------

        private void Refresh()
        {
            if (inventory == null) return;
            bool anyToDeposit = false;

            foreach (Row row in rows)
            {
                int stock = storage != null ? storage.Get(row.type) : 0;
                int capacity = storage != null ? storage.GetCapacity(row.type) : 0;
                int carried = CarriedUnits(row.type);
                row.label.text = $"{row.type.ToDisplayName()}    Depoda: {stock} / {capacity}    Sende: {carried}";

                row.depositButton.interactable = carried > 0 && storage != null && storage.SpaceFor(row.type) > 0;
                anyToDeposit |= row.depositButton.interactable;
                foreach (Button button in row.withdrawButtons) button.interactable = stock > 0;
            }

            if (depositAllButton != null) depositAllButton.interactable = anyToDeposit;
        }

        private int CarriedUnits(ResourceType type)
        {
            int units = 0;
            foreach (ItemData item in inventory.Inventory.GetDistinctItems())
            {
                if (item != null && item.ResourceType == type && item.ResourceValue > 0)
                    units += inventory.CountItem(item) * item.ResourceValue;
            }
            return units;
        }

        private void SetMessage(string text, Color color)
        {
            if (messageText == null) return;
            messageText.text = text;
            messageText.color = color;
        }
    }
}
