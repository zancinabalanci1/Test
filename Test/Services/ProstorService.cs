using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public class ProstorService : IProstorService
    {
        // Primerjava s šumniki (SQLite je sam ne zna).
        private static readonly StringComparer PrimerjavaImen = StringComparer.InvariantCultureIgnoreCase;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public ProstorService(ApplicationDbContext db)
            : this(db, TimeProvider.System)
        {
        }

        public ProstorService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyList<SportniProstor>> IsciAsync(IskanjeProstorov iskanje)
        {
            ArgumentNullException.ThrowIfNull(iskanje);

            // 1. Pogoje, ki jih zna baza, izvedemo v SQL.
            IQueryable<SportniProstor> poizvedba = _db.SportniProstori
                .AsNoTracking()
                .Where(p => p.Aktiven);

            if (!string.IsNullOrWhiteSpace(iskanje.Mesto))
            {
                var mesto = iskanje.Mesto.Trim();
                poizvedba = poizvedba.Where(p => p.Mesto == mesto);
            }

            if (iskanje.Tip.HasValue)
            {
                var tip = iskanje.Tip.Value;
                poizvedba = poizvedba.Where(p => p.Tip == tip);
            }

            if (iskanje.MaxCena is decimal maxCena && maxCena >= 0)
            {
                poizvedba = poizvedba.Where(p => p.CenaNaUro <= maxCena);
            }

            if (iskanje.MinKapaciteta is int minKapaciteta && minKapaciteta > 0)
            {
                poizvedba = poizvedba.Where(p => p.Kapaciteta >= minKapaciteta);
            }

            IEnumerable<SportniProstor> rezultat = await poizvedba.ToListAsync();

            // US-07: prostor mora imeti takrat prost termin.
            if (iskanje.ProstDne.HasValue || iskanje.ProstOb.HasValue)
            {
                var zdaj = Zdaj;
                var dan = iskanje.ProstDne ?? DateOnly.FromDateTime(zdaj);
                var kandidati = rezultat.ToList();
                var idji = kandidati.Select(p => p.Id).ToList();
                var zasedeno = await AktivneRezervacijeAsync(idji, dan, dan.AddDays(1));
                var blokade = await BlokadeAsync(idji, dan, dan.AddDays(1));

                rezultat = kandidati.Where(p => ProstiTermini(p, dan, zasedeno, blokade, zdaj)
                    .Any(t => iskanje.ProstOb is null || t.Hour == iskanje.ProstOb));
            }

            // 2. Iskanje po nazivu, naslovu in mestu (ne glede na velike črke).
            if (!string.IsNullOrWhiteSpace(iskanje.Iskanje))
            {
                var besedilo = iskanje.Iskanje.Trim();
                rezultat = rezultat.Where(p =>
                    p.Naziv.Contains(besedilo, StringComparison.OrdinalIgnoreCase) ||
                    p.Naslov.Contains(besedilo, StringComparison.OrdinalIgnoreCase) ||
                    p.Mesto.Contains(besedilo, StringComparison.OrdinalIgnoreCase));
            }

            // 3. Razvrščanje.
            rezultat = iskanje.Razvrsti switch
            {
                RazvrstiPo.CenaNarascajoce => rezultat.OrderBy(p => p.CenaNaUro).ThenBy(p => p.Naziv, PrimerjavaImen),
                RazvrstiPo.CenaPadajoce => rezultat.OrderByDescending(p => p.CenaNaUro).ThenBy(p => p.Naziv, PrimerjavaImen),
                RazvrstiPo.Kapaciteta => rezultat.OrderByDescending(p => p.Kapaciteta).ThenBy(p => p.Naziv, PrimerjavaImen),
                _ => rezultat.OrderBy(p => p.Naziv, PrimerjavaImen)
            };

            return rezultat.ToList();
        }

        public async Task<SportniProstor?> PridobiAsync(int id)
        {
            return await _db.SportniProstori
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id && p.Aktiven);
        }

        public async Task<RazpolozljivostProstora> PridobiRazpolozljivostAsync(SportniProstor prostor)
        {
            ArgumentNullException.ThrowIfNull(prostor);

            var zdaj = Zdaj;
            var danes = DateOnly.FromDateTime(zdaj);
            var konec = danes.AddDays(RazpolozljivostProstora.DniVnaprej);
            var zasedeno = await AktivneRezervacijeAsync([prostor.Id], danes, konec);
            var blokade = await BlokadeAsync([prostor.Id], danes, konec);

            var prostiDanes = ProstiTermini(prostor, danes, zasedeno, blokade, zdaj).Count();
            var prvi = Enumerable.Range(0, RazpolozljivostProstora.DniVnaprej)
                .SelectMany(i => ProstiTermini(prostor, danes.AddDays(i), zasedeno, blokade, zdaj))
                .Select(t => (DateTime?)t)
                .FirstOrDefault();

            return new RazpolozljivostProstora(prostiDanes, prvi);
        }

        // Aktivne rezervacije izbranih prostorov, ki zasedajo del obdobja [od, do).
        private Task<List<Rezervacija>> AktivneRezervacijeAsync(List<int> prostorIdji, DateOnly od, DateOnly doo)
        {
            var zacetek = od.ToDateTime(TimeOnly.MinValue);
            var konec = doo.ToDateTime(TimeOnly.MinValue);
            return _db.Rezervacije
                .AsNoTracking()
                .Where(r => prostorIdji.Contains(r.SportniProstorId)
                    && RezervacijaService.AktivniStatusi.Contains(r.Status)
                    && r.Zacetek < konec
                    && r.Konec > zacetek)
                .ToListAsync();
        }

        // Blokade izbranih prostorov v obdobju [od, do) (US-26).
        private Task<List<BlokadaTermina>> BlokadeAsync(List<int> prostorIdji, DateOnly od, DateOnly doo) =>
            BlokadeTerminovService.PrekrivajoceAsync(
                _db, prostorIdji, od.ToDateTime(TimeOnly.MinValue), doo.ToDateTime(TimeOnly.MinValue));

        // Začetki prostih (nezasedenih in neblokiranih) enournih terminov, ki se še niso začeli.
        private static IEnumerable<DateTime> ProstiTermini(
            SportniProstor prostor, DateOnly dan, List<Rezervacija> zasedeno, List<BlokadaTermina> blokade, DateTime zdaj) =>
            RezervacijaService.TerminiDneva(prostor, dan)
                .Where(t => t.Zacetek > zdaj)
                .Where(t => !zasedeno.Any(r => r.SportniProstorId == prostor.Id && r.Zacetek < t.Konec && r.Konec > t.Zacetek))
                .Where(t => !blokade.Any(b => b.SportniProstorId == prostor.Id && b.Zacetek < t.Konec && b.Konec > t.Zacetek))
                .Select(t => t.Zacetek);

        public async Task<IReadOnlyList<string>> PridobiMestaAsync()
        {
            var mesta = await _db.SportniProstori
                .AsNoTracking()
                .Where(p => p.Aktiven)
                .Select(p => p.Mesto)
                .Distinct()
                .ToListAsync();

            return mesta.Order(PrimerjavaImen).ToList();
        }
    }
}
