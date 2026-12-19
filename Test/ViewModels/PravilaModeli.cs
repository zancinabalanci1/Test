using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Pravila uporabe prostora iz obrazca ali JSON telesa (US-36).
    public class PravilaPodatki
    {
        [StringLength(2000, ErrorMessage = "Pravila uporabe so lahko dolga največ 2000 znakov.")]
        [Display(Name = "Pravila uporabe")]
        public string? PravilaUporabe { get; set; }

        [StringLength(1000, ErrorMessage = "Pomembne informacije so lahko dolge največ 1000 znakov.")]
        [Display(Name = "Pomembne informacije (vhod, parkiranje, kontakt …)")]
        public string? PomembneInformacije { get; set; }

        public static PravilaPodatki Iz(SportniProstor prostor) => new()
        {
            PravilaUporabe = prostor.PravilaUporabe,
            PomembneInformacije = prostor.PomembneInformacije
        };
    }

    public record PravilaDto(int ProstorId, string Prostor, string? PravilaUporabe, string? PomembneInformacije, DateTime? Posodobljeno)
    {
        public static PravilaDto Iz(SportniProstor p) =>
            new(p.Id, p.Naziv, p.PravilaUporabe, p.PomembneInformacije, p.PravilaPosodobljena);
    }

    public class PravilaViewModel
    {
        public SportniProstor Prostor { get; set; } = null!;

        public PravilaPodatki Pravila { get; set; } = new();
    }
}
