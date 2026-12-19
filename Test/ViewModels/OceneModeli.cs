using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Ocena iz obrazca ali API-ja (US-34).
    public class OcenaPodatki
    {
        [Range(Ocena.Najmanj, Ocena.Najvec, ErrorMessage = "Ocena mora biti od 1 do 5.")]
        [Display(Name = "Ocena")]
        public int Vrednost { get; set; }

        [StringLength(1000, ErrorMessage = "Mnenje je lahko dolgo največ 1000 znakov.")]
        [Display(Name = "Mnenje")]
        public string? Mnenje { get; set; }
    }

    // Povprečna ocena in število ocen prostora.
    public record PovzetekOcen(double Povprecje, int Stevilo)
    {
        public static readonly PovzetekOcen Prazen = new(0, 0);

        // Npr. "4,5" – z vejico, kot je navada v slovenščini.
        public string PovprecjeOpis => Povprecje.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }

    // Ena ocena, kot jo vidijo vsi (avtor brez priimka v celoti).
    public record OcenaPrikaz(int Id, string Avtor, int Vrednost, string? Mnenje, DateTime Oddano, bool JeMoja);

    // Ocene prostora za stran s podrobnostmi in REST API.
    public record OceneProstora(int ProstorId, PovzetekOcen Povzetek, IReadOnlyList<OcenaPrikaz> Ocene, bool LahkoOceni, OcenaPrikaz? Moja)
    {
        public OceneProstoraDto ZaApi() => new(ProstorId, Povzetek.Povprecje, Povzetek.Stevilo, Ocene);
    }

    public record OceneProstoraDto(int ProstorId, double Povprecje, int Stevilo, IReadOnlyList<OcenaPrikaz> Ocene);
}
