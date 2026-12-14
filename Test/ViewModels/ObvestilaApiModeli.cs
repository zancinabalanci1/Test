using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Obvestilo, kot ga vrača REST API (US-16).
    /// </summary>
    public record ObvestiloDto(
        int Id,
        VrstaObvestila Vrsta,
        string Naslov,
        string Besedilo,
        DateTime Ustvarjeno,
        bool Prebrano,
        int? RezervacijaId)
    {
        public static ObvestiloDto Iz(Obvestilo o) =>
            new(o.Id, o.Vrsta, o.Naslov, o.Besedilo, o.Ustvarjeno, o.Prebrano, o.RezervacijaId);
    }

    /// <summary>
    /// Število obvestil (neprebranih ali pravkar označenih kot prebrana).
    /// </summary>
    public record SteviloDto(int Stevilo);
}
