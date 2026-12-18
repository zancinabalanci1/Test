using Test.Models;
using Test.Services;

namespace Test.ViewModels
{
    // Telo zahtevka POST /api/vracila (US-31).
    public class VraciloZahteva
    {
        [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue, ErrorMessage = "Izberite plačilo.")]
        public int PlaciloId { get; set; }
    }

    // Vračilo, kot ga vrača REST API.
    public record VraciloDto(int Id, int PlaciloId, decimal Znesek, StatusVracila Status, string StatusOpis, string Pravilo, string? Napaka, DateTime Ustvarjeno)
    {
        public static VraciloDto Iz(Vracilo v) =>
            new(v.Id, v.PlaciloId, v.Znesek, v.Status, v.Status.Opis(), v.Pravilo, v.Napaka, v.Ustvarjeno);
    }

    // Opravljeno plačilo za upravljalca (GET /api/vracila/placila).
    public record PlaciloZaUpravljalcaDto(
        int PlaciloId, int? RezervacijaId, string Prostor, string Uporabnik, DateTime? Zacetek, string? StatusRezervacije,
        decimal Znesek, StatusPlacila Status, string StatusOpis, string Kartica, string Referenca, DateTime Placano,
        decimal? ZnesekVracila, string Pravilo, bool LahkoVrne, VraciloDto? ZadnjeVracilo)
    {
        public static PlaciloZaUpravljalcaDto Iz(PlaciloZaUpravljalca p) => new(
            p.PlaciloId, p.RezervacijaId, p.Prostor, p.Uporabnik, p.Zacetek, p.StatusRezervacije?.Opis(),
            p.Znesek, p.Status, p.Status.Opis(), p.Kartica, p.Referenca, p.Placano,
            p.ZnesekVracila, p.Pravilo, p.LahkoVrne, p.ZadnjeVracilo is null ? null : VraciloDto.Iz(p.ZadnjeVracilo));
    }
}
