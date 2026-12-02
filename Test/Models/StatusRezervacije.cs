using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    /// <summary>
    /// Stanje rezervacije (US-10).
    /// </summary>
    public enum StatusRezervacije
    {
        [Display(Name = "Ni obdelana")]
        NeObdelana = 0,

        [Display(Name = "Potrjena")]
        Potrjena = 1,

        [Display(Name = "Zavrnjena")]
        Zavrnjena = 2,

        [Display(Name = "Preklicana")]
        Preklicana = 3
    }
}
