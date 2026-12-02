using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    /// <summary>
    /// Rezervacija termina v športnem prostoru (osnova za US-11 do US-19).
    /// </summary>
    public class Rezervacija
    {
        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        /// <summary>
        /// Id prijavljenega uporabnika, ki je ustvaril rezervacijo.
        /// </summary>
        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        [Display(Name = "Začetek")]
        public DateTime Zacetek { get; set; }

        [Display(Name = "Konec")]
        public DateTime Konec { get; set; }

        [Display(Name = "Status")]
        public StatusRezervacije Status { get; set; } = StatusRezervacije.NeObdelana;

        [Display(Name = "Ustvarjeno")]
        public DateTime Ustvarjeno { get; set; } = DateTime.UtcNow;
    }
}
