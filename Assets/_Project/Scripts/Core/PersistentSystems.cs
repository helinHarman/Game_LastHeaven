using UnityEngine;

namespace LastHaven.Core
{
    /// <summary>
    /// "_Systems" prefab'ının KÖK nesnesine eklenir.
    /// - Sahneler arası geçişte yok olmaz (DontDestroyOnLoad).
    /// - Her sahneye bir _Systems prefab'ı koyabilirsin; ikinci bir kopya gelirse
    ///   o kopya, içindeki diğer scriptler hiç çalışmadan kapatılıp silinir.
    /// Böylece hangi sahneden Play'e basarsan bas sistemler hazır olur.
    /// </summary>
    [DefaultExecutionOrder(-10000)] // Bu nesnedeki diğer bütün scriptlerden ÖNCE çalışır.
    [DisallowMultipleComponent]
    public class PersistentSystems : MonoBehaviour
    {
        public static PersistentSystems Instance { get; private set; }

        // Unity 6.7'de "Fast Enter Play Mode" varsayılan açıktır: static değerler
        // Play'ler arasında kendiliğinden sıfırlanmaz. Bu metod onları elle sıfırlar.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Önce kapat: kapalı nesnede diğer componentlerin Awake/OnEnable'ı çağrılmaz.
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            Instance = this;
            transform.SetParent(null); // DontDestroyOnLoad sadece kök nesnelerde çalışır.
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
