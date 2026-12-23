using System;
using System.Collections.Generic;
using LastHaven.Interaction;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.UI;
using UnityEngine;

namespace LastHaven.World
{
    /// <summary>
    /// Atölye: E ile açılır; altınla karakter geliştirmeleri ve eşya/silah satın alınır (UpgradeShopUI).
    /// Satılan eşyalar Offers listesinde (eşya, adet, fiyat, gereken seviye).
    ///
    /// Konum: Prefabs/Environment/Workshop prefab'ının KÖK nesnesi; sığınakta kamp ateşinin yakınında.
    /// </summary>
    [DisallowMultipleComponent]
    public class UpgradeStation : MonoBehaviour, IInteractable
    {
        [Serializable]
        public class ShopOffer
        {
            public ItemData item;
            [Min(1)] public int amount = 1;
            [Min(0)] public int price = 10;
            [Min(1)] public int requiredPlayerLevel = 1;
        }

        [SerializeField] private string displayName = "Atölye";
        [SerializeField] private List<ShopOffer> offers = new List<ShopOffer>();

        public string DisplayName => displayName;
        public IReadOnlyList<ShopOffer> Offers => offers;

        public string GetPrompt() => $"Aç: {displayName}";

        public bool CanInteract(PlayerInteractor interactor) => UpgradeShopUI.Instance != null && !UpgradeShopUI.Instance.IsOpen;

        public void Interact(PlayerInteractor interactor)
        {
            if (UpgradeShopUI.Instance == null)
            {
                Debug.LogWarning("[UpgradeStation] Sahnede UpgradeShopUI yok. 'LAST HAVEN > Create Phase 8 Content' çalıştır.", this);
                return;
            }
            UpgradeShopUI.Instance.Open(this, interactor);
        }
    }
}
