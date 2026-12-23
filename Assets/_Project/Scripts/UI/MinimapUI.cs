using System.Collections.Generic;
using LastHaven.Core;
using LastHaven.Enemies;
using LastHaven.NPC;
using LastHaven.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Güncelleme paketi: ekranın üst kısmında küçük harita.
    /// - Haritanın adı (Sığınak / Ölü Şehir / Orman) ve kuşbakışı görüntüsü. Görüntü sahnedeki Tilemap'lerden
    ///   kodla çizilir: zemin karoları renklerine göre, duvar/ağaç gibi engeller koyu.
    /// - Beyaz nokta: sen. Kırmızı: zombiler. Sarı: harita çıkışları. Yeşil: kasaba sakinleri.
    /// - M tuşu (gamepad: yön tuşu yukarı) haritayı büyütür / küçültür. Menülerde ve ana menüde gizlenir.
    ///
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap). Sahneye bir şey eklemek gerekmez.
    /// </summary>
    [DisallowMultipleComponent]
    public class MinimapUI : MonoBehaviour
    {
        [SerializeField] private Vector2 smallSize = new Vector2(280f, 190f);
        [SerializeField] private Vector2 largeSize = new Vector2(640f, 440f);
        [Tooltip("Sol üst köşeden uzaklık (durum panelinin altı).")]
        [SerializeField] private Vector2 offset = new Vector2(24f, -186f);
        [SerializeField, Min(0.1f)] private float markerRefreshSeconds = 0.4f;

        private static readonly Color PlayerColor = Color.white;
        private static readonly Color ZombieColor = new Color(0.95f, 0.25f, 0.2f, 1f);
        private static readonly Color ExitColor = new Color(1f, 0.85f, 0.25f, 1f);
        private static readonly Color NpcColor = new Color(0.45f, 0.95f, 0.5f, 1f);

        private Canvas canvas;
        private RectTransform frame;
        private RawImage mapImage;
        private RectTransform mapRect;
        private TMP_Text titleText;
        private Image playerDot;
        private readonly List<Image> zombieDots = new List<Image>();
        private readonly List<Image> staticDots = new List<Image>();
        private readonly List<ZombieController> zombies = new List<ZombieController>();

        private InputReader input;
        private Texture2D texture;
        private Tilemap ground;
        private Tilemap obstacles;
        private BoundsInt bounds;
        private Transform player;
        private bool hasMap;
        private bool large;
        private bool dirty = true;
        private float nextMarkerRefresh;
        private float nextSearch;

        private void Awake()
        {
            BuildUI();
            SetVisible(false);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            TreeChopping.TreesChanged += MarkDirty;
        }

        private void OnDisable()
        {
            if (input != null) input.MapPressed -= ToggleSize;
            input = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            TreeChopping.TreesChanged -= MarkDirty;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            hasMap = false;
            player = null;
            dirty = true;
            nextSearch = 0f;
            ClearStaticDots();
        }

        private void MarkDirty() => dirty = true;

        // ---------------- Arayüz ----------------

        private void BuildUI()
        {
            canvas = MenuFactory.CreateCanvas(transform, "MinimapCanvas", 9);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;

            Image frameImage = MenuFactory.CreateImage("MinimapFrame", canvas.transform, new Color(0.05f, 0.06f, 0.07f, 0.88f), false);
            frameImage.sprite = UIStyle.RoundedPanel;
            frameImage.type = Image.Type.Sliced;
            Outline outline = frameImage.gameObject.AddComponent<Outline>();
            outline.effectColor = UIStyle.FrameColor;
            outline.effectDistance = new Vector2(2f, -2f);
            frame = frameImage.rectTransform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 1f);
            frame.anchoredPosition = offset;
            frame.sizeDelta = smallSize;

            titleText = MenuFactory.CreateText(frame, "MapName", "", 20, TextAlignmentOptions.Left, UIStyle.Gold, 0f);
            UIStyle.ApplyFont(titleText, true);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.offsetMin = new Vector2(10f, -28f);
            titleRect.offsetMax = new Vector2(-10f, -4f);

            TMP_Text hint = MenuFactory.CreateText(frame, "Hint", "M", 16, TextAlignmentOptions.Right, MenuFactory.MutedColor, 0f);
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 1f);
            hintRect.anchorMax = new Vector2(1f, 1f);
            hintRect.pivot = new Vector2(0.5f, 1f);
            hintRect.offsetMin = new Vector2(10f, -26f);
            hintRect.offsetMax = new Vector2(-10f, -6f);

            RectTransform viewport = MenuFactory.CreateRect("Viewport", frame);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(8f, 8f);
            viewport.offsetMax = new Vector2(-8f, -30f);

            mapImage = MenuFactory.CreateRect("Map", viewport).gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget = false;
            mapRect = mapImage.rectTransform;
            mapRect.anchorMin = mapRect.anchorMax = mapRect.pivot = new Vector2(0.5f, 0.5f);

            playerDot = CreateDot("Player", PlayerColor, 11f);
            Outline dotOutline = playerDot.gameObject.AddComponent<Outline>();
            dotOutline.effectColor = Color.black;
            dotOutline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private Image CreateDot(string dotName, Color color, float size)
        {
            Image dot = MenuFactory.CreateImage(dotName, mapRect, color, false);
            dot.sprite = UIStyle.Circle;
            RectTransform rect = dot.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            return dot;
        }

        private void SetVisible(bool visible)
        {
            if (canvas != null && canvas.gameObject.activeSelf != visible) canvas.gameObject.SetActive(visible);
        }

        private void BindInput()
        {
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null) input.MapPressed += ToggleSize;
        }

        private void ToggleSize()
        {
            if (!hasMap) return;
            large = !large;
            Layout();
        }

        // ---------------- Döngü ----------------

        private void Update()
        {
            if (input == null) BindInput();

            if (player == null && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                GameObject go = GameObject.FindWithTag("Player");
                player = go != null ? go.transform : null;
                if (player != null) dirty = true;
            }

            GameState state = GameManager.Instance != null ? GameManager.Instance.CurrentState : GameState.Playing;
            bool show = player != null && (state == GameState.Playing || state == GameState.Dialogue);
            if (show && dirty) BuildMap();
            SetVisible(show && hasMap);
            if (!show || !hasMap) return;

            PlaceDot(playerDot, player.position);
            if (Time.unscaledTime >= nextMarkerRefresh)
            {
                nextMarkerRefresh = Time.unscaledTime + markerRefreshSeconds;
                RefreshZombies();
            }
            int shown = 0;
            foreach (ZombieController zombie in zombies)
            {
                if (zombie == null || zombie.Health == null || zombie.Health.IsDead) continue;
                if (shown >= zombieDots.Count) zombieDots.Add(CreateDot("Zombie", ZombieColor, 7f));
                Image dot = zombieDots[shown++];
                dot.gameObject.SetActive(true);
                PlaceDot(dot, zombie.transform.position);
            }
            for (int i = shown; i < zombieDots.Count; i++) zombieDots[i].gameObject.SetActive(false);
            playerDot.transform.SetAsLastSibling();
        }

        private void RefreshZombies()
        {
            zombies.Clear();
            zombies.AddRange(FindObjectsByType<ZombieController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        }

        // ---------------- Harita görüntüsü ----------------

        private void BuildMap()
        {
            dirty = false;
            FindTilemaps();
            hasMap = ground != null;
            if (!hasMap) return;

            ground.CompressBounds();
            bounds = ground.cellBounds;
            if (texture == null || texture.width != bounds.size.x || texture.height != bounds.size.y)
            {
                if (texture != null) Destroy(texture);
                texture = new Texture2D(Mathf.Max(1, bounds.size.x), Mathf.Max(1, bounds.size.y), TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            Color32[] pixels = new Color32[bounds.size.x * bounds.size.y];
            for (int y = 0; y < bounds.size.y; y++)
            {
                for (int x = 0; x < bounds.size.x; x++)
                {
                    Vector3Int cell = new Vector3Int(bounds.xMin + x, bounds.yMin + y, 0);
                    Color c = new Color(0.08f, 0.08f, 0.09f, 1f);
                    TileBase g = ground.GetTile(cell);
                    if (g != null) c = TileColor(g.name, false);
                    TileBase o = obstacles != null ? obstacles.GetTile(cell) : null;
                    if (o != null) c = TileColor(o.name, true);
                    pixels[y * bounds.size.x + x] = c;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            mapImage.texture = texture;

            titleText.text = MapDisplayName(SceneManager.GetActiveScene().name);
            Layout();
            BuildStaticDots();
        }

        private void FindTilemaps()
        {
            ground = null;
            obstacles = null;
            Scene active = SceneManager.GetActiveScene();
            Tilemap biggest = null;
            foreach (Tilemap map in FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (map.gameObject.scene != active) continue;
                if (obstacles == null && map.GetComponent<TilemapCollider2D>() != null)
                {
                    obstacles = map;
                    continue;
                }
                if (ground == null && map.name.ToLowerInvariant().Contains("ground")) ground = map;
                if (biggest == null || map.cellBounds.size.sqrMagnitude > biggest.cellBounds.size.sqrMagnitude) biggest = map;
            }
            if (ground == null) ground = biggest;
        }

        private static Color TileColor(string tileName, bool obstacle)
        {
            string n = tileName != null ? tileName.ToLowerInvariant() : "";
            if (n.Contains("tree")) return new Color(0.08f, 0.26f, 0.1f);
            if (n.Contains("car")) return new Color(0.45f, 0.2f, 0.18f);
            if (n.Contains("barrier") || n.Contains("crate")) return new Color(0.5f, 0.38f, 0.2f);
            if (n.Contains("wood_wall") || n.Contains("fence")) return new Color(0.36f, 0.24f, 0.14f);
            if (n.Contains("wall")) return new Color(0.2f, 0.2f, 0.22f);
            if (obstacle) return new Color(0.22f, 0.2f, 0.2f);
            if (n.Contains("asphalt") || n.Contains("road")) return new Color(0.27f, 0.28f, 0.3f);
            if (n.Contains("sidewalk") || n.Contains("concrete")) return new Color(0.48f, 0.48f, 0.47f);
            if (n.Contains("floor")) return new Color(0.5f, 0.42f, 0.32f);
            if (n.Contains("forest")) return new Color(0.2f, 0.38f, 0.2f);
            if (n.Contains("grass")) return new Color(0.3f, 0.5f, 0.25f);
            if (n.Contains("dirt") || n.Contains("path") || n.Contains("sand")) return new Color(0.5f, 0.38f, 0.24f);
            if (n.Contains("water")) return new Color(0.2f, 0.4f, 0.65f);
            return new Color(0.34f, 0.42f, 0.3f);
        }

        private static string MapDisplayName(string sceneName)
        {
            switch (sceneName)
            {
                case "DeadCity": return "Ölü Şehir";
                case "Forest": return "Orman";
                case "Settlement":
                case "SandBox": return "Sığınak";
                default: return sceneName;
            }
        }

        private void Layout()
        {
            frame.sizeDelta = large ? largeSize : smallSize;
            RectTransform viewport = (RectTransform)mapRect.parent;
            Vector2 area = frame.sizeDelta - new Vector2(16f, 38f);
            float aspect = bounds.size.y > 0 ? (float)bounds.size.x / bounds.size.y : 1f;
            Vector2 size = area.x / area.y > aspect ? new Vector2(area.y * aspect, area.y) : new Vector2(area.x, area.x / aspect);
            mapRect.sizeDelta = size;
            mapRect.anchoredPosition = Vector2.zero;
            viewport.ForceUpdateRectTransforms();
            BuildStaticDots();
        }

        private void PlaceDot(Image dot, Vector3 world)
        {
            if (ground == null || bounds.size.x <= 0 || bounds.size.y <= 0) return;
            Vector3 local = ground.WorldToLocal(world);
            Vector3 cellSize = ground.layoutGrid != null ? ground.layoutGrid.cellSize : Vector3.one;
            Vector3 originLocal = ground.CellToLocal(bounds.min);
            float u = (local.x - originLocal.x) / (cellSize.x * bounds.size.x);
            float v = (local.y - originLocal.y) / (cellSize.y * bounds.size.y);
            u = Mathf.Clamp01(u);
            v = Mathf.Clamp01(v);
            dot.rectTransform.anchoredPosition = new Vector2(u * mapRect.sizeDelta.x, v * mapRect.sizeDelta.y);
        }

        private void ClearStaticDots()
        {
            foreach (Image dot in staticDots)
            {
                if (dot != null) Destroy(dot.gameObject);
            }
            staticDots.Clear();
        }

        private void BuildStaticDots()
        {
            ClearStaticDots();
            if (!hasMap) return;
            Scene active = SceneManager.GetActiveScene();
            foreach (MapTransition exit in FindObjectsByType<MapTransition>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (exit.gameObject.scene != active) continue;
                Image dot = CreateDot("Exit", ExitColor, 10f);
                dot.sprite = null; // Kare: çıkış
                PlaceDot(dot, exit.transform.position);
                staticDots.Add(dot);
            }
            foreach (NPCController npc in FindObjectsByType<NPCController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (npc.gameObject.scene != active) continue;
                Image dot = CreateDot("Npc", NpcColor, 8f);
                PlaceDot(dot, npc.transform.position);
                staticDots.Add(dot);
            }
        }
    }
}
