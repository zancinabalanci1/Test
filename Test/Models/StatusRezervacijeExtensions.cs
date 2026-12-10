namespace Test.Models
{
    public static class StatusRezervacijeExtensions
    {
        /// <summary>
        /// Besedilo statusa, kot ga vidi uporabnik.
        /// </summary>
        public static string Opis(this StatusRezervacije status) => status switch
        {
            StatusRezervacije.NeObdelana => "Čaka na potrditev",
            StatusRezervacije.Potrjena => "Potrjena",
            StatusRezervacije.Zavrnjena => "Zavrnjena",
            StatusRezervacije.Preklicana => "Preklicana",
            _ => status.ToString()
        };

        /// <summary>
        /// Bootstrap razred značke za prikaz statusa.
        /// </summary>
        public static string BarvaZnacke(this StatusRezervacije status) => status switch
        {
            StatusRezervacije.NeObdelana => "text-bg-warning",
            StatusRezervacije.Potrjena => "text-bg-success",
            StatusRezervacije.Zavrnjena => "text-bg-danger",
            _ => "text-bg-secondary"
        };
    }
}
