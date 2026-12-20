using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Vrste obvestil, ki jih uporabnik prejme o svojih rezervacijah (US-16).
    public enum VrstaObvestila
    {
        Oddana,
        Potrjena,
        Zavrnjena,
        Preklicana,
        Opomnik,
        // Termin s čakalne liste je spet prost (US-17).
        TerminSproscen
    }

    // Obvestilo ali opomnik za uporabnika o njegovi rezervaciji (US-16).
    public class Obvestilo
    {
        public int Id { get; set; }

        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        // Rezervacija obvestila (null, če je izbrisana).
        public int? RezervacijaId { get; set; }

        public Rezervacija? Rezervacija { get; set; }

        public VrstaObvestila Vrsta { get; set; }

        [Required]
        [StringLength(100)]
        public string Naslov { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string Besedilo { get; set; } = string.Empty;

        // Lokalni (slovenski) čas nastanka – tako kot termini rezervacij.
        public DateTime Ustvarjeno { get; set; }

        public bool Prebrano { get; set; }
    }
}
