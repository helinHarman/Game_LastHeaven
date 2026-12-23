using System;
using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using LastHaven.Weapons;
using UnityEngine;

namespace LastHaven.SaveSystem
{
    /// <summary>
    /// KAYIT -> OYUN: SaveData'daki bilgileri oyuna geri yükler. Kayıttaki kimlikleri (eşya, silah, görev)
    /// GameDatabase ile asset'lere çevirir. Tersini SaveCapture yapar.
    /// </summary>
    public class SaveRestore
    {
        private readonly GameDatabase database;

        public SaveRestore(GameDatabase database)
        {
            this.database = database;
        }

        /// <summary>Dünya, görevler ve kasaba. Yeni sahnedeki Start'lardan ÖNCE çağrılmalı.</summary>
        public void ApplyWorld(SaveData data)
        {
            RestoreFlags(data);
            RestoreQuests(data);
            RestoreSettlement(data);
        }

        private static void RestoreFlags(SaveData data)
        {
            GameSession session = GameSession.Instance;
            if (session != null)
            {
                List<KeyValuePair<string, int>> numbers = new List<KeyValuePair<string, int>>();
                foreach (KeyValue entry in data.numbers)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.key)) numbers.Add(new KeyValuePair<string, int>(entry.key, entry.value));
                }
                session.ImportWorld(data.flags, numbers);
            }
        }

        private void RestoreQuests(SaveData data)
        {
            if (QuestManager.Instance != null)
            {
                List<QuestProgress> restored = new List<QuestProgress>();
                foreach (QuestSave saved in data.quests)
                {
                    QuestData quest = database.FindQuest(saved.questId);
                    if (quest == null)
                    {
                        Debug.LogWarning($"[SaveRestore] Görev bulunamadı: '{saved.questId}'. Veritabanını yenile.");
                        continue;
                    }
                    QuestProgress progress = new QuestProgress(quest, saved.startOrder);
                    progress.State = (QuestState)Mathf.Clamp(saved.state, 0, (int)QuestState.Completed);
                    if (saved.counts != null)
                    {
                        for (int i = 0; i < progress.Counts.Length && i < saved.counts.Length; i++) progress.Counts[i] = saved.counts[i];
                    }
                    restored.Add(progress);
                }
                QuestManager.Instance.RestoreProgress(restored);
            }
        }

        private static void RestoreSettlement(SaveData data)
        {
            if (SettlementStorage.Instance != null)
            {
                Dictionary<ResourceType, int> stock = new Dictionary<ResourceType, int>();
                foreach (KeyValue entry in data.settlement.stock)
                {
                    if (entry != null && Enum.TryParse(entry.key, out ResourceType type)) stock[type] = entry.value;
                }
                SettlementStorage.Instance.RestoreStock(stock);
            }

            if (SettlementManager.Instance != null)
            {
                SettlementSave s = data.settlement;
                SettlementManager.Instance.RestoreState(s.day, s.dayTimer, s.morale, s.residents);
            }
        }

        /// <summary>Oyuncu. Sahne açıldıktan bir kare sonra, oyuncu nesnesi hazırken çağrılmalı.</summary>
        public void ApplyPlayer(GameObject player, PlayerSave save)
        {
            if (player == null || save == null)
            {
                Debug.LogWarning("[SaveRestore] Sahnede 'Player' etiketli oyuncu yok; oyuncu verisi yüklenemedi.");
                return;
            }

            RestoreInventory(player, save);

            PlayerProgression progression = player.GetComponent<PlayerProgression>();
            if (progression != null) progression.Restore(save.level, save.xp, save.gold);

            // Geliştirmeler (azami can vb.) PlayerUpgrades.Start'ta GameSession'dan zaten uygulandı.
            Health health = player.GetComponent<Health>();
            if (health != null && save.health > 0f) health.SetCurrent(save.health);

            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats != null && save.hunger >= 0f) stats.RestoreState(save.hunger, Mathf.Max(0f, save.stamina));

            RestoreWeapons(player, save);
        }

        private void RestoreInventory(GameObject player, PlayerSave save)
        {
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                Inventory inv = inventory.Inventory;
                for (int i = 0; i < inv.Capacity; i++)
                {
                    ItemStack slot = inv.GetSlot(i);
                    if (slot != null && !slot.IsEmpty) inv.RemoveFromSlot(i, slot.amount);
                }
                foreach (ItemAmount entry in save.items)
                {
                    ItemData item = database.FindItem(entry.id);
                    if (item == null)
                    {
                        Debug.LogWarning($"[SaveRestore] Eşya bulunamadı: '{entry.id}'. Veritabanını yenile.");
                        continue;
                    }
                    inv.TryAdd(item, entry.amount);
                }
            }
        }

        private void RestoreWeapons(GameObject player, PlayerSave save)
        {
            WeaponController weapons = player.GetComponent<WeaponController>();
            if (weapons != null)
            {
                Dictionary<WeaponData, int> magazines = new Dictionary<WeaponData, int>();
                foreach (KeyValue entry in save.magazines)
                {
                    WeaponData weapon = database.FindWeapon(entry.key);
                    if (weapon != null) magazines[weapon] = entry.value;
                }
                weapons.RestoreMagazines(magazines);
                WeaponData current = database.FindWeapon(save.currentWeapon);
                if (current != null) weapons.Equip(current);
            }
        }
    }
}
