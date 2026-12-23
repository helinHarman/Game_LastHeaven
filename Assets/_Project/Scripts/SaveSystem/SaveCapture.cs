using System;
using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.InventorySystem;
using LastHaven.Player;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using LastHaven.Weapons;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastHaven.SaveSystem
{
    /// <summary>
    /// OYUN -> KAYIT: oyuncunun, dünyanın, görevlerin ve kasabanın şu anki hâlini SaveData'ya kopyalar.
    /// Tersini SaveRestore yapar. Kayda yeni bir bilgi eklersen ikisini de güncelle.
    /// </summary>
    public static class SaveCapture
    {
        /// <summary>Oyunun şu anki hâlinden yeni bir kayıt oluşturur.</summary>
        public static SaveData Capture(float playTime)
        {
            SaveData data = new SaveData
            {
                version = SaveManager.SaveVersion,
                savedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
                playTimeSeconds = playTime,
                scene = SceneManager.GetActiveScene().name
            };

            // Oyuncu
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                data.playerX = player.transform.position.x;
                data.playerY = player.transform.position.y;
                CapturePlayer(player, data.player);
            }

            CaptureWorld(data);
            CaptureQuests(data);
            CaptureSettlement(data);
            return data;
        }

        private static void CaptureWorld(SaveData data)
        {
            GameSession session = GameSession.Instance;
            if (session != null)
            {
                data.flags = session.ExportFlags();
                foreach (KeyValuePair<string, int> pair in session.ExportNumbers()) data.numbers.Add(new KeyValue(pair.Key, pair.Value));
            }
        }

        private static void CaptureQuests(SaveData data)
        {
            if (QuestManager.Instance != null)
            {
                foreach (QuestProgress progress in QuestManager.Instance.AllProgress)
                {
                    if (progress.Quest == null || string.IsNullOrEmpty(progress.Quest.QuestId)) continue;
                    data.quests.Add(new QuestSave
                    {
                        questId = progress.Quest.QuestId,
                        state = (int)progress.State,
                        startOrder = progress.StartOrder,
                        counts = (int[])progress.Counts.Clone()
                    });
                }
            }
        }

        private static void CaptureSettlement(SaveData data)
        {
            SettlementManager settlement = SettlementManager.Instance;
            if (settlement != null)
            {
                data.settlement.day = settlement.Day;
                data.settlement.dayTimer = settlement.DayTimer;
                data.settlement.morale = settlement.Morale;
                data.settlement.residents = settlement.Residents;
            }
            if (SettlementStorage.Instance != null)
            {
                foreach (KeyValuePair<ResourceType, int> pair in SettlementStorage.Instance.ExportStock())
                {
                    data.settlement.stock.Add(new KeyValue(pair.Key.ToString(), pair.Value));
                }
            }
        }

        private static void CapturePlayer(GameObject player, PlayerSave save)
        {
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                Inventory inv = inventory.Inventory;
                for (int i = 0; i < inv.Capacity; i++)
                {
                    ItemStack slot = inv.GetSlot(i);
                    if (slot != null && !slot.IsEmpty && slot.item != null) save.items.Add(new ItemAmount(slot.item.ItemId, slot.amount));
                }
            }

            Health health = player.GetComponent<Health>();
            if (health != null) save.health = health.Current;

            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats != null)
            {
                save.hunger = stats.Hunger;
                save.stamina = stats.Stamina;
            }

            PlayerProgression progression = player.GetComponent<PlayerProgression>();
            if (progression != null)
            {
                save.level = progression.Level;
                save.xp = progression.Xp;
                save.gold = progression.Gold;
            }

            WeaponController weapons = player.GetComponent<WeaponController>();
            if (weapons != null)
            {
                save.currentWeapon = weapons.CurrentWeapon != null ? weapons.CurrentWeapon.WeaponId : "";
                foreach (KeyValuePair<WeaponData, int> pair in weapons.GetMagazineSnapshot())
                {
                    if (pair.Key != null) save.magazines.Add(new KeyValue(pair.Key.WeaponId, pair.Value));
                }
            }
        }
    }
}
