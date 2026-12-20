namespace Core.Models.Merchant
{
    public class StoreSettingsModel
    {
        // null = the default cover
        public string? HeroImageUrl { get; set; }

        // What a cover image must be (shown in the upload form, checked by the server)
        public int HeroMinWidth { get; set; }
        public int HeroMinHeight { get; set; }
        public int HeroRecommendedWidth { get; set; }
        public int HeroRecommendedHeight { get; set; }
    }
}
