using LastHaven.Player;
using UnityEngine;

namespace LastHaven.Interaction
{
    /// <summary>
    /// E tuşuyla etkileşilebilen her şey: yerdeki eşya, sandık, ileride NPC, kapı, kamp ateşi.
    /// Nesnenin "Interactable" katmanında bir trigger collider'ı olmalı; PlayerInteractor onu oradan bulur.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Ekranda "[E] ..." yanında gösterilecek yazı. Ör. "Topla: Konserve x2".</summary>
        string GetPrompt();

        /// <summary>Şu an etkileşime açık mı (ör. aranmış sandık artık değil).</summary>
        bool CanInteract(PlayerInteractor interactor);

        void Interact(PlayerInteractor interactor);

        /// <summary>MonoBehaviour bunu kendiliğinden sağlar; en yakın nesneyi bulmak için.</summary>
        Transform transform { get; }
    }
}
