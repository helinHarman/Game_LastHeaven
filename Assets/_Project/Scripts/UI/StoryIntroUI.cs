using LastHaven.Core;
using LastHaven.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Güncelleme paketi: yeni oyunun başında bir kez gösterilen giriş hikâyesi (salgının nasıl başladığı,
    /// kasabanın durumu, neden sığınaktasın). "Devam" ile kapanır; görüldüğü GameSession'a yazılır ve kayıtla saklanır.
    ///
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap).
    /// </summary>
    [DisallowMultipleComponent]
    public class StoryIntroUI : MonoBehaviour
    {
        public const string SeenFlag = "story_intro_seen";
        private const string FirstQuestId = "light_the_fire";

        private const string Title = "SALGININ 41. GÜNÜ";
        private const string Body =
            "İlk haberlerde \"kuduz benzeri ağır bir grip\" dendi. İki hafta içinde hastaneler kapılarını kilitledi, " +
            "üçüncü hafta şebeke elektriği kesildi.\n\n" +
            "Isırılanlar birkaç saat içinde ateşleniyor, bilinçlerini yitiriyor, sonra yeniden ayağa kalkıp sese ve ışığa yürüyorlar. " +
            "Ne konuşuyorlar ne de acı hissediyorlar.\n\n" +
            "Ordu şehri tahliye ederken bizim küçük orman kasabasını unuttu. Geride kalan bir avuç insan, meydandaki eski " +
            "sivil savunma sığınağına toplandı: emekli bir öğretmen, mahallenin oto tamircisi, sağlık ocağının doktoru ve bir genç.\n\n" +
            "Telsizden aylardır cevap yok. Yardım gelmeyecek. Gece soğuk, erzak az.\n" +
            "<color=#ffd166>Önce ateşi yakman gerekiyor.</color>";

        private Canvas canvas;
        private float nextCheck;
        private bool showing;

        private void Awake()
        {
            canvas = MenuFactory.CreateCanvas(transform, "StoryIntroCanvas", 60);
            Image overlay = MenuFactory.CreateOverlay(canvas.transform, "Overlay", new Color(0f, 0f, 0f, 0.92f));
            RectTransform panel = MenuFactory.CreatePanel(overlay.transform, "StoryPanel", new Vector2(1100f, 760f));

            TMP_Text title = MenuFactory.CreateText(panel, "Title", Title, 54, TextAlignmentOptions.Center, MenuFactory.TitleColor, 70f);
            UIStyle.ApplyFont(title, true);
            TMP_Text body = MenuFactory.CreateText(panel, "Body", Body, 27, TextAlignmentOptions.TopLeft, MenuFactory.TextColor, 520f);
            body.overflowMode = TextOverflowModes.Overflow;
            body.lineSpacing = 8f;
            MenuFactory.CreateSpacer(panel, 0f, true);
            MenuFactory.CreateButton(panel, "Devam", Close, 64f);

            canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (showing || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            if (ShouldShow()) Open();
        }

        private static bool ShouldShow()
        {
            GameSession session = GameSession.Instance;
            GameManager gm = GameManager.Instance;
            QuestManager quests = QuestManager.Instance;
            if (session == null || gm == null || quests == null || session.IsTraveling) return false;
            if (gm.CurrentState != GameState.Playing || session.HasFlag(SeenFlag)) return false;
            if (GameObject.FindWithTag("Player") == null) return false;

            QuestProgress tracked = quests.GetTrackedQuest();
            if (tracked == null || tracked.Quest == null) return false;
            if (tracked.Quest.QuestId == FirstQuestId) return true;

            // Eski kayıtla devam eden oyuncu hikâyeyi görmesin: sadece işaretle.
            session.SetFlag(SeenFlag);
            return false;
        }

        private void Open()
        {
            showing = true;
            canvas.gameObject.SetActive(true);
            MenuFactory.EnsureEventSystem();
            GameManager.Instance.SetState(GameState.InGameMenu);
        }

        private void Close()
        {
            showing = false;
            canvas.gameObject.SetActive(false);
            if (GameSession.Instance != null) GameSession.Instance.SetFlag(SeenFlag);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.InGameMenu) gm.SetState(GameState.Playing);
        }
    }
}
