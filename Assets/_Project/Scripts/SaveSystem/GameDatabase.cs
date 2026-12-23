using System.Collections.Generic;
using LastHaven.Items;
using LastHaven.Quests;
using LastHaven.Weapons;
using UnityEngine;

namespace LastHaven.SaveSystem
{
    /// <summary>
    /// Kayıt dosyasında eşyalar, silahlar ve görevler ADLARIYLA (ItemId, WeaponId, QuestId) tutulur.
    /// Yüklerken bu liste ile ad → dosya eşleştirilir.
    /// Listeyi elle doldurma: "LAST HAVEN > Create Phase 9 Content" (ya da "Dev > Kayıt Veritabanını Yenile")
    /// projedeki bütün ItemData / WeaponData / QuestData dosyalarını bulup buraya yazar.
    /// Yeni eşya/görev eklersen o menüyü tekrar çalıştır.
    ///
    /// Dosya: ScriptableObjects/Database/GameDatabase.asset (SaveManager'ın Database alanına bağlı).
    /// </summary>
    [CreateAssetMenu(menuName = "LAST HAVEN/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        [field: SerializeField] public List<ItemData> Items { get; private set; } = new List<ItemData>();
        [field: SerializeField] public List<WeaponData> Weapons { get; private set; } = new List<WeaponData>();
        [field: SerializeField] public List<QuestData> Quests { get; private set; } = new List<QuestData>();

        private Dictionary<string, ItemData> itemLookup;
        private Dictionary<string, WeaponData> weaponLookup;
        private Dictionary<string, QuestData> questLookup;

        private void OnEnable()
        {
            itemLookup = null;
            weaponLookup = null;
            questLookup = null;
        }

        public ItemData FindItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (itemLookup == null) itemLookup = Build(Items, i => i.ItemId);
            return itemLookup.TryGetValue(id, out ItemData item) ? item : null;
        }

        public WeaponData FindWeapon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (weaponLookup == null) weaponLookup = Build(Weapons, w => w.WeaponId);
            return weaponLookup.TryGetValue(id, out WeaponData weapon) ? weapon : null;
        }

        public QuestData FindQuest(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (questLookup == null) questLookup = Build(Quests, q => q.QuestId);
            return questLookup.TryGetValue(id, out QuestData quest) ? quest : null;
        }

        private Dictionary<string, T> Build<T>(List<T> list, System.Func<T, string> getId) where T : Object
        {
            Dictionary<string, T> result = new Dictionary<string, T>();
            foreach (T entry in list)
            {
                if (entry == null) continue;
                string id = getId(entry);
                if (string.IsNullOrEmpty(id)) continue;
                if (result.ContainsKey(id))
                {
                    Debug.LogWarning($"[GameDatabase] Aynı kimlik iki kez kullanılmış: '{id}' ({result[id].name} ve {entry.name}).", this);
                    continue;
                }
                result[id] = entry;
            }
            return result;
        }
    }
}
