using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Ocena in mnenje uporabnika o športnem prostoru po uporabi (US-34).
    public class Ocena
    {
        public const int Najmanj = 1;
        public const int Najvec = 5;

        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        // Ocena na lestvici od 1 do 5.
        [Range(Najmanj, Najvec)]
        public int Vrednost { get; set; }

        [StringLength(1000)]
        public string? Mnenje { get; set; }

        // Lokalni (slovenski) čas zadnje oddaje.
        public DateTime Oddano { get; set; }
    }
}
