using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    /// <summary>
    /// Vrste obvestil, ki jih uporabnik prejme o svojih rezervacijah (US-16).
    /// </summary>
    public enum VrstaObvestila
    {
        Oddana,
        Potrjena,
        Zavrnjena,
        Preklicana,
        Opomnik
    }

    /// <summary>
    /// Obvestilo ali opomnik za uporabnika o njegovi rezervaciji (US-16).
    /// </summary>
    public class Obvestilo
    {
        public int Id { get; set; }

        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        /// <summary>
        /// Rezervacija, na katero se obvestilo nanaša. Če je rezervacija izbrisana, obvestilo ostane.
        /// </summary>
        public int? RezervacijaId { get; set; }

        public Rezervacija? Rezervacija { get; set; }

        public VrstaObvestila Vrsta { get; set; }

        [Required]
        [StringLength(100)]
        public string Naslov { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string Besedilo { get; set; } = string.Empty;

        /// <summary>
        /// Lokalni (slovenski) čas nastanka – tako kot termini rezervacij.
        /// </summary>
        public DateTime Ustvarjeno { get; set; }

        public bool Prebrano { get; set; }
    }
}
