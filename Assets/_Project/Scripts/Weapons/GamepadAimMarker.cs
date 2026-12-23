using LastHaven.Core;
using LastHaven.UI;
using UnityEngine;

namespace LastHaven.Weapons
{
    /// <summary>
    /// Gamepad'le oynarken fare imleci olmadığı için, oyuncunun nişan aldığı yönde küçük bir nokta gösterir.
    /// Klavye/fare kullanılırken ve menülerde gizlenir.
    ///
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap).
    /// </summary>
    [DisallowMultipleComponent]
    public class GamepadAimMarker : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] private float distance = 1.8f;
        [SerializeField, Min(0.05f)] private float size = 0.2f;

        private SpriteRenderer marker;
        private WeaponController weapons;
        private float nextSearch;

        private void Awake()
        {
            GameObject go = new GameObject("AimMarker");
            go.transform.SetParent(transform, false);
            marker = go.AddComponent<SpriteRenderer>();
            marker.sprite = UIStyle.Circle;
            marker.color = UIStyle.Gold;
            marker.sortingLayerName = "Effects";
            go.transform.localScale = Vector3.one * (size / marker.sprite.bounds.size.x);
            marker.enabled = false;
        }

        private void LateUpdate()
        {
            GameManager gm = GameManager.Instance;
            bool show = gm != null && gm.Input != null && gm.Input.UsingGamepad && gm.CurrentState == GameState.Playing;
            if (show && weapons == null) FindPlayer();

            marker.enabled = show && weapons != null;
            if (marker.enabled) marker.transform.position = weapons.OriginPosition + weapons.AimDirection * distance;
        }

        private void FindPlayer()
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) weapons = player.GetComponent<WeaponController>();
        }
    }
}
