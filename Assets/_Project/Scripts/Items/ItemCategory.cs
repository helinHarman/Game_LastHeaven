namespace LastHaven.Items
{
    /// <summary>Eşya kategorileri. Envanter ekranındaki filtre sekmeleri bunlara göre çalışır.</summary>
    public enum ItemCategory
    {
        Food,
        Water,
        Medical,
        Material,
        Ammo,
        Weapon,
        Misc
    }

    public static class ItemCategoryNames
    {
        public static string ToDisplayName(this ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Food: return "Yiyecek";
                case ItemCategory.Water: return "İçecek";
                case ItemCategory.Medical: return "Tıbbi";
                case ItemCategory.Material: return "Malzeme";
                case ItemCategory.Ammo: return "Mühimmat";
                case ItemCategory.Weapon: return "Silah";
                default: return "Diğer";
            }
        }
    }
}
