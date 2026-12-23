using UnityEngine;

namespace LastHaven.NPC
{
    /// <summary>
    /// Bir NPC'nin kimliği. Görevler NPC'yi NpcId ile tanır (ör. "old_resident").
    /// Oluşturma: Create > LAST HAVEN > NPC Data.
    /// </summary>
    [CreateAssetMenu(fileName = "NPC_New", menuName = "LAST HAVEN/NPC Data")]
    public class NPCData : ScriptableObject
    {
        [field: Tooltip("Görevlerde kullanılan kimlik. Değiştirme.")]
        [field: SerializeField] public string NpcId { get; private set; } = "npc";
        [field: SerializeField] public string DisplayName { get; private set; } = "NPC";
        [field: Tooltip("Diyalog kutusunda görünen resim.")]
        [field: SerializeField] public Sprite Portrait { get; private set; }
        [field: SerializeField] public string Role { get; private set; } = "";
    }
}
