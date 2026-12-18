using Test.Models;

namespace Test.ViewModels
{
    // E-poštno sporočilo, kot ga vrača REST API (US-33).
    public record EPostaDto(int Id, string Prejemnik, string Zadeva, string Besedilo, DateTime Poslano, int? RezervacijaId)
    {
        public static EPostaDto Iz(EPostnoSporocilo e) =>
            new(e.Id, e.Prejemnik, e.Zadeva, e.Besedilo, e.Poslano, e.RezervacijaId);
    }
}
