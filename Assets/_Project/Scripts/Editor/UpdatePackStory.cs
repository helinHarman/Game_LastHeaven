using LastHaven.Dialogue;
using LastHaven.NPC;
using LastHaven.Quests;
using UnityEditor;
using UnityEngine;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// Güncelleme paketi: daha gerçekçi hikâye. Görevlerin yapısına (hedef türleri, sayılar, ödüller)
    /// dokunmaz; sadece başlık, açıklama, hedef yazıları, konuşma satırları ve NPC isimlerini değiştirir.
    ///
    /// Karakterler:
    /// - Nuri Hoca (old_resident): emekli tarih öğretmeni, kasabanın en yaşlısı.
    /// - Kemal Usta (mechanic): sanayide oto tamircisi, barikatları o kurar.
    /// - Dr. Selim (doctor): devlet hastanesinin acil servisinden kaçmış hekim.
    /// - Deniz (young_survivor): 17 yaşında, şehrin sokaklarını ezbere bilen genç.
    /// </summary>
    public static class StoryTexts
    {
        private static int quests, dialogues, npcs;

        public static void Apply()
        {
            quests = dialogues = npcs = 0;

            // ---------------- NPC'ler ----------------
            Npc("old_resident", "Nuri Hoca", "Emekli tarih öğretmeni. Kasabayı ve insanlarını herkesten iyi tanır.");
            Npc("mechanic", "Kemal Usta", "Sanayideki tamirci. Barikatları, kapıları ve Atölye'yi o ayakta tutar.");
            Npc("doctor", "Dr. Selim", "Devlet hastanesinin acil servisinden kurtulan tek hekim.");
            Npc("young_survivor", "Deniz", "17 yaşında. Şehrin ara sokaklarını ve kestirmelerini ezbere bilir.");

            // ---------------- Görevler ----------------
            Quest("light_the_fire", "Ateşi Yak",
                "Salgının 41. günü. Kasabanın kenarındaki eski kamp alanına sığındın. Gece sıfırın altına düşecek; ateş yakmadan sabaha çıkamazsın.",
                "Odun topla", "Kibrit bul", "Kamp ateşini yak");
            Quest("meet_survivors", "Yalnız Değilsin",
                "Ateşin ışığını gören biri yıkık evlerin arasından sana seslendi. Yaşlı bir adam ellerini kaldırmış, yaklaşıyor.",
                "Nuri Hoca ile konuş");
            Quest("first_zombie_attack", "Işığa Gelen",
                "Ateş sadece insanları değil, enfekteleri de çekti. Elinde silah yok. Ateşin yanındaki kalası al ve onu durdur.",
                "Ateşin yanındaki kalası al", "Enfekteyi durdur");
            Quest("strengthen_shelter", "Barikat Malzemesi",
                "Kemal Usta kampın etrafını barikatla çevirmek istiyor. 10 odun ve 5 metal getir. Sandıkları ve enkazı ara.",
                "Odun getir", "Metal getir");
            Quest("first_defenses", "İlk Savunma Hattı",
                "Kemal Usta barikat yerlerini işaretledi. Malzemeleri DEPO sandığına bırak ve en az üç parça çit kur. Yanları da açık bırakma.",
                "Malzemeleri depoya bırak", "Barikat kur");
            Quest("dead_city", "Ölü Şehir",
                "Konserve ve temiz su bitmek üzere, Dr. Selim'in elinde neredeyse hiç sargı kalmadı. Kuzey yolundan şehir merkezine in.",
                "Ölü Şehir'e git (kuzey yolu)", "Marketi ara (su, konserve)", "Eczaneyi ara (bandaj, sağlık kiti)");
            Quest("heart_of_the_city", "Şehrin Kalbi",
                "Deniz, güneydeki depo ile polis merkezinin salgının ilk haftasında mühürlendiğini söylüyor. İkisini de ara, sokakları temizle ve Kemal Usta'ya anlat.",
                "Eski depoyu ara", "Polis merkezini ara", "Şehirde enfekte temizle");
            Quest("forest_cabin", "Ormandaki Kulübe",
                "Kış yaklaşıyor; odun biterse kamp donar. Batıdaki ormana git, eski avcı kulübesini bul ve ağaç keserek odun topla.",
                "Ormana git (batı yolu)", "Avcı kulübesini bul", "15 odun topla (ağaç kes)");
            Quest("town_under_attack", "Gece Saldırısı",
                "Kamp büyüdükçe ışığımız ve sesimiz uzaktan duyuluyor. Enfekteler geceleri sürü hâlinde geliyor. Bir saldırıyı püskürt ve Atölye'den bir şey al.",
                "Gece saldırısını püskürt", "Atölye'den bir şey satın al");
            Quest("final_defense", "Son Savunma",
                "Deniz, çevre yolundan yüzlerce enfektenin kasabaya indiğini gördü. Barikatları onar, mermi ve erzak biriktir. Bu geceyi atlatırsak bahara çıkabiliriz.",
                "Gece gelen büyük sürüyü püskürt");

            // ---------------- Konuşmalar ----------------
            Dlg("DLG_OldResident_Meet", null,
                L("", "Dur, dur! Ateş etme... Silahım yok. Adım Nuri. Otuz yıl bu kasabada tarih öğrettim."),
                L("", "Kırk bir gündür kimse ateş yakmaya cesaret edemedi. Işık onları çeker, biliyorsun."),
                L("", "Biz dört kişiyiz. Kemal Usta, Dr. Selim ve Deniz diye bir çocuk. Eski eczanenin bodrumunda saklanıyorduk."),
                L("Sen", "Burada birlikte kalabiliriz. Ateş hepimize yeter."),
                L("", "Belki... Sus! Çalılıkta bir şey kıpırdadı. Geliyor! Ateşin yanındaki kalası kap, çabuk!"));
            Dlg("DLG_OldResident_Attack", null,
                L("", "Kalas ateşin yanında! Kafasına vur, başka yerine vurmak işe yaramıyor!"));
            Dlg("DLG_OldResident_AfterAttack", null,
                L("", "İyi iş çıkardın evlat. Ama ateşi gören tek o değildi, emin ol."),
                L("", "Kemal Usta'yla konuş. Etrafımızı kapatmazsak bu gece yine gelirler."));
            Dlg("DLG_OldResident_Default", null,
                L("", "Salgın başladığında herkes 'iki haftaya biter' dedi. Kırk bir gün oldu."),
                L("", "Ateşi söndürmeyelim. Işık bize hâlâ insan olduğumuzu hatırlatıyor."));
            Dlg("DLG_OldResident_Forest", null,
                L("", "Batıdaki ormanda Hasan Ağa'nın av kulübesi vardı. Salgından önce kışı orada geçirirdi."),
                L("", "Kulübede yiyecek kalmış olabilir. Baltan varsa kuru ağaçları kes, odunu kampa getir."),
                L("", "Baltasız da olur ama ellerin kanar. Baltayı Atölye'den alabilirsin, Kemal Usta bir tane bileyledi."));

            Dlg("DLG_Mechanic_Offer", new[] { "Tamam, getireceğim.", "Sonra konuşalım." },
                L("", "Ben Kemal. Sanayide yirmi yıl araba tamir ettim, şimdi kapı pencere tamir ediyorum."),
                L("", "O enfekte son olmayacak. Kampın etrafına barikat çekmemiz lazım."),
                L("", "Bana 10 odun ve 5 metal getir. Paletler, sac levhalar, ne bulursan."));
            Dlg("DLG_Mechanic_Waiting", null,
                L("", "10 odun, 5 metal. Sandıkları kurcala, devrilmiş arabaların sacları da işe yarar."));
            Dlg("DLG_Mechanic_TurnIn", new[] { "Al, hepsi burada.", "Henüz değil." },
                L("", "Malzemeleri getirdin mi?"));
            Dlg("DLG_Mechanic_Thanks", null,
                L("", "Bu iş görür. Çivim az ama tel ve vida idare eder."),
                L("", "Barikat yerlerini işaretleyeyim, sonra birlikte kurarız."));
            Dlg("DLG_Mechanic_Default", null,
                L("", "Barikat dediğin canlı bir şeydir; her gece biraz kırılır, her sabah biraz onarılır."),
                L("", "Hasar gören çite git, E'ye bas, onar. Malzeme DEPO sandığından gider."));
            Dlg("DLG_Mechanic_Walls", null,
                L("", "Barikat yerlerini işaretledim. Önce odununu ve metalini DEPO yazan sandığa bırak."),
                L("", "Sonra işaretli yerlerden birine gidip E'ye bas, 'İnşa Et' de. En az üç parça lazım."),
                L("", "Yanları unutma. Önü kapatıp yanı açık bırakırsan enfekteler dolaşıp içeri girer."),
                L("Sen", "Tamam, hemen başlıyorum."));
            Dlg("DLG_Mechanic_City", null,
                L("", "Barikat tuttu ama karnımız tok değil. Konserve bitti sayılır, su bidonları dipte."),
                L("", "Kuzey yolundaki devrilmiş otobüsü kenara çektim. Yol seni şehir merkezine indirir."),
                L("", "Marketin rafları yağmalanmış ama arka depoda su ve konserve kalmış olabilir. Selim de eczaneden bandaj ve sağlık kiti istiyor."),
                L("Sen", "Elimden geleni getireceğim."));
            Dlg("DLG_Mechanic_CityWaiting", null,
                L("", "Şehrin güneyinde eski bir depo ve polis merkezi var. İlk hafta ordu ikisini de mühürledi."),
                L("", "Sokakları biraz temizle, sonra gel bana neler gördüğünü anlat."));
            Dlg("DLG_Mechanic_CityReport", new[] { "Hepsini gördüm.", "Henüz değil." },
                L("", "Döndün! Şehir nasıl? Depoya ve polis merkezine girebildin mi?"));
            Dlg("DLG_Mechanic_CityThanks", null,
                L("", "Polis merkezinde mermi mi vardı? Al, bunları da ben biriktirmiştim, sende dursun."),
                L("", "Nuri Hoca batıdaki ormandan söz ediyordu. Kış gelmeden odun stoklamamız lazım."));
            Dlg("DLG_Mechanic_Forest", null,
                L("", "Batı yolu ormana çıkar. Kuru ağaçları kes, odunu DEPO sandığına bırak."),
                L("", "Balta işini çok kolaylaştırır. Atölye'de bir tane var, 3. seviyeye gelince sana veririm."));
            Dlg("DLG_Mechanic_Defense", null,
                L("", "Kamp büyüdükçe dikkat çekiyoruz. Jeneratörün sesi, ateşin ışığı... Geceleri sürü hâlinde geliyorlar."),
                L("", "Barikatları sağlam tut. Kapalı bir halka onları yavaşlatır ama kırmaya çalışırlar."),
                L("", "Ateşin yanına bir Atölye kurdum. Kazandığın altınla kendini ve silahlarını geliştirebilirsin."),
                L("Sen", "Bu gece hazır olacağım."));
            Dlg("DLG_Mechanic_Final", null,
                L("", "Deniz çevre yolundan döndü. Şimdiye kadar gördüğümüz en büyük sürü bu tarafa iniyor."),
                L("", "Bu gece gelecekler. Yirmiden fazla, hızlılar da aralarında."),
                L("", "Barikatları onar, Atölye'den ne alabiliyorsan al, şarjörlerini doldur. Kaçacak başka yerimiz yok."),
                L("Sen", "Burası bizim evimiz. Kimse onu elimizden alamayacak."));

            Dlg("DLG_Doctor_Default", null,
                L("", "Ben Selim. Salgın başladığında acil serviste nöbetteydim. Üç günde hastane düştü."),
                L("", "Isırık bulaşıcı; yaralanırsan hemen sar. Bandaj kanamayı durdurur, sağlık kiti seni ayağa kaldırır."),
                L("", "Eczaneye gidersen arka raflara bak. Bulduğun ilaçların birazını yaralılar için DEPO'ya bırak."));
            Dlg("DLG_YoungSurvivor_Default", null,
                L("", "Ben Deniz. Salgından önce şehirde kurye olarak çalışıyordum, her sokağı bilirim."),
                L("", "Marketin arka kapısı açık, eczane de köşede. Ama hızlı olanlarından sakın; koşarak bile zor kaçılır."),
                L("", "Haritaya bak: kırmızılar enfekteler, sarı kareler yollar. M'ye basarsan büyür."));

            AssetDatabase.SaveAssets();
            UpdatePackBuilder.Done($"Hikâye: {quests} görev, {dialogues} konuşma, {npcs} karakter güncellendi");
        }

        // ---------------- Yardımcılar ----------------

        private struct Line
        {
            public string speaker, text;
        }

        private static Line L(string speaker, string text) => new Line { speaker = speaker, text = text };

        private static void Npc(string id, string displayName, string role)
        {
            NPCData data = UpdatePackBuilder.FindAsset<NPCData>(n => n.NpcId == id);
            if (data == null) return;
            SerializedObject so = new SerializedObject(data);
            UpdatePackBuilder.P(so, "DisplayName").stringValue = displayName;
            UpdatePackBuilder.P(so, "Role").stringValue = role;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            npcs++;
        }

        private static void Quest(string id, string title, string description, params string[] objectives)
        {
            QuestData quest = UpdatePackBuilder.FindAsset<QuestData>(q => q.QuestId == id);
            if (quest == null)
            {
                Debug.Log($"[UpdatePackBuilder] Görev bulunamadı: {id} (o aşama kurulmamış olabilir)");
                return;
            }
            SerializedObject so = new SerializedObject(quest);
            UpdatePackBuilder.P(so, "Title").stringValue = title;
            UpdatePackBuilder.P(so, "Description").stringValue = description;
            SerializedProperty list = UpdatePackBuilder.P(so, "Objectives");
            for (int i = 0; i < objectives.Length && i < list.arraySize; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("description").stringValue = objectives[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(quest);
            quests++;
        }

        private static void Dlg(string assetName, string[] choiceTexts, params Line[] lines)
        {
            DialogueData dialogue = UpdatePackBuilder.FindAsset<DialogueData>(d => d.name == assetName);
            if (dialogue == null)
            {
                Debug.Log($"[UpdatePackBuilder] Konuşma bulunamadı: {assetName}");
                return;
            }
            SerializedObject so = new SerializedObject(dialogue);
            SerializedProperty lineList = UpdatePackBuilder.P(so, "Lines");
            lineList.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                SerializedProperty e = lineList.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("speaker").stringValue = lines[i].speaker;
                e.FindPropertyRelative("text").stringValue = lines[i].text;
            }
            if (choiceTexts != null)
            {
                SerializedProperty choices = UpdatePackBuilder.P(so, "Choices");
                for (int i = 0; i < choiceTexts.Length && i < choices.arraySize; i++)
                {
                    choices.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue = choiceTexts[i];
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dialogue);
            dialogues++;
        }
    }
}
