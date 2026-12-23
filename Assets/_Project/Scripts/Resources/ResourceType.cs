namespace LastHaven.ResourceManagement
{
    /// <summary>
    /// Kasaba stoklarına aktarılabilen kaynak türleri (GDD bölüm 10).
    /// Bir eşyanın hangi kaynağa sayılacağını ItemData belirler (ör. Konserve = 1 Yiyecek).
    /// Phase 6'daki SettlementStorage bu türleri kullanacak.
    ///
    /// Not: Namespace "ResourceManagement", Unity'nin kendi "Resources" sınıfıyla karışmasın diye.
    /// </summary>
    public enum ResourceType
    {
        None,
        Food,
        Water,
        Medicine,
        Wood,
        Metal,
        Ammunition
    }

    public static class ResourceTypeNames
    {
        public static string ToDisplayName(this ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Food: return "Yiyecek";
                case ResourceType.Water: return "Su";
                case ResourceType.Medicine: return "İlaç";
                case ResourceType.Wood: return "Odun";
                case ResourceType.Metal: return "Metal";
                case ResourceType.Ammunition: return "Mühimmat";
                default: return "-";
            }
        }
    }
}
