using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Zapis revizijske sledi: kdo, kdaj in katero spremembo je izvedel (US-41).
    public class ZapisDnevnika
    {
        public int Id { get; set; }

        public DateTime Cas { get; set; }

        // Prazno za neprijavljene uporabnike (npr. registracija ali prijava).
        public string? UporabnikId { get; set; }

        [Required]
        [StringLength(256)]
        public string Uporabnik { get; set; } = string.Empty;

        [Required]
        [StringLength(10)]
        public string Metoda { get; set; } = string.Empty;

        [Required]
        [StringLength(300)]
        public string Pot { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Akcija { get; set; } = string.Empty;

        // Statusna koda odgovora (2xx/3xx uspešno, 4xx/5xx neuspešno).
        public int Status { get; set; }
    }
}
