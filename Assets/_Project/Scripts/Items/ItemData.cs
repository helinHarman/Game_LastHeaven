using LastHaven.ResourceManagement;
using LastHaven.Weapons;
using UnityEngine;

namespace LastHaven.Items
{
    /// <summary>
    /// Bir eşyanın bütün ayarları. Yeni eşya = yeni bir ItemData dosyası, kod değişmez.
    /// Oluşturma: Project'te sağ tık > Create > LAST HAVEN > Item Data
    /// (ya da "LAST HAVEN > Create Phase 4 Items and Prefabs" menüsü hazır eşyaları üretir).
    ///
    /// - Kullanılabilir eşya: "Kullanım" başlığındaki değerlerden en az biri 0'dan büyükse.
    /// - Silah eşyası: Weapon alanı doluysa. Envanterdeyken silah listesine girer, "Kullan" = eline al.
    /// - Kaynak: Resource Type doluysa Phase 6'da kasaba deposuna aktarılabilir.
    /// </summary>
    [CreateAssetMenu(fileName = "Item_New", menuName = "LAST HAVEN/Item Data")]
    public class ItemData : ScriptableObject
    {
        [field: Header("Genel")]
        [field: Tooltip("Kayıt sisteminde (Phase 9) kullanılan benzersiz kimlik. Değiştirme.")]
        [field: SerializeField] public string ItemId { get; private set; } = "new_item";
        [field: SerializeField] public string DisplayName { get; private set; } = "Yeni Eşya";
        [field: SerializeField, TextArea(2, 4)] public string Description { get; private set; } = "";
        [field: SerializeField] public Sprite Icon { get; private set; }
        [field: SerializeField] public ItemCategory Category { get; private set; } = ItemCategory.Misc;
        [field: Tooltip("Bir envanter kutusunda en fazla kaç tane üst üste durur.")]
        [field: SerializeField, Min(1)] public int MaxStack { get; private set; } = 10;

        [field: Header("Kullanım (0 = etkisiz)")]
        [field: SerializeField, Min(0f)] public float HealthRestore { get; private set; }
        [field: SerializeField, Min(0f)] public float HungerRestore { get; private set; }
        [field: SerializeField, Min(0f)] public float StaminaRestore { get; private set; }

        [field: Header("Silah (sadece silah eşyaları)")]
        [field: SerializeField] public WeaponData Weapon { get; private set; }

        [field: Header("Kaynak (Phase 6: kasaba deposu)")]
        [field: SerializeField] public ResourceType ResourceType { get; private set; } = ResourceType.None;
        [field: Tooltip("Bir tanesi kasabaya kaç birim kaynak olarak sayılır.")]
        [field: SerializeField, Min(0)] public int ResourceValue { get; private set; } = 1;

        public bool IsWeapon => Weapon != null;
        public bool HasUseEffect => HealthRestore > 0f || HungerRestore > 0f || StaminaRestore > 0f;
        public bool IsUsable => HasUseEffect || IsWeapon;
    }
}
