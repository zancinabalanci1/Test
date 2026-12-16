using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Vrsta športnega prostora (uporablja se pri filtriranju – US-07).
    public enum TipProstora
    {
        [Display(Name = "Telovadnica")]
        Telovadnica = 0,

        [Display(Name = "Športna dvorana")]
        SportnaDvorana = 1,

        [Display(Name = "Nogometno igrišče")]
        NogometnoIgrisce = 2,

        [Display(Name = "Košarkarsko igrišče")]
        KosarkarskoIgrisce = 3,

        [Display(Name = "Teniško igrišče")]
        TeniskoIgrisce = 4,

        [Display(Name = "Odbojkarsko igrišče")]
        OdbojkarskoIgrisce = 5,

        [Display(Name = "Fitnes")]
        Fitnes = 6,

        [Display(Name = "Bazen")]
        Bazen = 7
    }
}
