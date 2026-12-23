using System.Collections.Generic;
using System.Text;
using LastHaven.Building;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.InventorySystem;
using LastHaven.Player;
using LastHaven.Settlement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// İnşa paneli. Bir inşa noktasında E'ye basınca açılır:
    /// - Yapının adı, seviyesi, açıklaması, (duvarsa) dayanıklılığı,
    /// - Sonraki seviyenin bedeli ve elindeki/depodaki miktar,
    /// - Düğmeler: İnşa Et / Yükselt, Onar (duvar), yapının özelliği (Tedavi ol, Mermi üret, Depoya bırak), Kapat.
    /// Açıkken oyun durmaz (GameState.InGameMenu); ESC kapatır.
    ///
    /// Konum: GameplayUI Canvas'ı ("LAST HAVEN > Create Settlement UI" ekler).
    /// </summary>
    [DisallowMultipleComponent]
    public class BuildPanelUI : MonoBehaviour
    {
        public static BuildPanelUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text messageText;

        [Header("Düğmeler")]
        [SerializeField] private Button upgradeButton;
        [SerializeField] private TMP_Text upgradeLabel;
        [SerializeField] private Button repairButton;
        [SerializeField] private TMP_Text repairLabel;
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private Button closeButton;

        [Header("Renkler")]
        [SerializeField] private Color okColor = new Color(0.6f, 0.9f, 0.55f, 1f);
        [SerializeField] private Color missingColor = new Color(1f, 0.5f, 0.45f, 1f);

        private readonly StringBuilder builder = new StringBuilder();
        private BuildSlot slot;
        private Wall wall;
        private IBuildingAction buildingAction;
        private PlayerInteractor interactor;
        private PlayerInventory inventory;
        private InputReader input;

        public bool IsOpen => panel != null && panel.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            if (panel != null) panel.SetActive(false);
            if (upgradeButton != null) upgradeButton.onClick.AddListener(OnUpgradeClicked);
            if (repairButton != null) repairButton.onClick.AddListener(OnRepairClicked);
            if (actionButton != null) actionButton.onClick.AddListener(OnActionClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        private void Start()
        {
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null) input.PausePressed += OnPausePressed;
            GameManager.StateChanged += OnGameStateChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (input != null) input.PausePressed -= OnPausePressed;
            GameManager.StateChanged -= OnGameStateChanged;
            Unbind();
        }

        // ---------------- Aç / kapat ----------------

        public void Open(BuildSlot target, PlayerInteractor by)
        {
            GameManager gm = GameManager.Instance;
            if (target == null || panel == null || gm == null || gm.CurrentState != GameState.Playing) return;

            Unbind();
            slot = target;
            wall = target.GetComponent<Wall>();
            buildingAction = target.GetComponent<IBuildingAction>();
            interactor = by;
            inventory = by != null ? by.Inventory : null;

            slot.LevelChanged += OnSlotLevelChanged;
            if (wall != null && wall.Health != null) wall.Health.Changed += OnWallHealthChanged;
            if (inventory != null) inventory.Inventory.Changed += Refresh;
            if (SettlementStorage.Instance != null) SettlementStorage.Instance.Changed += Refresh;

            SetMessage("", okColor);
            panel.SetActive(true);
            gm.SetState(GameState.InGameMenu);
            Refresh();
        }

        public void Close()
        {
            if (panel != null) panel.SetActive(false);
            Unbind();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.InGameMenu) gm.SetState(GameState.Playing);
            if (interactor != null) interactor.RefreshFocus();
            interactor = null;
        }

        private void Unbind()
        {
            if (slot != null) slot.LevelChanged -= OnSlotLevelChanged;
            if (wall != null && wall.Health != null) wall.Health.Changed -= OnWallHealthChanged;
            if (inventory != null) inventory.Inventory.Changed -= Refresh;
            if (SettlementStorage.Instance != null) SettlementStorage.Instance.Changed -= Refresh;
            slot = null;
            wall = null;
            buildingAction = null;
            inventory = null;
        }

        private void OnPausePressed()
        {
            if (IsOpen) Close();
        }

        private void OnGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.InGameMenu && IsOpen)
            {
                panel.SetActive(false);
                Unbind();
            }
        }

        private void OnSlotLevelChanged(BuildSlot changed, int oldLevel, int newLevel) => Refresh();
        private void OnWallHealthChanged(float current, float max) => Refresh();

        // ---------------- Düğmeler ----------------

        private void OnUpgradeClicked()
        {
            if (slot == null) return;
            bool wasBuilt = slot.IsBuilt;
            int before = slot.Level;
            string result = slot.TryUpgrade(inventory);
            SetMessage(result, slot.Level > before ? okColor : missingColor);
            if (slot.Level > before && inventory != null) inventory.Notify(result);
            if (!wasBuilt && slot.IsBuilt) wall = slot.GetComponent<Wall>();
            Refresh();
        }

        private void OnRepairClicked()
        {
            if (wall == null) return;
            bool needed = wall.NeedsRepair;
            string result = wall.TryRepair(inventory);
            SetMessage(result, needed && !wall.NeedsRepair ? okColor : missingColor);
            Refresh();
        }

        private void OnActionClicked()
        {
            if (buildingAction == null) return;
            bool ok = buildingAction.CanUse(inventory, out string reason);
            string result = ok ? buildingAction.Use(inventory) : reason;
            SetMessage(result, ok ? okColor : missingColor);
            Refresh();
        }

        // ---------------- Görünüm ----------------

        private void Refresh()
        {
            if (!IsOpen || slot == null || slot.Building == null) return;
            BuildingData data = slot.Building;
            BuildingLevel current = slot.CurrentLevelData;
            BuildingLevel next = slot.NextLevelData;

            if (icon != null)
            {
                Sprite sprite = data.Icon != null ? data.Icon : data.GetLevel(1)?.sprite;
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }
            if (titleText != null) titleText.text = data.DisplayName;

            if (levelText != null)
            {
                builder.Clear();
                builder.Append(slot.IsBuilt ? $"Seviye {slot.Level}/{data.MaxLevel}: {current?.levelName}" : "Henüz inşa edilmedi");
                if (wall != null && slot.IsBuilt && wall.Health != null)
                {
                    builder.Append($"\nDayanıklılık: {wall.Health.Current:0}/{wall.Health.Max:0}");
                }
                levelText.text = builder.ToString();
            }
            if (descriptionText != null) descriptionText.text = data.Description;

            // Sonraki seviye
            if (costText != null)
            {
                builder.Clear();
                if (next == null)
                {
                    builder.Append("En yüksek seviyeye ulaşıldı.");
                }
                else
                {
                    builder.Append(slot.IsBuilt ? $"Sonraki: {next.levelName}\n" : $"İnşa: {next.levelName}\n");
                    int playerLevel = BuildSystem.PlayerLevel(inventory);
                    if (next.requiredPlayerLevel > 1)
                    {
                        string color = playerLevel >= next.requiredPlayerLevel ? Hex(okColor) : Hex(missingColor);
                        builder.Append($"<color={color}>Oyuncu seviyesi {next.requiredPlayerLevel}</color>\n");
                    }
                    AppendCosts(next.cost);
                }
                costText.text = builder.ToString();
            }

            // İnşa / yükselt
            if (upgradeButton != null)
            {
                upgradeButton.gameObject.SetActive(next != null);
                upgradeButton.interactable = next != null && slot.CanUpgrade(inventory, out _);
            }
            if (upgradeLabel != null) upgradeLabel.text = slot.IsBuilt ? "Yükselt" : "İnşa Et";

            // Onar
            bool showRepair = wall != null && slot.IsBuilt;
            if (repairButton != null)
            {
                repairButton.gameObject.SetActive(showRepair);
                if (showRepair)
                {
                    List<ResourceCost> repairCost = wall.GetRepairCost();
                    repairButton.interactable = wall.NeedsRepair && BuildSystem.CanAfford(repairCost, inventory);
                    if (repairLabel != null)
                    {
                        repairLabel.text = wall.NeedsRepair ? $"Onar ({BuildSystem.Format(repairCost)})" : "Onar (hasar yok)";
                    }
                }
            }

            // Yapının özelliği
            bool showAction = buildingAction != null && slot.IsBuilt;
            if (actionButton != null)
            {
                actionButton.gameObject.SetActive(showAction);
                if (showAction)
                {
                    actionButton.interactable = buildingAction.CanUse(inventory, out _);
                    if (actionLabel != null) actionLabel.text = buildingAction.ActionLabel;
                }
            }
        }

        private void AppendCosts(List<ResourceCost> costs)
        {
            foreach (ResourceCost cost in costs)
            {
                if (cost == null || cost.amount <= 0) continue;
                int have = BuildSystem.Available(cost.type, inventory);
                string color = have >= cost.amount ? Hex(okColor) : Hex(missingColor);
                builder.Append($"<color={color}>• {cost.amount} {ResourceManagement.ResourceTypeNames.ToDisplayName(cost.type)}  (var: {have})</color>\n");
            }
        }

        private void SetMessage(string text, Color color)
        {
            if (messageText == null) return;
            messageText.text = text;
            messageText.color = color;
        }

        private static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);
    }
}
