using UnityEngine;

namespace LastHaven.World
{
    /// <summary>
    /// Sahnedeki bir nesne için kalıcı kimlik üretir: "SahneAdı/NesneAdı@x,y".
    /// GameSession bu kimlikle "bu eşya alındı", "bu sandık arandı" gibi bilgileri saklar.
    /// Aynı sahnede aynı adla AYNI yerde iki nesne olmamalı (kopyalayınca yer zaten değişir).
    /// </summary>
    public static class WorldKey
    {
        public static string Of(Component component)
        {
            if (component == null) return null;
            Vector3 p = component.transform.position;
            return $"{component.gameObject.scene.name}/{component.name}@{Mathf.RoundToInt(p.x * 10f)},{Mathf.RoundToInt(p.y * 10f)}";
        }
    }
}
