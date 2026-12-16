using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Fotografija prostora, shranjena v bazi (US-08).
    public class SlikaProstora
    {
        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        // Izvirno ime datoteke (brez poti).
        [Required]
        [StringLength(200)]
        public string Ime { get; set; } = string.Empty;

        // Vrsta vsebine (npr. image/jpeg), ugotovljena iz bajtov datoteke.
        [Required]
        [StringLength(50)]
        public string VrstaVsebine { get; set; } = string.Empty;

        [Required]
        public byte[] Vsebina { get; set; } = [];

        public DateTime Dodano { get; set; }
    }
}
