using System;
using LastHaven.Enemies;
using LastHaven.Building;
using LastHaven.Items;
using UnityEngine;

namespace LastHaven.Core
{
    /// <summary>
    /// Oyun olaylarının merkezi. Sistemler birbirini tanımadan haberleşir:
    /// ör. zombi ölünce ZombieController burada "EnemyKilled" yayınlar;
    /// PlayerProgression (XP/altın) ve ileride QuestManager bunu dinler.
    /// Bir sahne nesnesine eklenmez; kodda doğrudan kullanılır.
    /// Phase 4: ItemCollected ve ItemUsed eklendi.
    /// Phase 5: NpcTalkedTo ve QuestSignal eklendi (QuestManager dinler).
    /// Phase 6: BuildingChanged ve SettlementDayStarted eklendi.
    /// </summary>
    public static class GameEvents
    {
        /// <summary>Bir düşman öldü: (düşman verisi, ölüm konumu)</summary>
        public static event Action<EnemyData, Vector3> EnemyKilled;

        /// <summary>Oyuncu bir düşmana hasar verdi: (düşman verisi, düşen can)</summary>
        public static event Action<EnemyData, float> EnemyDamagedByPlayer;

        /// <summary>Oyuncu öldü.</summary>
        public static event Action PlayerDied;

        /// <summary>Oyuncu yerden ya da sandıktan eşya aldı: (eşya, miktar)</summary>
        public static event Action<ItemData, int> ItemCollected;

        /// <summary>Oyuncu bir eşya kullandı (yedi, içti, sardı).</summary>
        public static event Action<ItemData> ItemUsed;

        /// <summary>Oyuncu bir NPC ile konuşmaya başladı: (NPCData.NpcId)</summary>
        public static event Action<string> NpcTalkedTo;

        /// <summary>Oyunda bir olay oldu: (sinyal adı). Ör. "campfire_lit". Görev hedefleri dinler.</summary>
        public static event Action<string> QuestSignal;

        /// <summary>Bir yapı inşa edildi, yükseltildi ya da yıkıldı: (yapı verisi, yeni seviye; 0 = yıkıldı)</summary>
        public static event Action<BuildingData, int> BuildingChanged;

        /// <summary>Kasabada yeni bir gün başladı: (gün numarası)</summary>
        public static event Action<int> SettlementDayStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            EnemyKilled = null;
            EnemyDamagedByPlayer = null;
            PlayerDied = null;
            ItemCollected = null;
            ItemUsed = null;
            NpcTalkedTo = null;
            QuestSignal = null;
            BuildingChanged = null;
            SettlementDayStarted = null;
        }

        public static void RaiseEnemyKilled(EnemyData data, Vector3 position) => EnemyKilled?.Invoke(data, position);
        public static void RaiseEnemyDamagedByPlayer(EnemyData data, float amount) => EnemyDamagedByPlayer?.Invoke(data, amount);
        public static void RaisePlayerDied() => PlayerDied?.Invoke();
        public static void RaiseItemCollected(ItemData item, int amount) => ItemCollected?.Invoke(item, amount);
        public static void RaiseItemUsed(ItemData item) => ItemUsed?.Invoke(item);
        public static void RaiseNpcTalkedTo(string npcId) => NpcTalkedTo?.Invoke(npcId);

        public static void RaiseBuildingChanged(BuildingData data, int level) => BuildingChanged?.Invoke(data, level);
        public static void RaiseSettlementDayStarted(int day) => SettlementDayStarted?.Invoke(day);

        public static void RaiseQuestSignal(string signalId)
        {
            if (!string.IsNullOrEmpty(signalId)) QuestSignal?.Invoke(signalId);
        }
    }
}
