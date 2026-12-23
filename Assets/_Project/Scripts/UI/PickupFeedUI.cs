using System.Collections.Generic;
using LastHaven.InventorySystem;
using LastHaven.Items;
using TMPro;
using UnityEngine;

namespace LastHaven.UI
{
    /// <summary>
    /// Ekranın sol altında kısa bildirimler: "+2 Odun", "Envanter dolu!", "Bandaj kullanıldı".
    /// Satırlar birkaç saniye sonra solup kaybolur.
    ///
    /// Konum: GameplayUI Canvas'ı ("LAST HAVEN > Create Inventory UI" kurar).
    /// </summary>
    [DisallowMultipleComponent]
    public class PickupFeedUI : MonoBehaviour
    {
        [SerializeField] private RectTransform container;
        [SerializeField] private TMP_Text lineTemplate;
        [SerializeField, Min(0.5f)] private float lifetime = 2.5f;
        [SerializeField, Min(0.1f)] private float fadeTime = 0.6f;
        [SerializeField, Min(1)] private int maxLines = 5;
        [SerializeField] private Color itemColor = new Color(0.75f, 0.95f, 0.6f, 1f);
        [SerializeField] private Color messageColor = new Color(1f, 0.85f, 0.45f, 1f);

        private class Line
        {
            public TMP_Text text;
            public float bornAt;
            public Color color;
        }

        private readonly List<Line> lines = new List<Line>();
        private PlayerInventory playerInventory;
        private float nextSearchTime;

        private void Start()
        {
            if (lineTemplate != null) lineTemplate.gameObject.SetActive(false);
            TryBindPlayer();
        }

        private void OnDestroy()
        {
            if (playerInventory != null)
            {
                playerInventory.Inventory.ItemAdded -= OnItemAdded;
                playerInventory.MessageRaised -= OnMessage;
            }
        }

        private void Update()
        {
            if (playerInventory == null && Time.unscaledTime >= nextSearchTime) TryBindPlayer();

            for (int i = lines.Count - 1; i >= 0; i--)
            {
                Line line = lines[i];
                float age = Time.unscaledTime - line.bornAt;
                if (age >= lifetime)
                {
                    Destroy(line.text.gameObject);
                    lines.RemoveAt(i);
                    continue;
                }

                float alpha = Mathf.Clamp01((lifetime - age) / fadeTime);
                Color c = line.color;
                c.a = alpha;
                line.text.color = c;
            }
        }

        private void TryBindPlayer()
        {
            nextSearchTime = Time.unscaledTime + 1f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;

            playerInventory = player.GetComponent<PlayerInventory>();
            if (playerInventory == null) return;
            playerInventory.Inventory.ItemAdded += OnItemAdded;
            playerInventory.MessageRaised += OnMessage;
        }

        private void OnItemAdded(ItemData item, int amount) => AddLine($"+{amount} {item.DisplayName}", itemColor);

        private void OnMessage(string message) => AddLine(message, messageColor);

        private void AddLine(string text, Color color)
        {
            if (lineTemplate == null || container == null) return;

            if (lines.Count >= maxLines)
            {
                Destroy(lines[0].text.gameObject);
                lines.RemoveAt(0);
            }

            TMP_Text label = Instantiate(lineTemplate, container);
            label.gameObject.SetActive(true);
            label.text = text;
            label.color = color;
            lines.Add(new Line { text = label, bornAt = Time.unscaledTime, color = color });
        }
    }
}
