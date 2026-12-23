using System;
using System.Collections;
using System.Collections.Generic;
using LastHaven.Characters;
using LastHaven.Audio;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Effects;
using LastHaven.InventorySystem;
using LastHaven.Player;
using LastHaven.Progression;
using UnityEngine;

namespace LastHaven.Weapons
{
    /// <summary>
    /// Oyuncunun silahlarını yönetir: fareyle nişan, sol tık saldırı, R şarjör, Q silah değiştirme.
    /// - Yakın dövüş: vuruş anında önündeki dairesel alana hasar verir. Aynı vuruşta bir düşmana tek hasar.
    /// - Ateşli silah: Projectile prefab'ı fırlatır, şarjör ve yedek mühimmat kullanır.
    /// Silah verileri WeaponData dosyalarından gelir; yeni silah için bu script değişmez.
    ///
    /// Phase 4 değişikliği:
    /// - Yedek mermi artık envanterden gelir (WeaponData.AmmoItem). Geçici "Reserve Ammo" alanı kaldırıldı.
    /// - Silah listesi = Starting Weapons (hep yanında) + envanterdeki silah eşyaları.
    ///   Silah eşyası bırakılınca listeden çıkar, yerden alınınca girer.
    ///
    /// Güncelleme paketi:
    /// - Silahlar seviyeyle açılır (WeaponData.RequiredLevel). Kilitli silah çantada durur ama Q ile seçilemez;
    ///   seviye atlayınca kendiliğinden listeye girer.
    ///
    /// Konum: Player prefab'ının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public class WeaponController : MonoBehaviour
    {
        [Tooltip("Oyuncunun her zaman taşıdığı (bırakılamayan) silahlar. Envanterdeki silah eşyaları bunlara eklenir. Q ile sırayla değişir.")]
        [SerializeField] private List<WeaponData> startingWeapons = new List<WeaponData>();

        [Tooltip("Saldırının çıktığı nokta (Player altındaki AttackOrigin). Boşsa karakterin göğsü kullanılır.")]
        [SerializeField] private Transform attackOrigin;

        [Tooltip("Yakın dövüşün vurabileceği katmanlar (Enemy).")]
        [SerializeField] private LayerMask meleeHitMask;

        [SerializeField] private bool drawGizmos = true;

        private readonly List<WeaponData> weapons = new List<WeaponData>();
        private readonly Dictionary<WeaponData, int> magazineAmmo = new Dictionary<WeaponData, int>();
        private readonly List<Collider2D> hitBuffer = new List<Collider2D>();
        private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();

        private readonly List<WeaponData> desiredWeapons = new List<WeaponData>();
        private readonly HashSet<WeaponData> missingAmmoWarned = new HashSet<WeaponData>();

        private PlayerController controller;
        private PlayerInventory inventory;
        private PlayerStats stats;
        private PlayerProgression progression;
        private CharacterAnimator characterAnimator;
        private InputReader input;
        private Camera worldCamera;
        private ContactFilter2D meleeFilter;
        private int currentIndex;
        private float nextAttackTime;
        private Coroutine reloadRoutine;

        public WeaponData CurrentWeapon => weapons.Count > 0 ? weapons[currentIndex] : null;
        public int CurrentMagazine => CurrentWeapon != null && magazineAmmo.TryGetValue(CurrentWeapon, out int ammo) ? ammo : 0;
        /// <summary>Elindeki ateşli silahın envanterdeki yedek mermisi.</summary>
        public int ReserveAmmo => GetReserveAmmo(CurrentWeapon);
        public IReadOnlyList<WeaponData> Weapons => weapons;
        public bool IsReloading { get; private set; }
        public Vector2 AimDirection { get; private set; } = Vector2.down;

        public event Action<WeaponData> WeaponChanged;
        public event Action AmmoChanged;
        public event Action<WeaponData> Attacked;

        public Vector2 OriginPosition =>
            attackOrigin != null ? (Vector2)attackOrigin.position : (Vector2)transform.position + new Vector2(0f, 0.5f);

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            stats = GetComponent<PlayerStats>();
            progression = GetComponent<PlayerProgression>();
            characterAnimator = GetComponent<CharacterAnimator>();
            inventory = GetComponent<PlayerInventory>();

            foreach (WeaponData weapon in startingWeapons)
            {
                AddWeapon(weapon, false);
            }

            // useTriggers = true: zombilerin gövdesini kaplayan trigger "Hurtbox" collider'ına da vurabilsin.
            meleeFilter = new ContactFilter2D { useTriggers = true };
            meleeFilter.SetLayerMask(meleeHitMask);
        }

