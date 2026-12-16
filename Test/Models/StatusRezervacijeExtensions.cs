namespace Test.Models
{
    public static class StatusRezervacijeExtensions
    {
        // Besedilo statusa, kot ga vidi uporabnik.
        public static string Opis(this StatusRezervacije status) => status switch
        {
            StatusRezervacije.NeObdelana => "Čaka na potrditev",
            StatusRezervacije.Potrjena => "Potrjena",
            StatusRezervacije.Zavrnjena => "Zavrnjena",
            StatusRezervacije.Preklicana => "Preklicana",
            _ => status.ToString()
        };

        // Bootstrap razred značke za prikaz statusa.
        public static string BarvaZnacke(this StatusRezervacije status) => status switch
        {
            StatusRezervacije.NeObdelana => "text-bg-warning",
            StatusRezervacije.Potrjena => "text-bg-success",
            StatusRezervacije.Zavrnjena => "text-bg-danger",
            _ => "text-bg-secondary"
        };
    }
}
