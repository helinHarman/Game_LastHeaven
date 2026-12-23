using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.Player;
using LastHaven.Quests;
using TMPro;
using UnityEngine;

namespace LastHaven.World
{
    /// <summary>
    /// Harita geçişi (yol tabelası / çıkış). E'ye basınca GameSession ile başka haritaya gidilir.
    /// İsteğe bağlı kilit: bir görev belirli duruma gelmeden yol kapalıdır ("Önce sığınağı güçlendir" gibi).
    ///
    /// Konum: Sahnede bir nesne (ör. "ToDeadCity"); "Interactable" katmanında trigger collider'lı
    /// alt nesne (InteractArea) ve isteğe bağlı tabela görseli (Visual) gerekir.
    /// "Create Phase 7 Content" ve harita üretme araçları bunları hazır kurar.
    /// </summary>
    [DisallowMultipleComponent]
    public class MapTransition : MonoBehaviour, IInteractable
    {
        [Header("Hedef")]
        [Tooltip("Gidilecek sahnenin ADI (Build Profiles listesinde olmalı). Ör. DeadCity")]
        [SerializeField] private string targetScene = "DeadCity";
        [Tooltip("Varılan sahnedeki SpawnPoint'in Spawn Id'si. Ör. from_settlement")]
        [SerializeField] private string targetSpawnId = "from_settlement";
        [Tooltip("Ekranda görünen bölge adı. Ör. Ölü Şehir")]
        [SerializeField] private string destinationName = "Ölü Şehir";

        [Header("Kilit (isteğe bağlı)")]
        [Tooltip("Boş = her zaman açık.")]
        [SerializeField] private QuestData requiredQuest;
        [SerializeField] private QuestState requiredState = QuestState.Completed;
        [Tooltip("Kilitliyken gösterilen yazı.")]
        [SerializeField] private string lockedMessage = "Yol henüz güvenli değil.";

        [Header("Görsel")]
        [Tooltip("Tabelanın üstündeki yazı (alt nesne Label). Oyun başlayınca Destination Name yazılır.")]
        [SerializeField] private TMP_Text label;

        private void Awake()
        {
            if (label != null) label.text = destinationName;
        }

        public bool IsUnlocked
        {
            get
            {
                if (requiredQuest == null) return true;
                QuestManager manager = QuestManager.Instance;
                return manager != null && manager.GetState(requiredQuest) >= requiredState;
            }
        }

        // ---------------- IInteractable ----------------

        public string GetPrompt() => IsUnlocked ? $"Git: {destinationName}" : $"Kapalı: {destinationName}";

        public bool CanInteract(PlayerInteractor interactor) => GameSession.Instance == null || !GameSession.Instance.IsTraveling;

        public void Interact(PlayerInteractor interactor)
        {
            if (!IsUnlocked)
            {
                if (interactor != null && interactor.Inventory != null) interactor.Inventory.Notify(lockedMessage);
                return;
            }
            if (GameSession.Instance == null)
            {
                Debug.LogError("[MapTransition] GameSession yok. _Systems prefab'ına GameSession eklenmeli ('LAST HAVEN > Create Phase 7 Content').", this);
                return;
            }
            GameSession.Instance.TravelTo(targetScene, targetSpawnId, destinationName);
        }
    }
}
