using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Ročni vnos rezervacije s strani upravljalca (US-25).
    public class RocniVnosPodatki
    {
        [Required(ErrorMessage = "Izberite športni prostor.")]
        [Display(Name = "Športni prostor")]
        public int? ProstorId { get; set; }

        [Required(ErrorMessage = "Izberite datum in uro začetka.")]
        [Display(Name = "Začetek")]
        public DateTime? Zacetek { get; set; }

        [Range(1, 12, ErrorMessage = "Trajanje mora biti med 1 in 12 ur.")]
        [Display(Name = "Trajanje (ure)")]
        public int TrajanjeUr { get; set; } = 1;

        [EmailAddress(ErrorMessage = "Vnesite veljaven e-poštni naslov.")]
        [StringLength(256)]
        [Display(Name = "E-pošta registriranega uporabnika")]
        public string? Email { get; set; }

        [StringLength(100, ErrorMessage = "Ime stranke je lahko dolgo največ 100 znakov.")]
        [Display(Name = "Ime stranke")]
        public string? Stranka { get; set; }

        [StringLength(100, ErrorMessage = "Kontakt je lahko dolg največ 100 znakov.")]
        [Display(Name = "Telefon ali e-pošta stranke")]
        public string? Kontakt { get; set; }

        [StringLength(300, ErrorMessage = "Opomba je lahko dolga največ 300 znakov.")]
        [Display(Name = "Opomba")]
        public string? Opomba { get; set; }
    }

    public record RocnaRezervacijaDto(
        int Id, int ProstorId, string Prostor, DateTime Zacetek, DateTime Konec, StatusRezervacije Status,
        decimal Cena, string Stranka, string? Kontakt, bool Registriran, string? Opomba);

    public class RocniVnosViewModel
    {
        public IReadOnlyList<SportniProstor> Prostori { get; set; } = [];

        public RocniVnosPodatki Vnos { get; set; } = new();
    }
}
