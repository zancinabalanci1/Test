using Test.Services;

namespace Test.ViewModels
{
    // Prostor na nadzorni plošči upravljalca (US-23).
    public record ProstorNaPlosci(int Id, string Naziv, bool Aktiven, int Cakajocih, int Prihajajocih, Zasedenost Zasedenost7Dni);

    public record PovzetekPlosce(int Prostorov, int Cakajocih, int Prihajajocih7Dni, Zasedenost Zasedenost7Dni, decimal PlacanoTaMesec, int Blokad7Dni);

    public record NadzornaPlosca(
        PovzetekPlosce Povzetek,
        IReadOnlyList<ProstorNaPlosci> Prostori,
        IReadOnlyList<RezervacijaZaUpravljalca> Cakajoce,
        IReadOnlyList<RezervacijaZaUpravljalca> Prihajajoce);
}
