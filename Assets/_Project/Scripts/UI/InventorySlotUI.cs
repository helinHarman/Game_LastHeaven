using LastHaven.InventorySystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Envanter ekranındaki tek bir kutu. Sol tık: seç. Sağ tık: kullan.
    /// Klavye/gamepad: Enter ya da X seçer, seçili kutuda tekrar basınca kullanır.
    /// InventoryUI bu nesneyi şablon olarak kopyalar; elle sahneye eklenmez.
    ///
    /// Konum: "LAST HAVEN > Create Inventory UI" menüsünün oluşturduğu SlotTemplate nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, ISubmitHandler
    {
        [SerializeField] private Image background;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private GameObject selectedFrame;

        [SerializeField] private Color normalColor = new Color(0.18f, 0.19f, 0.2f, 0.95f);
        [SerializeField] private Color emptyColor = new Color(0.12f, 0.12f, 0.13f, 0.8f);

        private InventoryUI owner;
        private int index;

        /// <summary>Kutunun yön tuşlarıyla gezilebilmesini sağlayan bileşen (Setup ekler).</summary>
        public Selectable Selectable { get; private set; }

        public void Setup(InventoryUI newOwner, int slotIndex)
        {
            owner = newOwner;
            index = slotIndex;
            Selectable = GetComponent<Selectable>();
            if (Selectable == null) Selectable = gameObject.AddComponent<Selectable>();
            Selectable.transition = Selectable.Transition.None; // Seçim çerçevesini MenuNavigator çizer.
        }

        public void Show(ItemStack stack, bool selected, bool dimmed)
        {
            bool empty = stack == null || stack.IsEmpty;

            if (background != null) background.color = empty ? emptyColor : normalColor;

            if (icon != null)
            {
                icon.enabled = !empty && stack.item.Icon != null;
                if (!empty) icon.sprite = stack.item.Icon;
                icon.color = new Color(1f, 1f, 1f, dimmed ? 0.25f : 1f);
            }

            if (amountText != null) amountText.text = !empty && stack.amount > 1 ? stack.amount.ToString() : "";
            if (selectedFrame != null) selectedFrame.SetActive(selected && !empty);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (owner != null) owner.OnSlotSubmitted(index);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner == null) return;
            owner.OnSlotClicked(index, eventData.button == PointerEventData.InputButton.Right);
        }
    }
}
