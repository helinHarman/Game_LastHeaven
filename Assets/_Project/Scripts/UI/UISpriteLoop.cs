using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Bir UI resmine sırayla kare göstererek küçük bir animasyon oynatır (ör. yardım ekranındaki zombiler).
    /// unscaledTime kullanır; oyun duraklatılmışken (timeScale = 0) de oynar.
    /// Konum: Kodla eklenir (HowToPlayPanel).
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class UISpriteLoop : MonoBehaviour
    {
        private Image image;
        private Sprite[] frames;
        private float framesPerSecond;

        public void Play(Sprite[] newFrames, float fps)
        {
            image = GetComponent<Image>();
            frames = newFrames;
            framesPerSecond = fps;
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            Sprite frame = frames[(int)(Time.unscaledTime * framesPerSecond) % frames.Length];
            if (frame != null) image.sprite = frame;
        }
    }
}
