namespace Test.Models
{
    // Uporabniške vloge v sistemu (US-03).
    public static class Vloge
    {
        public const string Uporabnik = "Uporabnik";
        public const string Upravljalec = "Upravljalec";
        public const string Administrator = "Administrator";

        // Vse vloge, urejene od najmanj do največ pravic.
        public static readonly IReadOnlyList<string> Vse = [Uporabnik, Upravljalec, Administrator];

        // Bootstrap razred za značko vloge v seznamu in podrobnostih uporabnika.
        public static string BarvaZnacke(string vloga) => vloga switch
        {
            Administrator => "text-bg-danger",
            Upravljalec => "text-bg-warning",
            Uporabnik => "text-bg-primary",
            _ => "text-bg-light border"
        };
    }
}
