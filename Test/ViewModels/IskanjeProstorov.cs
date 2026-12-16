using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Način razvrščanja rezultatov iskanja.
    public enum RazvrstiPo
    {
        [Display(Name = "Nazivu (A–Ž)")]
        Naziv = 0,

        [Display(Name = "Ceni (najprej najcenejši)")]
        CenaNarascajoce = 1,

        [Display(Name = "Ceni (najprej najdražji)")]
        CenaPadajoce = 2,

        [Display(Name = "Kapaciteti (največji najprej)")]
        Kapaciteta = 3
    }

    // Iskalni pogoji na seznamu prostorov (US-06, US-07).
    public class IskanjeProstorov
    {
        // Prosto besedilo – išče po nazivu, naslovu in mestu.
        [Display(Name = "Naziv ali lokacija")]
        public string? Iskanje { get; set; }

        [Display(Name = "Mesto")]
        public string? Mesto { get; set; }

        [Display(Name = "Vrsta prostora")]
        public TipProstora? Tip { get; set; }

        [Display(Name = "Največja cena na uro (€)")]
        public decimal? MaxCena { get; set; }

        [Display(Name = "Najmanj oseb")]
        public int? MinKapaciteta { get; set; }

        // Dan s prostim terminom (US-07).
        [Display(Name = "Prost na dan")]
        public DateOnly? ProstDne { get; set; }

        // Ura začetka termina, ki mora biti prost. Brez dneva velja za danes.
        [Range(0, 23, ErrorMessage = "Ura mora biti med 0 in 23.")]
        [Display(Name = "Ob uri")]
        public int? ProstOb { get; set; }

        [Display(Name = "Razvrsti po")]
        public RazvrstiPo Razvrsti { get; set; } = RazvrstiPo.Naziv;

        // Ali je uporabnik nastavil vsaj en pogoj (za prikaz gumba "Počisti").
        public bool ImaPogoje =>
            !string.IsNullOrWhiteSpace(Iskanje) ||
            !string.IsNullOrWhiteSpace(Mesto) ||
            Tip.HasValue ||
            MaxCena.HasValue ||
            MinKapaciteta.HasValue ||
            ProstDne.HasValue ||
            ProstOb.HasValue;
    }
}
