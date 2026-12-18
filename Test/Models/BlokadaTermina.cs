using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Čas, ko je prostor zaprt za rezervacije, npr. vzdrževanje (US-26).
    public class BlokadaTermina
    {
        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        [Display(Name = "Od")]
        public DateTime Zacetek { get; set; }

        [Display(Name = "Do")]
        public DateTime Konec { get; set; }

        [Required]
        [StringLength(200)]
        [Display(Name = "Razlog")]
        public string Razlog { get; set; } = string.Empty;

        // Id upravljalca, ki je blokiral termin.
        public string UstvarilId { get; set; } = string.Empty;

        public DateTime Ustvarjeno { get; set; }
    }
}
