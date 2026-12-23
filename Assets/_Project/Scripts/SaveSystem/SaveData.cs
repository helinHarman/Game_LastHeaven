using System;
using System.Collections.Generic;

namespace LastHaven.SaveSystem
{
    /// <summary>
    /// Diske yazılan kayıt dosyasının içeriği (JSON). Sadece veri; mantık SaveManager'da.
    /// Yeni bir şey kaydetmek gerekirse buraya alan ekle (eski kayıtlarda o alan boş gelir).
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int version;
        public string savedAt;
        public float playTimeSeconds;

        public string scene;
        public float playerX;
        public float playerY;

        public PlayerSave player = new PlayerSave();
        public SettlementSave settlement = new SettlementSave();
        public List<QuestSave> quests = new List<QuestSave>();

        /// <summary>GameSession bayrakları: alınan eşyalar, yakılan ateş, yayınlanan sinyaller...</summary>
        public List<string> flags = new List<string>();
        /// <summary>GameSession sayıları: yapı seviyeleri, duvar canı, geliştirmeler, dalga sayısı...</summary>
        public List<KeyValue> numbers = new List<KeyValue>();
    }

    [Serializable]
    public class PlayerSave
    {
        public float health = -1f;
        public float hunger = -1f;
        public float stamina = -1f;
        public int level = 1;
        public int xp;
        public int gold;
        public string currentWeapon;
        public List<ItemAmount> items = new List<ItemAmount>();
        public List<KeyValue> magazines = new List<KeyValue>();
    }

    [Serializable]
    public class SettlementSave
    {
        public int day = 1;
        public float dayTimer;
        public int morale = 60;
        public int residents;
        public List<KeyValue> stock = new List<KeyValue>();
    }

    [Serializable]
    public class QuestSave
    {
        public string questId;
        public int state;
        public int startOrder;
        public int[] counts = new int[0];
    }

    [Serializable]
    public class ItemAmount
    {
        public string id;
        public int amount;

        public ItemAmount() { }

        public ItemAmount(string id, int amount)
        {
            this.id = id;
            this.amount = amount;
        }
    }

    [Serializable]
    public class KeyValue
    {
        public string key;
        public int value;

        public KeyValue() { }

        public KeyValue(string key, int value)
        {
            this.key = key;
            this.value = value;
        }
    }

    /// <summary>Ana menüde "Devam Et" altında gösterilen kısa özet.</summary>
    public struct SaveSummary
    {
        public bool exists;
        public string savedAt;
        public string sceneName;
        public int day;
        public int level;
    }
}
