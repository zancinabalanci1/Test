namespace Test.Models
{
    // Uporabnik čaka na zaseden termin prostora (US-17).
    public class CakalnaLista
    {
        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        public string UporabnikId { get; set; } = string.Empty;

        public DateTime Zacetek { get; set; }

        public DateTime Konec { get; set; }

        // Lokalni čas prijave; določa vrstni red na čakalni listi.
        public DateTime Prijavljeno { get; set; }

        // Kdaj smo uporabnika obvestili, da se je termin sprostil.
        public DateTime? Obvescen { get; set; }
    }
}
