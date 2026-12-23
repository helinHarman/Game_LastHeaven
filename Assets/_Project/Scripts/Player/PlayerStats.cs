using System;
using System.Collections;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Weapons;
using UnityEngine;

namespace LastHaven.Player
{
    /// <summary>
    /// Oyuncunun açlık ve stamina değerleri, ayrıca saldırı gücü ve hız çarpanları.
    /// Can değeri aynı nesnedeki Health component'indedir.
    /// - Açlık zamanla azalır; sıfırda oyuncu saniyede biraz can kaybeder.
    /// - Koşmak stamina harcar; bitince toparlanana kadar koşulamaz.
    /// - Oyuncu ölünce kontrolleri kapatır ve Game Over durumuna geçer.
    /// Phase 4: RestoreStamina eklendi (su içmek).
    ///
    /// Konum: Player prefab'ının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerController))]
    public class PlayerStats : MonoBehaviour
    {
        [Header("Açlık")]
        [SerializeField, Min(1f)] private float maxHunger = 100f;
        [Tooltip("Dakikada azalan açlık. 2 = 50 dakikada tamamen acıkır.")]
        [SerializeField, Min(0f)] private float hungerDecayPerMinute = 2f;
        [Tooltip("Açlık 0 iken saniyede kaybedilen can.")]
        [SerializeField, Min(0f)] private float starvingDamagePerSecond = 1f;

        [Header("Stamina")]
        [SerializeField, Min(1f)] private float maxStamina = 100f;
        [SerializeField, Min(0f)] private float sprintCostPerSecond = 20f;
        [SerializeField, Min(0f)] private float regenPerSecond = 15f;
        [Tooltip("Koşmayı bıraktıktan kaç saniye sonra dolmaya başlar.")]
        [SerializeField, Min(0f)] private float regenDelay = 0.8f;
        [Tooltip("Stamina tamamen biterse tekrar koşmak için en az bu kadar dolmalı.")]
        [SerializeField, Min(0f)] private float exhaustedRecoverAmount = 25f;

        [Header("Çarpanlar (Phase 8: PlayerUpgrades ayarlar)")]
        [SerializeField, Min(0f)] private float attackDamageMultiplier = 1f;
        [SerializeField, Min(0f)] private float moveSpeedMultiplier = 1f;

        [Header("Ölüm")]
        [SerializeField, Min(0f)] private float gameOverDelay = 2f;

        private Health health;
        private PlayerController controller;
        private float lastStaminaUseTime;
        private bool exhausted;
        private float starvingTimer;

        public float Hunger { get; private set; }
        public float MaxHunger => maxHunger;
        public float Stamina { get; private set; }
        public float MaxStamina => maxStamina;
        public bool CanSprint => !exhausted && Stamina > 0f;
        public float AttackDamageMultiplier { get => attackDamageMultiplier; set => attackDamageMultiplier = Mathf.Max(0f, value); }
        public float MoveSpeedMultiplier { get => moveSpeedMultiplier; set => moveSpeedMultiplier = Mathf.Max(0f, value); }

        /// <summary>(şimdiki, maksimum)</summary>
        public event Action<float, float> HungerChanged;
        /// <summary>(şimdiki, maksimum)</summary>
        public event Action<float, float> StaminaChanged;

        private void Awake()
        {
            health = GetComponent<Health>();
            controller = GetComponent<PlayerController>();
            Hunger = maxHunger;
            Stamina = maxStamina;
        }

        private void OnEnable()
        {
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
        }

        private void Start()
        {
            HungerChanged?.Invoke(Hunger, maxHunger);
            StaminaChanged?.Invoke(Stamina, maxStamina);
        }

        private void Update()
        {
            if (health.IsDead) return;
            float dt = Time.deltaTime;
            UpdateHunger(dt);
            UpdateStamina(dt);
        }

        private void UpdateHunger(float dt)
        {
            float before = Hunger;
            Hunger = Mathf.Max(0f, Hunger - hungerDecayPerMinute / 60f * dt);
            if (!Mathf.Approximately(before, Hunger)) HungerChanged?.Invoke(Hunger, maxHunger);

            if (Hunger <= 0f && starvingDamagePerSecond > 0f)
            {
                starvingTimer += dt;
                if (starvingTimer >= 1f)
                {
                    starvingTimer -= 1f;
                    health.TakeDamage(DamageInfo.Simple(starvingDamagePerSecond));
                }
            }
            else
            {
                starvingTimer = 0f;
            }
        }

        private void UpdateStamina(float dt)
        {
            float before = Stamina;

            if (controller.IsRunning)
            {
                Stamina = Mathf.Max(0f, Stamina - sprintCostPerSecond * dt);
                lastStaminaUseTime = Time.time;
                if (Stamina <= 0f) exhausted = true;
            }
            else if (Time.time - lastStaminaUseTime >= regenDelay)
            {
                Stamina = Mathf.Min(maxStamina, Stamina + regenPerSecond * dt);
                if (exhausted && Stamina >= exhaustedRecoverAmount) exhausted = false;
            }

            if (!Mathf.Approximately(before, Stamina)) StaminaChanged?.Invoke(Stamina, maxStamina);
        }

        /// <summary>Yiyecek tüketince çağrılır (PlayerInventory).</summary>
        public void Eat(float amount)
        {
            if (amount <= 0f) return;
            Hunger = Mathf.Min(maxHunger, Hunger + amount);
            HungerChanged?.Invoke(Hunger, maxHunger);
        }

        /// <summary>Su gibi eşyalar staminayı doldurur (PlayerInventory). Phase 4'te eklendi.</summary>
        public void RestoreStamina(float amount)
        {
            if (amount <= 0f) return;
            Stamina = Mathf.Min(maxStamina, Stamina + amount);
            if (exhausted && Stamina >= exhaustedRecoverAmount) exhausted = false;
            StaminaChanged?.Invoke(Stamina, maxStamina);
        }

        /// <summary>Açlık ve staminayı doğrudan ayarlar (sahne geçişinde GameSession geri yükler). Phase 7'de eklendi.</summary>
        /// <summary>Geliştirmeler (Phase 8) azami staminayı değiştirir. Mevcut stamina oranı korunur.</summary>
        public void SetMaxStamina(float value)
        {
            value = Mathf.Max(1f, value);
            float ratio = maxStamina > 0f ? Stamina / maxStamina : 1f;
            maxStamina = value;
            Stamina = Mathf.Clamp(ratio * maxStamina, 0f, maxStamina);
            StaminaChanged?.Invoke(Stamina, maxStamina);
        }

        public void RestoreState(float hunger, float stamina)
        {
            Hunger = Mathf.Clamp(hunger, 0f, maxHunger);
            Stamina = Mathf.Clamp(stamina, 0f, maxStamina);
            exhausted = false;
            HungerChanged?.Invoke(Hunger, maxHunger);
            StaminaChanged?.Invoke(Stamina, maxStamina);
        }

        private void OnDied(DamageInfo info)
        {
            WeaponController weapons = GetComponent<WeaponController>();
            if (weapons != null) weapons.enabled = false;

            GameEvents.RaisePlayerDied();
            Debug.Log("[PlayerStats] Oyuncu öldü.");
            StartCoroutine(GameOverAfterDelay());
        }

        private IEnumerator GameOverAfterDelay()
        {
            yield return new WaitForSeconds(gameOverDelay);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetState(GameState.GameOver);
            }
            Debug.Log("[PlayerStats] GAME OVER. (Ekranı EndScreenUI gösterir.)");
        }
    }
}
