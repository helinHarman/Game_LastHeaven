using System;
using LastHaven.Enemies;
using LastHaven.Items;
using UnityEngine;

namespace LastHaven.Quests
{
    public enum QuestObjectiveType
    {
        /// <summary>Envanterde belirli sayıda eşya olsun (Item + Required Amount).</summary>
        CollectItem,
        /// <summary>Düşman öldür. Enemy boşsa herhangi bir düşman sayılır.</summary>
        KillEnemy,
        /// <summary>Bir NPC ile konuş (Target Id = NPCData.NpcId).</summary>
        TalkToNpc,
        /// <summary>Oyundaki bir olay (Target Id). Ör. "campfire_lit" (Campfire), bir bölgeye girmek (QuestTriggerZone).</summary>
        Signal
    }

    /// <summary>Görevin tek bir hedefi. QuestData içinde liste olarak durur.</summary>
    [Serializable]
    public class QuestObjective
    {
        public QuestObjectiveType type = QuestObjectiveType.CollectItem;

        [Tooltip("Görev listesinde görünen yazı. Ör. \"Odun topla\".")]
        public string description = "Hedef";

        [Tooltip("CollectItem için eşya.")]
        public ItemData item;

        [Tooltip("KillEnemy için düşman türü. Boş = herhangi bir düşman.")]
        public EnemyData enemy;

        [Tooltip("TalkToNpc için NPC kimliği, Signal için olay adı.")]
        public string targetId;

        [Min(1)] public int requiredAmount = 1;

        [Tooltip("CollectItem + görev bir NPC'ye teslim ediliyorsa: teslimde eşyalar envanterden alınır.")]
        public bool consumeOnTurnIn = true;
    }
}
