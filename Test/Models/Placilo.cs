using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    public enum StatusPlacila
    {
        Uspesno = 0,
        Zavrnjeno = 1,
        Vrnjeno = 2
    }

    // Spletno plačilo rezervacije (US-29). Številke kartice in varnostne kode ne hranimo.
    public class Placilo
    {
        public int Id { get; set; }

        // Rezervacija plačila (null, če je izbrisana – plačilo ostane kot evidenca).
        public int? RezervacijaId { get; set; }

        public Rezervacija? Rezervacija { get; set; }

        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        public decimal Znesek { get; set; }

        public StatusPlacila Status { get; set; }

        // Npr. "Visa •••• 4242".
        [Required]
        [StringLength(40)]
        public string Kartica { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Referenca { get; set; } = string.Empty;

        // Razlog zavrnitve pri neuspešnem plačilu.
        [StringLength(200)]
        public string? Napaka { get; set; }

        // Lokalni (slovenski) čas plačila.
        public DateTime Ustvarjeno { get; set; }
    }

    public static class StatusPlacilaExtensions
    {
        public static string Opis(this StatusPlacila status) => status switch
        {
            StatusPlacila.Uspesno => "Plačano",
            StatusPlacila.Zavrnjeno => "Zavrnjeno",
            _ => "Vrnjeno"
        };
    }
}
