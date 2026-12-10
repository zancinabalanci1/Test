using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public class RezervacijaService : IRezervacijaService
    {
        /// <summary>
        /// Dolžina enega termina (enkratna rezervacija = en termin).
        /// </summary>
        public static readonly TimeSpan DolzinaTermina = TimeSpan.FromHours(1);

        // Rezervacije s temi statusi zasedajo termin. Zavrnjene in preklicane ga sprostijo.
        private static readonly StatusRezervacije[] AktivniStatusi =
            [StatusRezervacije.NeObdelana, StatusRezervacije.Potrjena];

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public RezervacijaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<KoledarViewModel?> PridobiKoledarAsync(int prostorId, DateOnly zacetniDan, int steviloDni = 7)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(steviloDni, 1);

            var prostor = await _db.SportniProstori
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);
            if (prostor is null)
            {
                return null;
            }

            var od = zacetniDan.ToDateTime(TimeOnly.MinValue);
            var doo = od.AddDays(steviloDni);
            var zasedeno = await AktivneRezervacije(prostorId, od, doo).ToListAsync();
            var zdaj = Zdaj;

            var dnevi = Enumerable.Range(0, steviloDni)
                .Select(i => zacetniDan.AddDays(i))
                .Select(datum => new DanKoledarja(
                    datum,
                    TerminiDneva(prostor, datum)
                        .Select(t => new Termin(t.Zacetek, t.Konec, DolociStanje(t.Zacetek, t.Konec, zasedeno, zdaj)))
                        .ToList()))
                .ToList();

            return new KoledarViewModel
            {
                Prostor = prostor,
                ZacetniDan = zacetniDan,
                Dnevi = dnevi,
                ImaPrejsnjiTeden = zacetniDan > DateOnly.FromDateTime(zdaj)
            };
        }

        public async Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var prostor = await _db.SportniProstori
                .FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);
            if (prostor is null)
            {
                return RezultatRezervacije.Neuspesno("Izbrani športni prostor ne obstaja.");
            }

            var konec = zacetek + DolzinaTermina;
            var jeVeljavenTermin = TerminiDneva(prostor, DateOnly.FromDateTime(zacetek))
                .Any(t => t.Zacetek == zacetek);
            if (!jeVeljavenTermin)
            {
                return RezultatRezervacije.Neuspesno(
                    $"Termin mora biti v delovnem času prostora ({prostor.DelovniCasOpis}) in se začeti ob polni uri.");
            }

            if (zacetek <= Zdaj)
            {
                return RezultatRezervacije.Neuspesno("Termina v preteklosti ni mogoče rezervirati.");
            }

            if (await AktivneRezervacije(prostorId, zacetek, konec).AnyAsync())
            {
                return RezultatRezervacije.Neuspesno("Izbrani termin je že zaseden. Izberite drug termin.");
            }

            var rezervacija = new Rezervacija
            {
                SportniProstorId = prostorId,
                UporabnikId = uporabnikId,
                Zacetek = zacetek,
                Konec = konec,
                Status = StatusRezervacije.NeObdelana,
                Ustvarjeno = _cas.GetUtcNow().UtcDateTime
            };

            _db.Rezervacije.Add(rezervacija);
            await _db.SaveChangesAsync();

            rezervacija.SportniProstor = prostor;
            return RezultatRezervacije.Uspesno(rezervacija);
        }

        public async Task<Rezervacija?> PridobiAsync(int id)
        {
            return await _db.Rezervacije
                .AsNoTracking()
                .Include(r => r.SportniProstor)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task<MojeRezervacijeViewModel> PridobiMojeRezervacijeAsync(string uporabnikId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var rezervacije = await _db.Rezervacije
                .AsNoTracking()
                .Include(r => r.SportniProstor)
                .Where(r => r.UporabnikId == uporabnikId)
                .ToListAsync();

            var zdaj = Zdaj;
            var prihajajoce = rezervacije.Where(r => JePrihajajoca(r, zdaj)).ToList();

            return new MojeRezervacijeViewModel
            {
                Prihajajoce = prihajajoce.OrderBy(r => r.Zacetek).ToList(),
                Zakljucene = rezervacije.Except(prihajajoce).OrderByDescending(r => r.Zacetek).ToList()
            };
        }

        public async Task<RezultatRezervacije> PrekliciAsync(int id, string uporabnikId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var rezervacija = await _db.Rezervacije
                .Include(r => r.SportniProstor)
                .FirstOrDefaultAsync(r => r.Id == id);

            // Tuje rezervacije obravnavamo enako kot neobstoječe – uporabnik ne izve, da obstajajo.
            if (rezervacija is null || rezervacija.UporabnikId != uporabnikId)
            {
                return RezultatRezervacije.Neuspesno("Rezervacija ne obstaja.");
            }

            if (!AktivniStatusi.Contains(rezervacija.Status))
            {
                return RezultatRezervacije.Neuspesno("Ta rezervacija je že preklicana ali zavrnjena.");
            }

            if (rezervacija.Zacetek <= Zdaj)
            {
                return RezultatRezervacije.Neuspesno("Rezervacije, ki se je že začela, ni mogoče preklicati.");
            }

            rezervacija.Status = StatusRezervacije.Preklicana;
            await _db.SaveChangesAsync();

            return RezultatRezervacije.Uspesno(rezervacija);
        }

        /// <summary>
        /// Prihajajoča je aktivna rezervacija, ki se še ni začela.
        /// </summary>
        private static bool JePrihajajoca(Rezervacija rezervacija, DateTime zdaj) =>
            AktivniStatusi.Contains(rezervacija.Status) && rezervacija.Zacetek > zdaj;

        /// <summary>
        /// Rezervacije prostora, ki zasedajo vsaj del intervala [od, do).
        /// </summary>
        private IQueryable<Rezervacija> AktivneRezervacije(int prostorId, DateTime od, DateTime doo) =>
            _db.Rezervacije.Where(r =>
                r.SportniProstorId == prostorId &&
                AktivniStatusi.Contains(r.Status) &&
                r.Zacetek < doo &&
                r.Konec > od);

        /// <summary>
        /// Vsi enourni termini dneva znotraj delovnega časa prostora.
        /// </summary>
        private static IEnumerable<(DateTime Zacetek, DateTime Konec)> TerminiDneva(SportniProstor prostor, DateOnly datum)
        {
            var zacetek = datum.ToDateTime(prostor.DelovniCasOd);
            var konecDneva = datum.ToDateTime(prostor.DelovniCasDo);

            while (zacetek + DolzinaTermina <= konecDneva)
            {
                yield return (zacetek, zacetek + DolzinaTermina);
                zacetek += DolzinaTermina;
            }
        }

        private static StanjeTermina DolociStanje(DateTime zacetek, DateTime konec, List<Rezervacija> zasedeno, DateTime zdaj)
        {
            if (zacetek <= zdaj)
            {
                return StanjeTermina.Pretekel;
            }

            return zasedeno.Any(r => r.Zacetek < konec && r.Konec > zacetek)
                ? StanjeTermina.Zaseden
                : StanjeTermina.Prost;
        }
    }
}