        private void Start()
        {
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null)
            {
                input.AttackPressed += OnAttackPressed;
                input.ReloadPressed += Reload;
                input.SwitchWeaponPressed += SwitchToNextWeapon;
            }
            worldCamera = Camera.main;

            if (inventory != null)
            {
                inventory.Inventory.Changed += OnInventoryChanged;
            }
            else
            {
                Debug.LogWarning("[WeaponController] Player'da PlayerInventory yok; ateşli silahların yedek mermisi olmayacak.", this);
            }
            if (progression != null) progression.LevelChanged += OnLevelChanged;
            SyncWeaponsWithInventory();

            WeaponChanged?.Invoke(CurrentWeapon);
            AmmoChanged?.Invoke();
        }

        private void OnDestroy()
        {
            if (input != null)
            {
                input.AttackPressed -= OnAttackPressed;
                input.ReloadPressed -= Reload;
                input.SwitchWeaponPressed -= SwitchToNextWeapon;
            }
            if (inventory != null) inventory.Inventory.Changed -= OnInventoryChanged;
            if (progression != null) progression.LevelChanged -= OnLevelChanged;
        }

        private void OnDisable()
        {
            CancelReload();
        }

        private void Update()
        {
            if (input == null) return;
            if (worldCamera == null) worldCamera = Camera.main;

            UpdateAim();

            WeaponData weapon = CurrentWeapon;
            if (weapon != null && weapon.Automatic && input.AttackHeld && input.GameplayEnabled)
            {
                TryAttack();
            }
        }

        /// <summary>
        /// Fareyle: imlece doğru. Gamepad'le: sağ çubuğun yönü; çubuk bırakılınca yürüdüğün yön, durunca son yön.
        /// </summary>
        private void UpdateAim()
        {
            if (!input.UsingGamepad)
            {
                Vector2 toPointer = input.GetPointerWorldPosition(worldCamera) - OriginPosition;
                if (toPointer.sqrMagnitude > 0.01f) AimDirection = toPointer.normalized;
                return;
            }

            if (input.AimStick.sqrMagnitude > 0.09f)
            {
                AimDirection = input.AimStick.normalized;
                controller.FaceDirection(AimDirection, 0.1f); // Karakter nişan aldığı yöne baksın.
            }
            else if (input.Move.sqrMagnitude > 0.01f)
            {
                AimDirection = input.Move.normalized;
            }
        }

        // ---------------- Silah listesi ----------------

        /// <summary>
        /// Silah listesine silah ekler. Normalde silahlar envanterden gelir (silah eşyası);
        /// bu metot Starting Weapons ve özel durumlar (ör. görev ödülü, Phase 5) içindir.
        /// </summary>
        public void AddWeapon(WeaponData weapon, bool equip = true)
        {
            if (weapon == null || weapons.Contains(weapon)) return;
            if (progression != null && !IsUnlocked(weapon)) return; // Güncelleme paketi: seviyesi yetmiyor.
            weapons.Add(weapon);
            if (weapon.IsRanged && !magazineAmmo.ContainsKey(weapon)) magazineAmmo[weapon] = weapon.MagazineSize;

            if (equip)
            {
                CancelReload();
                currentIndex = weapons.Count - 1;
                WeaponChanged?.Invoke(CurrentWeapon);
                AmmoChanged?.Invoke();
            }
        }

        public void SwitchToNextWeapon()
        {
            if (!isActiveAndEnabled || weapons.Count < 2) return;
            CancelReload();
            currentIndex = (currentIndex + 1) % weapons.Count;
            WeaponChanged?.Invoke(CurrentWeapon);
            AmmoChanged?.Invoke();
        }

        // ---------------- Seviye kilidi (güncelleme paketi) ----------------

        public int PlayerLevel => progression != null ? progression.Level : 1;

        /// <summary>Oyuncunun seviyesi bu silah için yetiyor mu?</summary>
        public bool IsUnlocked(WeaponData weapon) => weapon != null && PlayerLevel >= weapon.RequiredLevel;

        private void OnLevelChanged(int level)
        {
            SyncWeaponsWithInventory();
            AmmoChanged?.Invoke();
        }

        /// <summary>Listede olan bir silahı eline alır (envanterde "Kullan").</summary>
        public void Equip(WeaponData weapon)
        {
            int index = weapons.IndexOf(weapon);
            if (index < 0 || index == currentIndex) return;
            CancelReload();
            currentIndex = index;
            WeaponChanged?.Invoke(CurrentWeapon);
            AmmoChanged?.Invoke();
        }

        /// <summary>Şarjörlerdeki mermilerin kopyası (sahne geçişinde GameSession saklar). Phase 7'de eklendi.</summary>
        public Dictionary<WeaponData, int> GetMagazineSnapshot() => new Dictionary<WeaponData, int>(magazineAmmo);

        /// <summary>Şarjörleri geri yükler ve silah listesini envanterle eşitler. Phase 7'de eklendi.</summary>
        public void RestoreMagazines(Dictionary<WeaponData, int> snapshot)
        {
            SyncWeaponsWithInventory();
            if (snapshot != null)
            {
                foreach (KeyValuePair<WeaponData, int> pair in snapshot)
                {
                    if (pair.Key != null) magazineAmmo[pair.Key] = Mathf.Clamp(pair.Value, 0, pair.Key.MagazineSize);
                }
            }
            AmmoChanged?.Invoke();
        }

        // ---------------- Envanter bağlantısı ----------------

        private void OnInventoryChanged()
        {
            SyncWeaponsWithInventory();
            AmmoChanged?.Invoke(); // Mermi alındı/harcandı olabilir.
        }

        /// <summary>Silah listesini "Starting Weapons + envanterdeki silah eşyaları" olacak şekilde günceller.</summary>
        private void SyncWeaponsWithInventory()
        {
            desiredWeapons.Clear();
            foreach (WeaponData weapon in startingWeapons)
            {
                if (IsUnlocked(weapon) && !desiredWeapons.Contains(weapon)) desiredWeapons.Add(weapon);
            }
            if (inventory != null)
            {
                foreach (WeaponData weapon in inventory.GetCarriedWeapons())
                {
                    if (IsUnlocked(weapon) && !desiredWeapons.Contains(weapon)) desiredWeapons.Add(weapon);
                }
            }

            bool same = desiredWeapons.Count == weapons.Count;
            for (int i = 0; same && i < weapons.Count; i++) same = weapons[i] == desiredWeapons[i];
            if (same) return;

            WeaponData previous = CurrentWeapon;
            weapons.Clear();
            foreach (WeaponData weapon in desiredWeapons)
            {
                weapons.Add(weapon);
                if (weapon.IsRanged && !magazineAmmo.ContainsKey(weapon)) magazineAmmo[weapon] = weapon.MagazineSize;
            }

            int index = previous != null ? weapons.IndexOf(previous) : -1;
            currentIndex = index >= 0 ? index : 0;
            if (CurrentWeapon != previous)
            {
                CancelReload();
                WeaponChanged?.Invoke(CurrentWeapon);
            }
        }

        private int GetReserveAmmo(WeaponData weapon)
        {
            if (weapon == null || !weapon.IsRanged || inventory == null) return 0;
            if (weapon.AmmoItem == null)
            {
                if (missingAmmoWarned.Add(weapon))
                {
                    Debug.LogWarning($"[WeaponController] '{weapon.DisplayName}' için Ammo Item atanmamış; yedek mermi yok sayılıyor.", weapon);
                }
                return 0;
            }
            return inventory.CountItem(weapon.AmmoItem);
        }

        // ---------------- Saldırı ----------------

        private void OnAttackPressed()
        {
            if (!isActiveAndEnabled) return;
            TryAttack();
        }

        private void TryAttack()
        {
            WeaponData weapon = CurrentWeapon;
            if (weapon == null || IsReloading || Time.time < nextAttackTime) return;

            if (weapon.IsRanged && CurrentMagazine <= 0)
            {
                PlaySound(weapon.EmptySound);
                nextAttackTime = Time.time + 0.25f;
                Reload();
                return;
            }

            nextAttackTime = Time.time + weapon.AttackCooldown;
            Vector2 aim = AimDirection;
            controller.FaceDirection(aim, 0.35f);
            if (characterAnimator != null) characterAnimator.PlayAttack();
            PlaySound(weapon.AttackSound);
            if (weapon.IsRanged) EffectsManager.Shake(weapon.Damage >= 50f ? 0.09f : 0.05f, 0.1f); // Phase 10: ateş edince hafif sarsıntı
            Attacked?.Invoke(weapon);

            if (weapon.IsRanged)
            {
                Fire(weapon, aim);
            }
            else
            {
                StartCoroutine(MeleeSwing(weapon, aim));
            }
        }

        private float DamageMultiplier => stats != null ? stats.AttackDamageMultiplier : 1f;

        private IEnumerator MeleeSwing(WeaponData weapon, Vector2 aim)
        {
            if (weapon.MeleeWindup > 0f) yield return new WaitForSeconds(weapon.MeleeWindup);

            float radius = weapon.MeleeRange * 0.5f;
            Vector2 center = OriginPosition + aim * radius;
            hitThisSwing.Clear();
            Physics2D.OverlapCircle(center, radius, meleeFilter, hitBuffer);

            foreach (Collider2D col in hitBuffer)
            {
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead || target.Team == Team.Player) continue;
                if (!hitThisSwing.Add(target)) continue; // Bu vuruşta zaten hasar aldı.

                Vector2 knock = aim * weapon.KnockbackForce;
                target.TakeDamage(new DamageInfo(weapon.Damage * DamageMultiplier, Team.Player, gameObject,
                                                 col.ClosestPoint(center), knock));
            }
        }

        private void Fire(WeaponData weapon, Vector2 aim)
        {
            if (weapon.ProjectilePrefab == null)
            {
                Debug.LogError($"[WeaponController] '{weapon.DisplayName}' için Projectile Prefab atanmamış.", weapon);
                return;
            }

            magazineAmmo[weapon] = CurrentMagazine - 1;
            AmmoChanged?.Invoke();

            float spread = UnityEngine.Random.Range(-weapon.SpreadAngle, weapon.SpreadAngle);
            Vector2 direction = Quaternion.Euler(0f, 0f, spread) * aim;
            Vector2 spawnPoint = OriginPosition + direction * 0.4f;

            Projectile projectile = Instantiate(weapon.ProjectilePrefab, spawnPoint, Quaternion.identity);
            projectile.Launch(direction, weapon.ProjectileSpeed, weapon.Damage * DamageMultiplier,
                              weapon.KnockbackForce, Team.Player, gameObject, weapon.Range);
        }

        // ---------------- Şarjör ----------------

        public void Reload()
        {
            WeaponData weapon = CurrentWeapon;
            if (!isActiveAndEnabled || weapon == null || !weapon.IsRanged || IsReloading) return;
            if (CurrentMagazine >= weapon.MagazineSize || GetReserveAmmo(weapon) <= 0) return;

            reloadRoutine = StartCoroutine(ReloadRoutine(weapon));
        }

        private IEnumerator ReloadRoutine(WeaponData weapon)
        {
            IsReloading = true;
            AmmoChanged?.Invoke();
            PlaySound(weapon.ReloadSound);

            yield return new WaitForSeconds(weapon.ReloadTime);

            int needed = weapon.MagazineSize - magazineAmmo[weapon];
            int taken = 0;
            if (needed > 0 && inventory != null && weapon.AmmoItem != null)
            {
                taken = inventory.Consume(weapon.AmmoItem, needed); // Envanterden mermi düşer.
            }
            magazineAmmo[weapon] += taken;

            IsReloading = false;
            reloadRoutine = null;
            AmmoChanged?.Invoke();
        }

        private void CancelReload()
        {
            if (reloadRoutine != null) StopCoroutine(reloadRoutine);
            reloadRoutine = null;
            if (IsReloading)
            {
                IsReloading = false;
                AmmoChanged?.Invoke();
            }
        }

        private void PlaySound(AudioClip clip)
        {
            // Phase 10: Merkezi AudioManager (Efektler ses ayarına uyar).
            AudioManager.PlaySfxAt(clip, transform.position);
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;
            WeaponData weapon = weapons.Count > 0 ? CurrentWeapon : (startingWeapons.Count > 0 ? startingWeapons[0] : null);
            if (weapon == null || weapon.IsRanged) return;

            float radius = weapon.MeleeRange * 0.5f;
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(OriginPosition + AimDirection * radius, radius);
        }
    }
}
