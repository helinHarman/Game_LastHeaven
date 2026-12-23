using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastHaven.UI
{
    /// <summary>
    /// Güncelleme paketi: sahnedeki bütün yazılara (HUD, konuşma, envanter, inşa paneli, tabelalar) oyunun fontunu verir.
    /// Her sahne açılışında bir kez çalışır. Font dosyası yoksa hiçbir şey yapmaz.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIFontApplier : MonoBehaviour
    {
        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void Start() => StartCoroutine(ApplyAll());

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (isActiveAndEnabled) StartCoroutine(ApplyAll());
        }

        private IEnumerator ApplyAll()
        {
            if (UIStyle.RegularFont == null) yield break;
            Apply();
            yield return null; // Start'ta kurulan arayüzler için bir kare sonra tekrar.
            Apply();
        }

        private static void Apply()
        {
            foreach (TMP_Text text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                UIStyle.ApplyFont(text, UIStyle.LooksBold(text));
            }
        }
    }
}
