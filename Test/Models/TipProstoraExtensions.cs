namespace Test.Models
{
    public static class TipProstoraExtensions
    {
        /// <summary>
        /// Vrne CSS razred ikone (Bootstrap Icons), ki ponazarja vrsto prostora.
        /// </summary>
        public static string Ikona(this TipProstora tip) => tip switch
        {
            TipProstora.Telovadnica => "bi-house-door",
            TipProstora.SportnaDvorana => "bi-building",
            TipProstora.NogometnoIgrisce => "bi-dribbble",
            TipProstora.KosarkarskoIgrisce => "bi-dribbble",
            TipProstora.TeniskoIgrisce => "bi-circle",
            TipProstora.OdbojkarskoIgrisce => "bi-sun",
            TipProstora.Fitnes => "bi-heart-pulse",
            TipProstora.Bazen => "bi-water",
            _ => "bi-geo-alt"
        };
    }
}
