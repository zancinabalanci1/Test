using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    // Nadzorna plošča upravljalca: prostori, rezervacije in zasedenost na enem mestu (US-23).
    public interface INadzornaPloscaService
    {
        Task<NadzornaPlosca> PridobiAsync(Izvajalec kdo);
    }

    public class NadzornaPloscaService : INadzornaPloscaService
    {
        public const int DniNaprej = 7;
        public const int NajvecPrihajajocih = 10;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;
        private readonly IUpravljanjeRezervacijService _rezervacije;

        public NadzornaPloscaService(ApplicationDbContext db, TimeProvider cas, IUpravljanjeRezervacijService rezervacije)
        {
            _db = db;
            _cas = cas;
            _rezervacije = rezervacije;
        }

        public async Task<NadzornaPlosca> PridobiAsync(Izvajalec kdo)
        {
            var zdaj = _cas.GetLocalNow().DateTime;
            var danes = DateOnly.FromDateTime(zdaj);
            var zadnjiDan = danes.AddDays(DniNaprej - 1);
            var konecObdobja = zadnjiDan.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var prostori = await _db.SportniProstori.AsNoTracking()
                .Where(p => kdo.JeAdministrator || p.UpravljalecId == kdo.Id)
                .OrderBy(p => p.Naziv)
                .ToListAsync();
            var idji = prostori.Select(p => p.Id).ToList();

            // Vse prihajajoče rezervacije (z imeni uporabnikov oz. strank) iz obstoječega pregleda upravljalca.
            var vse = await _rezervacije.PrihajajoceAsync(kdo, samoCakajoce: false);
            var aktivne = vse.Where(r => r.Status is StatusRezervacije.NeObdelana or StatusRezervacije.Potrjena).ToList();
            var vObdobju = aktivne.Where(r => r.Zacetek < konecObdobja).ToList();

            var zacetekDneva = danes.ToDateTime(TimeOnly.MinValue);
            var zasedbe = await _db.Rezervacije.AsNoTracking()
                .Where(r => idji.Contains(r.SportniProstorId) && RezervacijaService.AktivniStatusi.Contains(r.Status) &&
                    r.Zacetek < konecObdobja && r.Konec > zacetekDneva)
                .Select(r => new { r.SportniProstorId, r.Zacetek, r.Konec })
                .ToListAsync();
            var blokade = await BlokadeTerminovService.PrekrivajoceAsync(_db, idji, zacetekDneva, konecObdobja);

            var naPlosci = prostori.Select(p => new ProstorNaPlosci(
                p.Id, p.Naziv, p.Aktiven,
                aktivne.Count(r => r.ProstorId == p.Id && r.Status == StatusRezervacije.NeObdelana),
                vObdobju.Count(r => r.ProstorId == p.Id),
                Zasedenost.Izracunaj(p, danes, zadnjiDan,
                    zasedbe.Where(z => z.SportniProstorId == p.Id).Select(z => (z.Zacetek, z.Konec)).ToList(),
                    blokade.Where(b => b.SportniProstorId == p.Id).Select(b => (b.Zacetek, b.Konec)).ToList())))
                .ToList();

            var zacetekMeseca = new DateTime(zdaj.Year, zdaj.Month, 1);
            var placano = (await _db.Placila.AsNoTracking()
                .Where(pl => pl.Status == StatusPlacila.Uspesno && pl.Ustvarjeno >= zacetekMeseca && pl.Rezervacija != null &&
                    idji.Contains(pl.Rezervacija.SportniProstorId))
                .Select(pl => pl.Znesek)
                .ToListAsync()).Sum();

            var povzetek = new PovzetekPlosce(
                prostori.Count,
                aktivne.Count(r => r.Status == StatusRezervacije.NeObdelana),
                vObdobju.Count,
                naPlosci.Aggregate(Zasedenost.Prazna, (skupaj, p) => skupaj + p.Zasedenost7Dni),
                placano,
                blokade.Count);

            return new NadzornaPlosca(
                povzetek,
                naPlosci,
                aktivne.Where(r => r.Status == StatusRezervacije.NeObdelana).ToList(),
                vObdobju.Where(r => r.Status == StatusRezervacije.Potrjena).Take(NajvecPrihajajocih).ToList());
        }
    }
}
