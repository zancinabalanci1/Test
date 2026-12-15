using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    /// <summary>
    /// Fotografija športnega prostora, ki jo naloži upravljalec (US-08).
    /// Hranimo jo v bazi, da deluje tudi na Azure brez dodatne shrambe.
    /// </summary>
    public class SlikaProstora
    {
        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        /// <summary>
        /// Izvirno ime datoteke (brez poti).
        /// </summary>
        [Required]
        [StringLength(200)]
        public string Ime { get; set; } = string.Empty;

        /// <summary>
        /// Vrsta vsebine (npr. image/jpeg), ugotovljena iz vsebine datoteke in ne iz končnice.
        /// </summary>
        [Required]
        [StringLength(50)]
        public string VrstaVsebine { get; set; } = string.Empty;

        [Required]
        public byte[] Vsebina { get; set; } = [];

        public DateTime Dodano { get; set; }
    }
}
