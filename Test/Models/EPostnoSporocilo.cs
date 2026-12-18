using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Poslano e-poštno sporočilo o rezervaciji (US-33); hranimo ga kot dokazilo v nabiralniku.
    public class EPostnoSporocilo
    {
        public int Id { get; set; }

        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        [Required]
        [StringLength(256)]
        public string Prejemnik { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string Zadeva { get; set; } = string.Empty;

        [Required]
        [StringLength(4000)]
        public string Besedilo { get; set; } = string.Empty;

        // Lokalni (slovenski) čas pošiljanja.
        public DateTime Poslano { get; set; }

        // Rezervacija sporočila (null, če je izbrisana).
        public int? RezervacijaId { get; set; }

        public Rezervacija? Rezervacija { get; set; }
    }
}
