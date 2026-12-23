using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.InventorySystem;
using UnityEngine;

namespace LastHaven.Building
{
    /// <summary>
    /// Savunma duvarının dayanıklılığı. Seviye yükseldikçe canı artar (BuildingData > maxHealth).
    /// Can sıfırlanınca duvar yıkılır (BuildSlot seviye 0'a döner, yeniden inşa edilmesi gerekir).
    /// Hasar görmüş duvar İnşa panelinden onarılır; bedel eksik can oranına göre hesaplanır.
    /// Phase 8: Gece dalgalarındaki zombiler duvarlara saldırır.
    /// Phase 9: Duvarın canı GameSession'da tutulur ("wallhp:" + yer anahtarı): harita değişince ve kayıttan
    /// yüklenince hasar kaybolmaz.
    ///
    /// Konum: BuildSlot_Wall prefab'ının KÖK nesnesi (BuildSlot ve Health ile birlikte).
    /// </summary>
    [DefaultExecutionOrder(100)] // Start, BuildSlot.Start'tan (seviye kurulumu) SONRA çalışsın.
    [RequireComponent(typeof(BuildSlot))]
    [RequireComponent(typeof(Health))]
    [DisallowMultipleComponent]
    public class Wall : MonoBehaviour
    {
        [Tooltip("Onarım bedeli = seviye bedeli × eksik can oranı × bu çarpan (en az 1).")]
        [SerializeField, Range(0.1f, 1f)] private float repairCostMultiplier = 0.5f;

        private BuildSlot slot;
        private Health health;
        private bool restored;

        public Health Health => health;
        public bool NeedsRepair => slot != null && slot.IsBuilt && health != null && !health.IsDead && health.Current < health.Max - 0.01f;

        private void Awake()
        {
            slot = GetComponent<BuildSlot>();
            health = GetComponent<Health>();
            slot.LevelChanged += OnLevelChanged;
            health.Died += OnDied;
            health.Changed += OnHealthChanged;
        }

        private void Start()
        {
            // Kaydedilmiş hasarı geri yükle (seviye BuildSlot.Start'ta kuruldu).
            GameSession session = GameSession.Instance;
            if (session != null && slot.IsBuilt)
            {
                int saved = session.GetInt(HealthKey, -1);
                if (saved > 0) health.SetCurrent(saved / 10f);
            }
            restored = true;
        }

        private void OnDestroy()
        {
            if (slot != null) slot.LevelChanged -= OnLevelChanged;
            if (health != null)
            {
                health.Died -= OnDied;
                health.Changed -= OnHealthChanged;
            }
        }

        private string HealthKey => "wallhp:" + slot.SlotKey;

        private void OnHealthChanged(float current, float max)
        {
            if (!restored || GameSession.Instance == null || !slot.IsBuilt) return;
            GameSession.Instance.SetInt(HealthKey, Mathf.RoundToInt(current * 10f));
        }

        private void OnLevelChanged(BuildSlot changed, int oldLevel, int newLevel)
        {
            BuildingLevel data = changed.CurrentLevelData;
            if (newLevel <= 0 || data == null) return;

            if (oldLevel <= 0) health.Initialize(data.maxHealth);
            else health.SetMaxHealth(data.maxHealth, true);
        }

        private void OnDied(DamageInfo info)
        {
            string wallName = slot.Building != null ? slot.Building.DisplayName : "Duvar";
            slot.SetLevel(0);
            GameObject player = GameObject.FindWithTag("Player");
            PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory != null) inventory.Notify($"{wallName} yıkıldı!");
        }

        /// <summary>Onarım bedeli (onarım gerekmiyorsa boş liste).</summary>
        public List<ResourceCost> GetRepairCost()
        {
            List<ResourceCost> result = new List<ResourceCost>();
            BuildingLevel data = slot != null ? slot.CurrentLevelData : null;
            if (!NeedsRepair || data == null) return result;

            float missing = 1f - health.Normalized;
            foreach (ResourceCost cost in data.cost)
            {
                if (cost == null || cost.amount <= 0) continue;
                int amount = Mathf.Max(1, Mathf.CeilToInt(cost.amount * missing * repairCostMultiplier));
                result.Add(new ResourceCost(cost.type, amount));
            }
            return result;
        }

        /// <summary>Bedeli öder ve canı doldurur. Sonuç yazısını döner.</summary>
        public string TryRepair(PlayerInventory inventory)
        {
            if (!NeedsRepair) return "Onarım gerekmiyor.";
            List<ResourceCost> cost = GetRepairCost();
            string missing = BuildSystem.Missing(cost, inventory);
            if (missing.Length > 0) return $"Eksik: {missing}";
            if (!BuildSystem.Pay(cost, inventory)) return "Malzeme yetmedi.";
            health.Heal(health.Max);
            return $"{slot.Building.DisplayName} onarıldı.";
        }
    }
}
