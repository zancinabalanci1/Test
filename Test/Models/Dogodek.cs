using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Javni športni dogodek, ki ga organizator objavi in na katerega se prijavijo udeleženci (US-37).
    public class Dogodek
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Naziv { get; set; } = string.Empty;

        [Required]
        [StringLength(2000)]
        public string Opis { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string Lokacija { get; set; } = string.Empty;

        public DateTime Zacetek { get; set; }

        // Prazno pomeni brez omejitve števila udeležencev.
        public int? NajvecUdelezencev { get; set; }

        [Required]
        public string OrganizatorId { get; set; } = string.Empty;

        public DateTime Ustvarjen { get; set; }

        // Dokler dogodek ni objavljen, ga vidi samo organizator (osnutek).
        public DateTime? Objavljen { get; set; }

        public List<PrijavaNaDogodek> Prijave { get; set; } = [];
    }

    public class PrijavaNaDogodek
    {
        public int Id { get; set; }

        public int DogodekId { get; set; }

        public Dogodek? Dogodek { get; set; }

        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        public DateTime Prijavljeno { get; set; }
    }
}
