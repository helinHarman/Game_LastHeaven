namespace LastHaven.UI
{
    /// <summary>
    /// "Nasıl Oynanır" penceresinin bütün yazıları ve resim adları. Çizim işi HowToPlayPanel'de.
    ///
    /// Bir metni değiştirmek için sadece bu dosyayı düzenle. Resimler Sprites/Resources/HowToPlay klasöründedir;
    /// buradaki adlar o klasördeki dosya adlarıdır (uzantısız).
    ///
    /// Dikkat: Sayılar buraya elle yazıldı, oyundaki veriden okunmaz. Bir zombinin, silahın ya da binanın
    /// ScriptableObject'indeki değeri değiştirirsen buradaki karşılığını da güncelle.
    /// </summary>
    public static class HowToPlayContent
    {
        public struct Step { public string Picture, Title, Text; }

        public struct Zombie
        {
            public string Id, Name, Tagline, Tips;
            public float Health, Speed, Damage, Sight;
            public int Xp, Gold;
        }

        public struct Area
        {
            public string Picture, Name, HowToReach, Text;
            public int Danger; // 0-3
            public string FindTitle;
            public (string icon, string label)[] Finds;
        }

        /// <summary>Resimli küçük kart: bina, kişi, silah ve eşya için ortak.</summary>
        public struct Card
        {
            public string Picture, Name, Text;
            public int Wood, Metal;  // Binalar: ilk kurulum bedeli
            public int Level;        // Silahlar ve binalar: gereken oyuncu seviyesi (0 = yazılmaz)
            public float Damage;     // Silahlar (0 = çubuk yok)
        }

        // Çubukların dolu sayıldığı değerler (en yüksek zombi/silah biraz altında kalsın).
        public const float MaxHealth = 70f, MaxSpeed = 5f, MaxDamage = 12f, MaxSight = 10f, MaxWeaponDamage = 70f;

        public const string Goal =
            "Salgının 41. günü. Kasabada hayatta kalan dört kişinin umudu sensin.\n" +
            "Kampı ayakta tut, görevleri tamamla ve Son Savunma'yı kazan.";

        public static readonly Step[] Loop =
        {
            new Step { Picture = "loop_gather", Title = "Gündüz topla", Text = "Şehri ve ormanı ara, ağaç kes. Odun, metal, yiyecek ve cephane bul." },
            new Step { Picture = "loop_build", Title = "Kasabayı kur", Text = "İnşa noktalarında duvar ve yapı kur. Atölye'de altınla güçlen." },
            new Step { Picture = "loop_feed", Title = "Halkı doyur", Text = "ERZAK sandığına yiyecek bırak. Dört kişi her gün dört yiyecek tüketir." },
            new Step { Picture = "loop_night", Title = "Gece savun", Text = "Hava kararınca zombiler kasabaya saldırır. Duvarların arkasında dalgayı püskürt." }
        };

        public static readonly (string title, string text)[] Rules =
        {
            ("Nasıl kazanırım?", "Kasabalılarla konuşup görevleri sırayla bitir. Son görev Son Savunma'dır: büyük sürüyü durdurursan kasaba kurtulur."),
            ("Nasıl kaybederim?", "Canın biterse ya da kasabanın morali sıfıra inerse oyun biter. Halk üst üste aç kalırsa moral düşer."),
            ("Nasıl güçlenirim?", "Zombi öldürdükçe deneyim ve altın kazanırsın. Seviye atladıkça yeni silahlar ve yapılar açılır.")
        };

        public static readonly Zombie[] Zombies =
        {
            new Zombie
            {
                Id = "normal", Name = "Zombi", Tagline = "Yavaş ama kalabalık gelir",
                Health = 60f, Speed = 2.6f, Damage = 10f, Sight = 6f, Xp = 20, Gold = 5,
                Tips = "Yavaştır, yürüyerek bile kaçabilirsin.\nVur, bir adım geri çekil, tekrar vur.\nEtrafını sarmalarına izin verme."
            },
            new Zombie
            {
                Id = "fast", Name = "Hızlı Zombi", Tagline = "Az canlı, çok çevik",
                Health = 40f, Speed = 4.2f, Damage = 8f, Sight = 9f, Xp = 30, Gold = 8,
                Tips = "Yürüyerek kaçamazsın, koşman gerekir.\nUzaktan fark eder; önce onu indir.\nKalas onu savurur, zaman kazanırsın."
            },
            new Zombie
            {
                Id = "spitter", Name = "Tükürücü", Tagline = "Uzaktan asit tükürür",
                Health = 45f, Speed = 2.4f, Damage = 8f, Sight = 8f, Xp = 35, Gold = 10,
                Tips = "Duvar arkasına saklan, asit geçemez.\nYaklaşırsan geri çekilir; köşeye sıkıştır.\nYaralanınca kaçar, tabancayla bitir."
            }
        };

        public static readonly Area[] Areas =
        {
            new Area
            {
                Picture = "area_town", Name = "Kasaba", HowToReach = "Başlangıç noktan ve evin",
                Text = "Kamp ateşi, Atölye, sandıklar ve inşa noktaları burada. Gündüz daha sakindir, gece dalgalar buraya gelir.",
                Danger = 1, FindTitle = "Burada yaparsın",
                Finds = new[] { ("bld_storage", "İnşa"), ("workshop", "Atölye"), ("supply_crate", "DEPO"), ("food_crate", "ERZAK"), ("npc_nuri", "Görev") }
            },
            new Area
            {
                Picture = "area_city", Name = "Ölü Şehir", HowToReach = "Kuzey yolu, ilk savunmadan sonra açılır",
                Text = "Market, eczane, depo ve polis merkezini ara. Raflar birkaç günde yeniden dolar. Sokaklar zombi kaynar.",
                Danger = 2, FindTitle = "Burada bulursun",
                Finds = new[] { ("icon_canned_food", "Yiyecek"), ("icon_water", "Su"), ("icon_medkit", "Sağlık"), ("icon_metal", "Metal"), ("icon_wood", "Odun"), ("icon_pistol_ammo", "Mermi") }
            },
            new Area
            {
                Picture = "area_forest", Name = "Orman", HowToReach = "Batı yolu, şehir görevlerinden sonra açılır",
                Text = "Ağaçları kes, odun yığınlarını ve şifalı çalıları topla. Avcı Kulübesi'ne uğra. En kalabalık gruplar burada.",
                Danger = 3, FindTitle = "Burada bulursun",
                Finds = new[] { ("icon_wood", "Odun"), ("icon_medicine", "İlaç"), ("icon_bandage", "Bandaj"), ("icon_canned_food", "Yiyecek"), ("icon_water", "Su"), ("icon_pistol_ammo", "Mermi") }
            }
        };

        public static readonly Card[] Buildings =
        {
            new Card { Picture = "bld_wall", Name = "Savunma Duvarı", Wood = 4, Text = "Zombileri durdurur. Beş seviyeye kadar güçlenir." },
            new Card { Picture = "bld_storage", Name = "Depo", Wood = 10, Text = "Kasabanın daha çok malzeme saklamasını sağlar." },
            new Card { Picture = "bld_garden", Name = "Bostan", Wood = 6, Text = "Her gün yiyecek üretir, halkı doyurmanı kolaylaştırır." },
            new Card { Picture = "bld_medical", Name = "Revir", Wood = 8, Metal = 2, Level = 2, Text = "1 ilaç karşılığında canını yeniler." },
            new Card { Picture = "bld_armory", Name = "Cephanelik", Wood = 6, Metal = 8, Level = 3, Text = "Metalden tabanca mermisi üretir." }
        };

        public static readonly Card[] Town =
        {
            new Card { Picture = "npc_nuri", Name = "Nuri Hoca", Text = "Emekli tarih öğretmeni. İlk görevini o verir." },
            new Card { Picture = "npc_kemal", Name = "Kemal Usta", Text = "Tamirci. Barikatların ve Atölye'nin ustası." },
            new Card { Picture = "npc_selim", Name = "Dr. Selim", Text = "Kasabanın tek hekimi. İlaç ve bandaj bekler." },
            new Card { Picture = "npc_deniz", Name = "Deniz", Text = "17 yaşında. Şehrin sokaklarını ezbere bilir." },
            new Card { Picture = "workshop", Name = "Atölye", Text = "Altınla geliştirme, silah ve eşya satın alırsın." },
            new Card { Picture = "food_crate", Name = "Sandıklar", Text = "ERZAK halkı doyurur, DEPO inşaat malzemesi tutar." }
        };

        public static readonly Card[] Weapons =
        {
            new Card { Picture = "icon_fists", Name = "Yumruk", Level = 1, Damage = 10f, Text = "Hep yanında. Son çare." },
            new Card { Picture = "icon_plank", Name = "Kalas", Level = 1, Damage = 20f, Text = "Zombiyi geriye savurur." },
            new Card { Picture = "icon_pipe", Name = "Demir Boru", Level = 2, Damage = 25f, Text = "Güvenilir yakın dövüş." },
            new Card { Picture = "icon_pistol", Name = "Tabanca", Level = 3, Damage = 20f, Text = "Uzaktan vurur. Şarjörü 12 mermi." },
            new Card { Picture = "icon_axe", Name = "Balta", Level = 3, Damage = 40f, Text = "Güçlü. Ağacı 2 vuruşta keser." },
            new Card { Picture = "icon_hunting_rifle", Name = "Av Tüfeği", Level = 4, Damage = 70f, Text = "En güçlü silah. 2 fişek alır." }
        };

        public static readonly Card[] Items =
        {
            new Card { Picture = "icon_wood", Name = "Odun", Text = "İnşaatın temeli" },
            new Card { Picture = "icon_metal", Name = "Metal Hurda", Text = "Yapı ve mermi için" },
            new Card { Picture = "icon_canned_food", Name = "Konserve", Text = "Açlığı iyi doyurur" },
            new Card { Picture = "icon_potato", Name = "Patates", Text = "Az doyurur" },
            new Card { Picture = "icon_water", Name = "Su Şişesi", Text = "Dayanıklılık verir" },
            new Card { Picture = "icon_bandage", Name = "Bandaj", Text = "+20 can" },
            new Card { Picture = "icon_medicine", Name = "İlaç", Text = "+50 can" },
            new Card { Picture = "icon_medkit", Name = "Sağlık Kiti", Text = "+75 can" },
            new Card { Picture = "icon_pistol_ammo", Name = "Mermi", Text = "Tabanca için" },
            new Card { Picture = "icon_rifle_ammo", Name = "Tüfek Fişeği", Text = "Av tüfeği için" }
        };
    }
}
