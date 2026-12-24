using System;
using LastHaven.AI;
using LastHaven.Core;
using LastHaven.Enemies;
using LastHaven.Interaction;
using LastHaven.InventorySystem;
using LastHaven.Player;
using LastHaven.Quests;
using LastHaven.UI;
using UnityEngine;

namespace LastHaven.Building
{
    /// <summary>Bir yapının E ile kullanılabilen özelliği (revirde tedavi, cephanelikte mermi üretimi...).</summary>
    public interface IBuildingAction
    {
        /// <summary>Düğme yazısı, ör. "Tedavi ol (1 İlaç)".</summary>
        string ActionLabel { get; }

        /// <summary>Şu an kullanılabilir mi; değilse nedeni (ör. "Canın zaten dolu").</summary>
        bool CanUse(PlayerInventory inventory, out string reason);

        /// <summary>Kullanır ve oyuncuya gösterilecek sonucu döner.</summary>
        string Use(PlayerInventory inventory);
    }

    /// <summary>
    /// İnşa noktası. Haritada yapının duracağı yere konur; başta yarı saydam "hayalet" görünür ve içinden geçilir.
    /// Oyuncu E'ye basınca İnşa paneli açılır: inşa et, yükselt, onar, kullan.
    /// Bedel önce kasaba deposundan, yetmezse çantadan ödenir (BuildSystem).
    /// İnşa edilince "built_[BuildingId]" görev sinyali, yükseltilince "upgraded_[BuildingId]" yayınlanır.
    /// Duvarlar inşa edilince/yıkılınca zombi yol haritası (PathfindingGrid) yenilenir.
    /// Phase 7: Seviye GameSession'da tutulur, harita değişince kaybolmaz. GEÇİCİ: Oyun kapanınca silinir (Phase 9 Save).
    /// Güncelleme paketi:
    /// - "Vertical" (dikey) seçeneği: yan tarafı kapatan çitler yandan görünen sprite'ı (BuildingLevel.spriteVertical)
    ///   ve dikey çarpışma kutusunu kullanır. Nesneyi Z'de 90 derece döndürdüysen kendiliğinden dikey olur ve dönüş sıfırlanır
    ///   (sprite yan yatmış görünmez). Hazır prefab: BuildSlot_WallSide.
    /// - Duvar inşa edilince içinde kalan zombi ya da oyuncu en yakın boş yere itilir (zombi duvara gömülmez).
    ///
    /// Açılma: "Unlock Quest" görevi "Unlock State" durumuna gelene kadar kurulmamış yer görünmez ve E'ye cevap vermez
    /// (binalar: Ateşi Yak bitince, çit ve kapı: Kemal Usta İlk Savunma Hattı'nı verince). Kurulmuş yapı hep görünür.
    ///
    /// Konum: Prefabs/Buildings/BuildSlot_* prefab'larının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    public class BuildSlot : MonoBehaviour, IInteractable
    {
        [SerializeField] private BuildingData building;
        [Tooltip("Sahne açıldığında hazır gelen seviye (0 = henüz inşa edilmemiş).")]
        [SerializeField, Min(0)] private int startLevel;

        [Header("Görsel")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [Tooltip("İnşa edilmemişken yapının görünürlüğü.")]
        [SerializeField, Range(0f, 1f)] private float ghostAlpha = 0.35f;
        [Tooltip("İnşa edilmemişken gösterilecek sprite. Boşsa 1. seviyenin sprite'ı kullanılır. Yan çitlerde komşusuyla üst üste binmeyen parça.")]
        [SerializeField] private Sprite ghostSprite;

        [Header("Açılma")]
        [Tooltip("Bu görev aşağıdaki duruma gelene kadar kurulmamış yapı gizli kalır. Boşsa baştan görünür.")]
        [SerializeField] private QuestData unlockQuest;
        [Tooltip("Görev EN AZ bu duruma gelince açılır. Active = görev başlayınca, Completed = bitince.")]
        [SerializeField] private QuestState unlockState = QuestState.Completed;

        [Header("Engel")]
        [Tooltip("İnşa edilince açılan katı çarpıştırıcılar (oyuncu ve zombi geçemez).")]
        [SerializeField] private Collider2D[] solidColliders = new Collider2D[0];
        [Tooltip("İnşa/yıkımdan sonra zombi yol haritasını yenile (duvarlar için açık).")]
        [SerializeField] private bool rebuildPathfinding = true;

        [Header("Yön (güncelleme paketi)")]
        [Tooltip("Yan duvar/çit: yandan görünen sprite ve dikey çarpışma kutusu. Z'de 90° döndürülmüş nesnede kendiliğinden açılır.")]
        [SerializeField] private bool vertical;
        [Tooltip("Dikey modda çarpışma kutusunun boyutu (genişlik, uzunluk).")]
        [SerializeField] private Vector2 verticalColliderSize = new Vector2(0.4f, 1f);

        public BuildingData Building => building;
        public bool IsVertical => vertical;
        public int Level { get; private set; }
        public bool IsBuilt => Level > 0;
        /// <summary>Yapı görünüyor ve kullanılabiliyor mu? Kurulmuş yapı her zaman açıktır.</summary>
        public bool IsUnlocked => IsBuilt || unlockQuest == null || quests == null || quests.GetState(unlockQuest) >= unlockState;
        public bool IsMaxLevel => building != null && Level >= building.MaxLevel;
        public BuildingLevel CurrentLevelData => building != null ? building.GetLevel(Level) : null;
        public BuildingLevel NextLevelData => building != null ? building.GetLevel(Level + 1) : null;

        /// <summary>Kasaba deposu ek kapasitesi gibi kayıtlarda kullanılan benzersiz ad.</summary>
        public string SlotKey => $"{gameObject.scene.name}/{name}/{Mathf.RoundToInt(transform.position.x * 10)}_{Mathf.RoundToInt(transform.position.y * 10)}";

        /// <summary>Seviye değişti: (bu yer, eski seviye, yeni seviye)</summary>
        public event Action<BuildSlot, int, int> LevelChanged;

        private QuestManager quests;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (building == null) Debug.LogWarning($"[BuildSlot] {name}: 'Building' alanı boş.", this);
            SetupOrientation();
        }

        // ---------------- Dikey çit (güncelleme paketi) ----------------

        private void SetupOrientation()
        {
            float z = transform.eulerAngles.z;
            bool rotatedSideways = Mathf.Abs(Mathf.DeltaAngle(z, 90f)) < 15f || Mathf.Abs(Mathf.DeltaAngle(z, 270f)) < 15f;
            if (rotatedSideways)
            {
                vertical = true;
                transform.rotation = Quaternion.identity; // Sprite yan yatmasın; dikeyliği kendimiz kuruyoruz.
            }
            if (!vertical) return;

            // Katı kutular: ince ve uzun, nesnenin ortasında (komşu çitle 1 birim aralıkla birleşir).
            foreach (Collider2D col in solidColliders)
            {
                if (col is BoxCollider2D box)
                {
                    box.size = verticalColliderSize;
                    box.offset = Vector2.zero;
                }
            }
            // Etkileşim alanı (E): dikey çitin boyunca.
            foreach (BoxCollider2D box in GetComponentsInChildren<BoxCollider2D>(true))
            {
                if (!box.isTrigger) continue;
                box.size = new Vector2(1f, 1.5f);
                box.offset = new Vector2(0f, 0.1f);
            }
            // Görsel: sprite'ın ayak noktası çitin alt ucuna gelsin.
            if (spriteRenderer != null && spriteRenderer.transform != transform)
            {
                spriteRenderer.transform.localPosition = new Vector3(0f, -verticalColliderSize.y * 0.5f, 0f);
            }
        }

        private Sprite GetLevelSprite(BuildingLevel level)
        {
            if (level == null) return null;
            if (vertical && level.spriteVertical != null) return level.spriteVertical;
            return level.sprite;
        }

        /// <summary>Yeni inşa edilen katı kutunun içinde kalan zombi ve oyuncuyu dışarı iter.</summary>
        private void PushOutOverlapping()
        {
            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            filter.NoFilter();
            filter.useTriggers = false;
            Collider2D[] results = new Collider2D[8];
            PathfindingGrid grid = PathfindingGrid.Instance;
            foreach (Collider2D col in solidColliders)
            {
                if (col == null || !col.enabled) continue;
                int count = col.Overlap(filter, results);
                for (int i = 0; i < count; i++)
                {
                    Collider2D other = results[i];
                    if (other == null || other.transform.IsChildOf(transform)) continue;
                    ZombieController zombie = other.GetComponentInParent<ZombieController>();
                    if (zombie != null)
                    {
                        zombie.Unstick();
                        continue;
                    }
                    Rigidbody2D body = other.attachedRigidbody;
                    if (body != null && body.CompareTag("Player") && grid != null && grid.IsReady &&
                        grid.TryGetFreePointNear(body.position, 3, out Vector2 free))
                    {
                        body.position = free;
                        body.transform.position = free;
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (quests != null) quests.QuestsChanged -= RefreshVisibility;
        }

        /// <summary>Henüz açılmamış inşa noktasını gizler. Görev değişince ve seviye değişince çağrılır.</summary>
        private void RefreshVisibility()
        {
            if (spriteRenderer != null) spriteRenderer.enabled = IsUnlocked;
        }

        private void Start()
        {
            quests = QuestManager.Instance;
            if (quests != null) quests.QuestsChanged += RefreshVisibility;

            // Phase 7: Başka haritadan dönünce yapı, bırakıldığı seviyede olsun (GameSession).
            int saved = GameSession.Instance != null ? GameSession.Instance.GetInt(SessionKey, startLevel) : startLevel;
            int level = building != null ? Mathf.Clamp(saved, 0, building.MaxLevel) : 0;
            ApplyLevel(0, level, false);
        }

        // ---------------- İnşa / yükseltme ----------------

        /// <summary>Bir sonraki seviyeye çıkılabilir mi; değilse nedeni.</summary>
        public bool CanUpgrade(PlayerInventory inventory, out string reason)
        {
            reason = "";
            BuildingLevel next = NextLevelData;
            if (next == null)
            {
                reason = "En yüksek seviyede";
                return false;
            }
            int playerLevel = BuildSystem.PlayerLevel(inventory);
            if (playerLevel < next.requiredPlayerLevel)
            {
                reason = $"Oyuncu seviyesi {next.requiredPlayerLevel} gerekli (şu an {playerLevel})";
                return false;
            }
            string missing = BuildSystem.Missing(next.cost, inventory);
            if (missing.Length > 0)
            {
                reason = $"Eksik: {missing}";
                return false;
            }
            return true;
        }

        /// <summary>Bedeli öder ve bir seviye yükseltir. Sonuç yazısını döner.</summary>
        public string TryUpgrade(PlayerInventory inventory)
        {
            if (!CanUpgrade(inventory, out string reason)) return reason;
            BuildingLevel next = NextLevelData;
            if (!BuildSystem.Pay(next.cost, inventory)) return "Malzeme yetmedi.";

            int oldLevel = Level;
            ApplyLevel(oldLevel, oldLevel + 1, true);
            GameEvents.RaiseQuestSignal(oldLevel == 0 ? $"built_{building.BuildingId}" : $"upgraded_{building.BuildingId}");
            return oldLevel == 0
                ? $"{building.DisplayName} inşa edildi!"
                : $"{building.DisplayName} yükseltildi: {next.levelName}";
        }

        /// <summary>Seviyeyi doğrudan ayarlar (yıkılma, kayıttan yükleme). Bedel ödenmez, sinyal yayınlanmaz.</summary>
        public void SetLevel(int level)
        {
            if (building == null) return;
            level = Mathf.Clamp(level, 0, building.MaxLevel);
            if (level == Level) return;
            ApplyLevel(Level, level, true);
        }

        private string SessionKey => "build:" + SlotKey;

        private void ApplyLevel(int oldLevel, int newLevel, bool announce)
        {
            Level = newLevel;
            if (announce && GameSession.Instance != null) GameSession.Instance.SetInt(SessionKey, newLevel);

            if (spriteRenderer != null && building != null)
            {
                BuildingLevel shown = building.GetLevel(Mathf.Max(1, newLevel));
                Sprite sprite = newLevel <= 0 && ghostSprite != null ? ghostSprite : GetLevelSprite(shown);
                if (sprite != null) spriteRenderer.sprite = sprite;
                Color color = spriteRenderer.color;
                color.a = newLevel > 0 ? 1f : ghostAlpha;
                spriteRenderer.color = color;
            }

            RefreshVisibility();

            bool solid = newLevel > 0;
            bool solidChanged = false;
            foreach (Collider2D col in solidColliders)
            {
                if (col == null || col.enabled == solid) continue;
                col.enabled = solid;
                solidChanged = true;
            }
            if (solidChanged && rebuildPathfinding && PathfindingGrid.Instance != null) PathfindingGrid.Instance.Rebuild();
            if (solidChanged && solid) PushOutOverlapping();

            LevelChanged?.Invoke(this, oldLevel, newLevel);
            if (announce && building != null) GameEvents.RaiseBuildingChanged(building, newLevel);
        }

        // ---------------- IInteractable ----------------

        public string GetPrompt()
        {
            if (building == null) return "İnşa noktası";
            if (!IsBuilt) return $"İnşa et: {building.DisplayName}";
            BuildingLevel current = CurrentLevelData;
            return $"{building.DisplayName} ({current?.levelName ?? $"Seviye {Level}"})";
        }

        public bool CanInteract(PlayerInteractor interactor) => building != null && IsUnlocked;

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null) return;
            if (BuildPanelUI.Instance != null)
            {
                BuildPanelUI.Instance.Open(this, interactor);
                return;
            }

            // Panel yoksa (Create Settlement UI çalıştırılmamış): E doğrudan inşa eder / yükseltir.
            string result = TryUpgrade(interactor.Inventory);
            if (interactor.Inventory != null) interactor.Inventory.Notify(result);
            interactor.RefreshFocus();
        }
    }
}
