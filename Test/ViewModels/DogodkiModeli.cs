using System.ComponentModel.DataAnnotations;

namespace Test.ViewModels
{
    // Podatki novega javnega dogodka (US-37).
    public class DogodekPodatki
    {
        [Required(ErrorMessage = "Vnesite naziv dogodka.")]
        [StringLength(100, ErrorMessage = "Naziv je lahko dolg največ 100 znakov.")]
        [Display(Name = "Naziv")]
        public string? Naziv { get; set; }

        [Required(ErrorMessage = "Vnesite opis dogodka.")]
        [StringLength(2000, ErrorMessage = "Opis je lahko dolg največ 2000 znakov.")]
        [Display(Name = "Opis")]
        public string? Opis { get; set; }

        [Required(ErrorMessage = "Vnesite lokacijo dogodka.")]
        [StringLength(200, ErrorMessage = "Lokacija je lahko dolga največ 200 znakov.")]
        [Display(Name = "Lokacija")]
        public string? Lokacija { get; set; }

        [Required(ErrorMessage = "Vnesite datum in uro začetka.")]
        [Display(Name = "Začetek")]
        public DateTime? Zacetek { get; set; }

        [Range(1, 10000, ErrorMessage = "Največje število udeležencev mora biti med 1 in 10000.")]
        [Display(Name = "Največ udeležencev")]
        public int? NajvecUdelezencev { get; set; }

        // Ali naj bo dogodek objavljen takoj; sicer ostane osnutek.
        [Display(Name = "Objavi takoj")]
        public bool Objavi { get; set; }
    }

    public record DogodekDto(
        int Id,
        string Naziv,
        string Opis,
        string Lokacija,
        DateTime Zacetek,
        int? NajvecUdelezencev,
        int Prijavljenih,
        int? ProstihMest,
        bool Objavljen,
        string Organizator,
        bool SemOrganizator,
        bool SemPrijavljen);

    public record UdelezenecDto(string Ime, string? Email, DateTime Prijavljeno);

    public class DogodekViewModel
    {
        public required DogodekDto Dogodek { get; init; }

        // Seznam prijavljenih vidita samo organizator in administrator.
        public IReadOnlyList<UdelezenecDto>? Udelezenci { get; init; }
    }
}
