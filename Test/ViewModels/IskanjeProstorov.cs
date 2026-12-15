using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Način razvrščanja rezultatov iskanja.
    /// </summary>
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

    /// <summary>
    /// Iskalni pogoji, ki jih uporabnik vnese na strani s seznamom prostorov
    /// (US-06 iskanje po lokaciji in nazivu, US-07 filtriranje).
    /// </summary>
    public class IskanjeProstorov
    {
        /// <summary>
        /// Prosto besedilo – išče po nazivu, naslovu in mestu.
        /// </summary>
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

        /// <summary>
        /// Dan, na katerega mora imeti prostor prost vsaj en termin (US-07, filter po razpoložljivosti).
        /// </summary>
        [Display(Name = "Prost na dan")]
        public DateOnly? ProstDne { get; set; }

        /// <summary>
        /// Ura začetka termina, ki mora biti prost. Brez dneva velja za danes.
        /// </summary>
        [Range(0, 23, ErrorMessage = "Ura mora biti med 0 in 23.")]
        [Display(Name = "Ob uri")]
        public int? ProstOb { get; set; }

        [Display(Name = "Razvrsti po")]
        public RazvrstiPo Razvrsti { get; set; } = RazvrstiPo.Naziv;

        /// <summary>
        /// Ali je uporabnik nastavil vsaj en pogoj (za prikaz gumba "Počisti").
        /// </summary>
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
