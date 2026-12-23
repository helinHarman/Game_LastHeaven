using System.Collections;
using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Audio;
using LastHaven.Core;
using LastHaven.Effects;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.SaveSystem;
using LastHaven.Settlement;
using LastHaven.UI;
using LastHaven.Weapons;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace LastHaven.World
{
    /// <summary>
    /// Güncelleme paketi: ormanda ağaç kesip odun kazanma.
    /// - Engel Tilemap'indeki ağaç karolarına ("tree" adlı karolar) YAKIN DÖVÜŞ silahıyla vurulur.
    ///   Balta 2 vuruşta, diğer yakın dövüş silahları 4 vuruşta, yumruk 6 vuruşta keser.
    /// - Ağaç devrilince çantaya 2-4 odun girer (baltayla daha fazla) ve "Odun topla" görevlerine sayılır.
    /// - Haritanın kenarındaki ağaçlar (sınır duvarı) kesilmez.
    /// - Kesilen ağaç GameSession'da tutulur ("tree:Sahne@x,y" = kesildiği gün); kayıtla saklanır ve
    ///   Regrow Days gün sonra yeniden büyür.
    ///
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap). Sahnedeki Player'ı ve engel Tilemap'ini kendisi bulur.
    /// </summary>
    [DisallowMultipleComponent]
    public class TreeChopping : MonoBehaviour
    {
        public const string KeyPrefix = "tree:";
        public const string HintFlag = "hint_tree_chopping";

        [SerializeField, Min(1)] private int hitsWithAxe = 2;
        [SerializeField, Min(1)] private int hitsWithMelee = 4;
        [SerializeField, Min(1)] private int hitsWithFists = 6;
        [SerializeField, Min(1)] private int woodMin = 2;
        [SerializeField, Min(1)] private int woodMax = 4;
        [Tooltip("Kesilen ağaç kaç gün sonra yeniden büyür.")]
        [SerializeField, Min(1)] private int regrowDays = 3;
        [Tooltip("Haritanın kenarından bu kadar karo içerideki ağaçlar kesilmez (sınır).")]
        [SerializeField, Min(0)] private int borderMargin = 2;
        [SerializeField] private Color chipColor = new Color(0.55f, 0.38f, 0.2f, 1f);

        private readonly Dictionary<Vector3Int, int> hits = new Dictionary<Vector3Int, int>();
        private WeaponController weapons;
        private PlayerInventory inventory;
        private Tilemap obstacles;
        private Tilemap ground;
        private BoundsInt groundBounds;
        private float nextBindTime;
        private bool sceneHasTrees;

        /// <summary>Bir ağaç kesildi (mini harita yenilensin diye).</summary>
        public static event System.Action TreesChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            TreesChanged = null;
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Unbind();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Unbind();
            obstacles = null;
            ground = null;
            hits.Clear();
            nextBindTime = 0f;
        }

        private void Update()
        {
            if (weapons == null && Time.unscaledTime >= nextBindTime) Bind();
        }

        private void Bind()
        {
            nextBindTime = Time.unscaledTime + 1f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;
            weapons = player.GetComponent<WeaponController>();
            inventory = player.GetComponent<PlayerInventory>();
            if (weapons == null) return;
            weapons.Attacked += OnAttacked;

            FindTilemaps();
            RemoveChoppedTrees();
            if (sceneHasTrees) StartCoroutine(ShowHintOnce());
        }

        private void Unbind()
        {
            if (weapons != null) weapons.Attacked -= OnAttacked;
            weapons = null;
            inventory = null;
        }

        private void FindTilemaps()
        {
            sceneHasTrees = false;
            Scene active = SceneManager.GetActiveScene();
            foreach (Tilemap map in FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (map.gameObject.scene != active) continue;
                if (obstacles == null && map.GetComponent<TilemapCollider2D>() != null) obstacles = map;
                else if (ground == null && map.name.ToLowerInvariant().Contains("ground")) ground = map;
            }
            if (ground != null)
            {
                ground.CompressBounds();
                groundBounds = ground.cellBounds;
            }
            if (obstacles == null) return;

            foreach (Vector3Int cell in obstacles.cellBounds.allPositionsWithin)
            {
                if (IsChoppable(cell))
                {
                    sceneHasTrees = true;
                    break;
                }
            }
        }

        private static bool IsTreeTile(TileBase tile) => tile != null && tile.name.ToLowerInvariant().Contains("tree");

        private bool IsChoppable(Vector3Int cell)
        {
            if (obstacles == null || !IsTreeTile(obstacles.GetTile(cell))) return false;
            if (ground == null) return true;
            return cell.x >= groundBounds.xMin + borderMargin && cell.x < groundBounds.xMax - borderMargin &&
                   cell.y >= groundBounds.yMin + borderMargin && cell.y < groundBounds.yMax - borderMargin;
        }

        // ---------------- Kesme ----------------

        private void OnAttacked(WeaponData weapon)
        {
            if (weapon == null || weapon.IsRanged || obstacles == null || !sceneHasTrees) return;
            StartCoroutine(ResolveSwing(weapon, weapons.AimDirection));
        }

        private IEnumerator ResolveSwing(WeaponData weapon, Vector2 aim)
        {
            if (weapon.MeleeWindup > 0f) yield return new WaitForSeconds(weapon.MeleeWindup);
            if (weapons == null || obstacles == null) yield break;

            Vector2 origin = (Vector2)weapons.transform.position + new Vector2(0f, 0.45f);
            float reach = Mathf.Max(0.8f, weapon.MeleeRange);
            Vector3Int? target = null;
            foreach (float t in new[] { 0.55f, 0.85f, 0.3f })
            {
                Vector3Int cell = obstacles.WorldToCell(origin + aim * reach * t);
                if (IsChoppable(cell))
                {
                    target = cell;
                    break;
                }
            }
            if (target == null) yield break;

            Vector3Int c = target.Value;
            int needed = HitsNeeded(weapon);
            hits.TryGetValue(c, out int count);
            count++;
            Vector3 center = obstacles.GetCellCenterWorld(c);
            EffectsManager.Burst(center + new Vector3(0f, 0.2f, 0f), chipColor, 7, 2.2f);
            EffectsManager.Shake(0.04f, 0.08f);
            PlayHitSound(center);

            if (count < needed)
            {
                hits[c] = count;
                EffectsManager.FloatingText(center + new Vector3(0f, 0.7f, 0f), $"{count}/{needed}", new Color(0.9f, 0.8f, 0.6f));
                yield break;
            }

            hits.Remove(c);
            FellTree(c, center, weapon);
        }

        private int HitsNeeded(WeaponData weapon)
        {
            string id = weapon.WeaponId != null ? weapon.WeaponId.ToLowerInvariant() : "";
            if (id.Contains("axe")) return hitsWithAxe;
            if (id.Contains("fist")) return hitsWithFists;
            return hitsWithMelee;
        }

        private void FellTree(Vector3Int cell, Vector3 center, WeaponData weapon)
        {
            obstacles.SetTile(cell, null);
            EffectsManager.Burst(center + new Vector3(0f, 0.4f, 0f), new Color(0.25f, 0.5f, 0.2f), 14, 3f);
            EffectsManager.Shake(0.08f, 0.15f);

            GameSession session = GameSession.Instance;
            if (session != null) session.SetInt(Key(cell), CurrentDay);

            int amount = Random.Range(woodMin, woodMax + 1);
            if (weapon.WeaponId != null && weapon.WeaponId.ToLowerInvariant().Contains("axe")) amount += 1;
            GiveWood(amount, center);

            StartCoroutine(RefreshCollisionNextFrame());
            TreesChanged?.Invoke();
        }

        private void GiveWood(int amount, Vector3 position)
        {
            GameDatabase database = SaveManager.Instance != null ? SaveManager.Instance.Database : null;
            ItemData wood = database != null ? database.FindItem("wood") : null;
            if (wood == null || inventory == null) return;

            int added = inventory.Collect(wood, amount);
            if (added > 0)
            {
                EffectsManager.FloatingText(position + new Vector3(0f, 0.9f, 0f), $"+{added} Odun", new Color(0.95f, 0.75f, 0.45f));
                inventory.Notify($"Ağaç kesildi: +{added} Odun");
            }
            int left = amount - added;
            if (left > 0 && inventory.PickupPrefab != null)
            {
                ItemPickup.Spawn(inventory.PickupPrefab, wood, left, position); // Çanta dolu: yere düşer.
            }
        }

        private IEnumerator RefreshCollisionNextFrame()
        {
            yield return new WaitForFixedUpdate();
            if (obstacles != null)
            {
                TilemapCollider2D tileCollider = obstacles.GetComponent<TilemapCollider2D>();
                if (tileCollider != null) tileCollider.ProcessTilemapChanges();
                CompositeCollider2D composite = obstacles.GetComponent<CompositeCollider2D>();
                if (composite != null) composite.GenerateGeometry();
            }
            yield return new WaitForFixedUpdate();
            if (PathfindingGrid.Instance != null) PathfindingGrid.Instance.Rebuild();
        }

        // ---------------- Kalıcılık ----------------

        private static int CurrentDay => SettlementManager.Instance != null ? SettlementManager.Instance.Day : 1;

        private static string Key(Vector3Int cell) => $"{KeyPrefix}{SceneManager.GetActiveScene().name}@{cell.x},{cell.y}";

        /// <summary>Sahne açılınca daha önce kesilmiş (ve henüz büyümemiş) ağaçları kaldırır.</summary>
        private void RemoveChoppedTrees()
        {
            GameSession session = GameSession.Instance;
            if (session == null || obstacles == null) return;

            string prefix = $"{KeyPrefix}{SceneManager.GetActiveScene().name}@";
            bool changed = false;
            foreach (KeyValuePair<string, int> pair in session.ExportNumbers())
            {
                if (!pair.Key.StartsWith(prefix) || pair.Value <= 0) continue;
                if (CurrentDay - pair.Value >= regrowDays)
                {
                    session.SetInt(pair.Key, 0); // Yeniden büyüdü.
                    continue;
                }
                string[] parts = pair.Key.Substring(prefix.Length).Split(',');
                if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y)) continue;
                Vector3Int cell = new Vector3Int(x, y, 0);
                if (!IsTreeTile(obstacles.GetTile(cell))) continue;
                obstacles.SetTile(cell, null);
                changed = true;
            }
            if (changed)
            {
                StartCoroutine(RefreshCollisionNextFrame());
                TreesChanged?.Invoke();
            }
        }

        private IEnumerator ShowHintOnce()
        {
            GameSession session = GameSession.Instance;
            if (session == null || session.HasFlag(HintFlag)) yield break;
            yield return new WaitForSeconds(2.5f);
            if (inventory == null) yield break;
            session.SetFlag(HintFlag);
            inventory.Notify("İpucu: Ağaçlara yakın dövüş silahıyla vurarak odun kesebilirsin. Balta çok daha hızlı keser.");
        }

        private static void PlayHitSound(Vector3 position)
        {
            AudioManager audio = AudioManager.Instance;
            if (audio != null && audio.Library != null && audio.Library.WallHit != null)
            {
                audio.PlaySfxAtPosition(audio.Library.WallHit, position, 0.7f, 0.15f);
            }
        }
    }
}
