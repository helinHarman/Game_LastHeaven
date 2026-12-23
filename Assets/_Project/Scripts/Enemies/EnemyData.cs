using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Bir zombi türünün bütün ayarları. Yeni zombi türü = yeni bir EnemyData dosyası, kod değişmez.
    /// Oluşturma: Project'te sağ tık > Create > LAST HAVEN > Enemy Data.
    /// Varsayılan değerler "Normal Zombie" içindir.
    /// </summary>
    [CreateAssetMenu(fileName = "Enemy_New", menuName = "LAST HAVEN/Enemy Data")]
    public class EnemyData : ScriptableObject
    {
        [field: Header("Genel")]
        [field: SerializeField] public string DisplayName { get; private set; } = "Zombi";
        [field: SerializeField, Min(1f)] public float MaxHealth { get; private set; } = 60f;

        [field: Header("Hareket (birim / saniye)")]
        [field: SerializeField, Min(0f)] public float PatrolSpeed { get; private set; } = 1.2f;
        [field: SerializeField, Min(0f)] public float ChaseSpeed { get; private set; } = 2.6f;
        [field: Tooltip("Başlangıç noktası etrafında dolaşma yarıçapı.")]
        [field: SerializeField, Min(0f)] public float PatrolRadius { get; private set; } = 4f;
        [field: SerializeField, Min(0f)] public float PatrolWaitMin { get; private set; } = 1.5f;
        [field: SerializeField, Min(0f)] public float PatrolWaitMax { get; private set; } = 3.5f;

        [field: Header("Algılama")]
        [field: Tooltip("Oyuncuyu bu mesafeden (ve arada duvar yoksa) görür.")]
        [field: SerializeField, Min(0f)] public float DetectionRange { get; private set; } = 6f;
        [field: Tooltip("Takip ederken oyuncu bu mesafeden uzaklaşırsa gözden kaybeder.")]
        [field: SerializeField, Min(0f)] public float LoseSightRange { get; private set; } = 10f;
        [field: Tooltip("Oyuncuyu fark ettikten sonra takibe başlamadan önceki duraksama.")]
        [field: SerializeField, Min(0f)] public float DetectDelay { get; private set; } = 0.5f;
        [field: Tooltip("Gözden kaybettikten sonra son görülen yere kaç saniye bakar.")]
        [field: SerializeField, Min(0f)] public float MemoryDuration { get; private set; } = 3f;

        [field: Header("Saldırı")]
        [field: SerializeField, Min(0.1f)] public float AttackRange { get; private set; } = 0.9f;
        [field: SerializeField, Min(0f)] public float AttackDamage { get; private set; } = 10f;
        [field: SerializeField, Min(0.1f)] public float AttackCooldown { get; private set; } = 1.2f;
        [field: Tooltip("Saldırı animasyonu başladıktan kaç saniye sonra hasar verir.")]
        [field: SerializeField, Min(0f)] public float AttackWindup { get; private set; } = 0.35f;
        [field: SerializeField, Min(0f)] public float AttackKnockback { get; private set; } = 3f;

        [field: Header("Ödüller")]
        [field: SerializeField, Min(0)] public int XpReward { get; private set; } = 20;
        [field: SerializeField, Min(0)] public int GoldReward { get; private set; } = 5;
        [field: Tooltip("Oyuncunun verdiği her 1 hasar için kazanılan altın (0.05 = 20 hasarda 1 altın).")]
        [field: SerializeField, Min(0f)] public float GoldPerDamage { get; private set; } = 0.05f;

        [field: Header("Diğer")]
        [field: Tooltip("0 = normal itilir, 1 = hiç itilmez.")]
        [field: SerializeField, Range(0f, 1f)] public float KnockbackResistance { get; private set; }
        [field: Tooltip("Öldükten sonra cesedin sahnede kalma süresi.")]
        [field: SerializeField, Min(0f)] public float CorpseDuration { get; private set; } = 6f;
    }
}
