namespace Test.Models
{
    /// <summary>
    /// Uporabniške vloge v sistemu (US-03).
    /// </summary>
    public static class Vloge
    {
        public const string Uporabnik = "Uporabnik";
        public const string Upravljalec = "Upravljalec";
        public const string Administrator = "Administrator";

        public static readonly IReadOnlyList<string> Vse = [Uporabnik, Upravljalec, Administrator];
    }
}
