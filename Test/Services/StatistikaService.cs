using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public record RezultatStatistike(IzidProstora Izid, Statistika? Statistika = null, string? Sporocilo = null);

    // Osnovna statistika rezervacij in zasedenosti prostorov za upravljalca (US-40).
    public interface IStatistikaService
    {
        Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo);

        Task<RezultatStatistike> PridobiAsync(StatistikaPodatki podatki, Izvajalec kdo);
    }

    public class StatistikaService : IStatistikaService
    {
        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public StatistikaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public async Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo) =>
            await _db.SportniProstori.AsNoTracking()
                .Where(p => kdo.JeAdministrator || p.UpravljalecId == kdo.Id)
                .OrderBy(p => p.Naziv)
                .ToListAsync();

        public async Task<RezultatStatistike> PridobiAsync(StatistikaPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            IReadOnlyList<SportniProstor> prostori;
            if (podatki.ProstorId is int prostorId)
            {
                var prostor = await _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId);
                if (prostor is null)
                {
                    return new RezultatStatistike(IzidProstora.NiNajden, Sporocilo: RezultatProstora.Neobstojec.Sporocilo);
                }

                if (!kdo.JeAdministrator && prostor.UpravljalecId != kdo.Id)
                {
                    return new RezultatStatistike(IzidProstora.Prepovedano, Sporocilo: RezultatProstora.Tuj.Sporocilo);
                }

                prostori = [prostor];
            }
            else
            {
                prostori = await ProstoriAsync(kdo);
            }

            var (od, doo) = podatki.Obdobje(DateOnly.FromDateTime(_cas.GetLocalNow().DateTime));
            var odCas = od.ToDateTime(TimeOnly.MinValue);
            var doCas = doo.AddDays(1).ToDateTime(TimeOnly.MinValue);
            var idji = prostori.Select(p => p.Id).ToList();

            // Rezervacije, katerih termin se začne v izbranem obdobju (vsi statusi).
            var rezervacije = await _db.Rezervacije.AsNoTracking()
                .Where(r => idji.Contains(r.SportniProstorId) && r.Zacetek >= odCas && r.Zacetek < doCas)
                .Select(r => new { r.SportniProstorId, r.Zacetek, r.Konec, r.Status, r.Cena })
                .ToListAsync();
            var blokade = await BlokadeTerminovService.PrekrivajoceAsync(_db, idji, odCas, doCas);

            // Termin zasedajo samo neobdelane in potrjene rezervacije.
            var zasedbe = rezervacije.Where(r => RezervacijaService.AktivniStatusi.Contains(r.Status))
                .ToLookup(r => r.SportniProstorId, r => (r.Zacetek, r.Konec));
            var bloki = blokade.ToLookup(b => b.SportniProstorId, b => (b.Zacetek, b.Konec));
            var poProstorih = prostori
                .Select(p => (Prostor: p, Rezervacije: zasedbe[p.Id].ToList(), Blokade: bloki[p.Id].ToList(), Skupaj: Zasedenost.Prazna))
                .ToArray();

            var dnevi = new List<DanStatistike>();
            for (var dan = od; dan <= doo; dan = dan.AddDays(1))
            {
                var skupaj = Zasedenost.Prazna;
                for (var i = 0; i < poProstorih.Length; i++)
                {
                    var z = Zasedenost.Izracunaj(poProstorih[i].Prostor, dan, dan, poProstorih[i].Rezervacije, poProstorih[i].Blokade);
                    poProstorih[i].Skupaj += z;
                    skupaj += z;
                }

                dnevi.Add(new DanStatistike(dan, skupaj));
            }

            var statistikaProstorov = poProstorih.Select(x =>
            {
                var lastne = rezervacije.Where(r => r.SportniProstorId == x.Prostor.Id).ToList();
                return new StatistikaProstora(
                    x.Prostor.Id,
                    x.Prostor.Naziv,
                    StatusiRezervacij.Iz(lastne.Select(r => r.Status).ToList()),
                    lastne.Where(r => r.Status == StatusRezervacije.Potrjena).Sum(r => r.Cena),
                    x.Skupaj);
            }).ToList();

            return new RezultatStatistike(IzidProstora.Uspeh, new Statistika(
                od,
                doo,
                doo.DayNumber - od.DayNumber + 1,
                StatusiRezervacij.Iz(rezervacije.Select(r => r.Status).ToList()),
                statistikaProstorov.Sum(p => p.VrednostPotrjenih),
                dnevi.Aggregate(Zasedenost.Prazna, (vsota, d) => vsota + d.Zasedenost),
                statistikaProstorov,
                dnevi));
        }
    }
}
