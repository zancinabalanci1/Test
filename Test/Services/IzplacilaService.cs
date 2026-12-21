using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    public enum StatusIzplacila
    {
        [Display(Name = "V obračunu")]
        VObracunu,

        [Display(Name = "Pripravljeno za izplačilo")]
        Pripravljeno,

        [Display(Name = "Izplačano")]
        Izplacano
    }

    // Mesečno izplačilo upravljalcu: plačila rezervacij, zmanjšana za vračila in provizijo platforme.
    public record IzplaciloDto(
        string Obdobje,
        DateOnly Od,
        DateOnly Do,
        int Placil,
        decimal Bruto,
        decimal Vracila,
        decimal Provizija,
        decimal Znesek,
        StatusIzplacila Status,
        DateOnly DatumIzplacila);

    public record PregledIzplacil(IReadOnlyList<IzplaciloDto> Izplacila, decimal Izplacano, decimal VCakanju, decimal Skupaj);

    // Sledenje izplačilom upravljalcem za opravljene rezervacije (US-32).
    public interface IIzplacilaService
    {
        Task<PregledIzplacil> PridobiAsync(Izvajalec kdo);
    }

    public class IzplacilaService : IIzplacilaService
    {
        // Delež, ki ga zadrži platforma, in dan v naslednjem mesecu, ko je obračun izplačan.
        public const decimal Provizija = 0.05m;
        public const int DanIzplacila = 5;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public IzplacilaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public async Task<PregledIzplacil> PridobiAsync(Izvajalec kdo)
        {
            // Prejeta plačila (tudi kasneje vrnjena) za rezervacije prostorov, ki jih izvajalec upravlja.
            var placila = await _db.Placila.AsNoTracking()
                .Where(p => p.Status != StatusPlacila.Zavrnjeno && p.Rezervacija != null &&
                    (kdo.JeAdministrator || p.Rezervacija.SportniProstor!.UpravljalecId == kdo.Id))
                .Select(p => new { p.Ustvarjeno, p.Znesek })
                .ToListAsync();
            var vracila = await _db.Vracila.AsNoTracking()
                .Where(v => v.Status == StatusVracila.Izvedeno && v.Placilo!.Rezervacija != null &&
                    (kdo.JeAdministrator || v.Placilo.Rezervacija.SportniProstor!.UpravljalecId == kdo.Id))
                .Select(v => new { v.Ustvarjeno, v.Znesek })
                .ToListAsync();

            var danes = DateOnly.FromDateTime(_cas.GetLocalNow().DateTime);
            var izplacila = placila.Select(p => Mesec(p.Ustvarjeno))
                .Concat(vracila.Select(v => Mesec(v.Ustvarjeno)))
                .Distinct()
                .OrderDescending()
                .Select(od =>
                {
                    var prejeto = placila.Where(p => Mesec(p.Ustvarjeno) == od).ToList();
                    var bruto = prejeto.Sum(p => p.Znesek);
                    var vrnjeno = vracila.Where(v => Mesec(v.Ustvarjeno) == od).Sum(v => v.Znesek);
                    var provizija = Math.Round((bruto - vrnjeno) * Provizija, 2, MidpointRounding.AwayFromZero);
                    var naslednji = od.AddMonths(1);
                    var datum = naslednji.AddDays(DanIzplacila - 1);
                    var status = danes < naslednji ? StatusIzplacila.VObracunu
                        : danes < datum ? StatusIzplacila.Pripravljeno
                        : StatusIzplacila.Izplacano;
                    return new IzplaciloDto(
                        od.ToString("yyyy-MM", CultureInfo.InvariantCulture), od, naslednji.AddDays(-1), prejeto.Count,
                        bruto, vrnjeno, provizija, bruto - vrnjeno - provizija, status, datum);
                })
                .ToList();

            var izplacano = izplacila.Where(i => i.Status == StatusIzplacila.Izplacano).Sum(i => i.Znesek);
            var skupaj = izplacila.Sum(i => i.Znesek);
            return new PregledIzplacil(izplacila, izplacano, skupaj - izplacano, skupaj);
        }

        private static DateOnly Mesec(DateTime cas) => new(cas.Year, cas.Month, 1);
    }
}
