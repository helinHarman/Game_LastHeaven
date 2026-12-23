using System.Collections.Generic;
using LastHaven.InventorySystem;
using UnityEngine;

namespace LastHaven.Quests
{
    /// <summary>
    /// Bir görevin bütün ayarları. Yeni görev = yeni QuestData dosyası, kod değişmez.
    /// Oluşturma: Create > LAST HAVEN > Quest Data.
    /// - Turn In Npc Id boşsa hedefler bitince görev kendiliğinden tamamlanır.
    ///   Doluysa görev "Teslim edilmeye hazır" olur; o NPC'nin diyaloğundaki "Teslim et" seçeneğiyle biter.
    /// - Next Quest: bu görev bitince sıradaki görev. "Start Next Automatically" kapalıysa sıradaki görevi bir NPC verir.
    /// </summary>
    [CreateAssetMenu(fileName = "Quest_New", menuName = "LAST HAVEN/Quest Data")]
    public class QuestData : ScriptableObject
    {
        [field: Header("Genel")]
        [field: Tooltip("Kayıt sisteminde (Phase 9) kullanılan benzersiz kimlik. Değiştirme.")]
        [field: SerializeField] public string QuestId { get; private set; } = "new_quest";
        [field: SerializeField] public string Title { get; private set; } = "Yeni Görev";
        [field: SerializeField, TextArea(2, 5)] public string Description { get; private set; } = "";
        [field: Tooltip("Hikâye bölümü (GDD: Bölüm 1-5).")]
        [field: SerializeField, Min(1)] public int Chapter { get; private set; } = 1;
        [field: SerializeField] public bool IsMainQuest { get; private set; } = true;

        [field: Header("Hedefler")]
        [field: SerializeField] public List<QuestObjective> Objectives { get; private set; } = new List<QuestObjective>();

        [field: Header("Teslim")]
        [field: Tooltip("Boş = hedefler bitince otomatik tamamlanır. Dolu = bu NPC'ye teslim edilir (NPCData.NpcId).")]
        [field: SerializeField] public string TurnInNpcId { get; private set; } = "";

        [field: Header("Ödüller")]
        [field: SerializeField, Min(0)] public int XpReward { get; private set; } = 50;
        [field: SerializeField, Min(0)] public int GoldReward { get; private set; } = 10;
        [field: SerializeField] public List<ItemStack> ItemRewards { get; private set; } = new List<ItemStack>();

        [field: Header("Hikâye akışı")]
        [field: SerializeField] public QuestData NextQuest { get; private set; }
        [field: SerializeField] public bool StartNextAutomatically { get; private set; } = true;

        public bool NeedsTurnIn => !string.IsNullOrEmpty(TurnInNpcId);
    }
}
