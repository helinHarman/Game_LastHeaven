using LastHaven.Combat;
using LastHaven.Items;
using UnityEngine;

namespace LastHaven.Weapons
{
    public enum WeaponType
    {
        Melee,
        Ranged
    }

    /// <summary>
    /// Bir silahın bütün ayarları. Yeni silah = yeni bir WeaponData dosyası, kod değişmez.
    /// Oluşturma: Project'te sağ tık > Create > LAST HAVEN > Weapon Data.
    /// Melee silahlar "Ateşli silah" başlığını, ateşli silahlar "Yakın dövüş" başlığını kullanmaz.
    /// Phase 4: "Ammo Item" eklendi. Ateşli silahın yedek mermisi envanterdeki bu eşyadan sayılır.
    /// Güncelleme paketi: "Required Level" eklendi (silahlar seviye atladıkça açılır).
    /// </summary>
    [CreateAssetMenu(fileName = "Weapon_New", menuName = "LAST HAVEN/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        [field: Header("Genel")]
        [field: SerializeField] public string WeaponId { get; private set; } = "pipe";
        [field: SerializeField] public string DisplayName { get; private set; } = "Demir Boru";
        [field: SerializeField] public Sprite Icon { get; private set; }
        [field: SerializeField] public WeaponType Type { get; private set; } = WeaponType.Melee;
        [field: Tooltip("Güncelleme paketi: Bu silahı kullanmak için gereken oyuncu seviyesi. Daha düşük seviyede çantada durur ama ele alınamaz.")]
        [field: SerializeField, Min(1)] public int RequiredLevel { get; private set; } = 1;

        [field: Header("Hasar")]
        [field: SerializeField, Min(0f)] public float Damage { get; private set; } = 25f;
        [field: Tooltip("İki saldırı arasındaki en kısa süre (saniye).")]
        [field: SerializeField, Min(0.05f)] public float AttackCooldown { get; private set; } = 0.5f;
        [field: SerializeField, Min(0f)] public float KnockbackForce { get; private set; } = 4f;

        [field: Header("Yakın dövüş")]
        [field: Tooltip("Vuruşun ulaştığı mesafe (birim).")]
        [field: SerializeField, Min(0.1f)] public float MeleeRange { get; private set; } = 1.1f;
        [field: Tooltip("Tuşa basıldıktan sonra vuruşun isabet ettiği an (saniye).")]
        [field: SerializeField, Min(0f)] public float MeleeWindup { get; private set; } = 0.1f;

        [field: Header("Ateşli silah")]
        [field: SerializeField] public Projectile ProjectilePrefab { get; private set; }
        [field: SerializeField, Min(0.1f)] public float ProjectileSpeed { get; private set; } = 18f;
        [field: SerializeField, Min(0.5f)] public float Range { get; private set; } = 10f;
        [field: Tooltip("Bu silahın kullandığı mermi eşyası (ör. Item_PistolAmmo). Yedek mermi envanterden sayılır.")]
        [field: SerializeField] public ItemData AmmoItem { get; private set; }
        [field: SerializeField, Min(1)] public int MagazineSize { get; private set; } = 12;
        [field: SerializeField, Min(0f)] public float ReloadTime { get; private set; } = 1.2f;
        [field: Tooltip("Mermilerin rastgele sapma açısı (derece).")]
        [field: SerializeField, Range(0f, 30f)] public float SpreadAngle { get; private set; } = 2f;
        [field: Tooltip("Açıksa sol tık basılı tutuldukça ateş eder.")]
        [field: SerializeField] public bool Automatic { get; private set; }

        [field: Header("Ses (opsiyonel, Phase 10'da doldurulacak)")]
        [field: SerializeField] public AudioClip AttackSound { get; private set; }
        [field: SerializeField] public AudioClip ReloadSound { get; private set; }
        [field: SerializeField] public AudioClip EmptySound { get; private set; }

        public bool IsRanged => Type == WeaponType.Ranged;
    }
}
