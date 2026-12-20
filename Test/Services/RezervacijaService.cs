using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public class RezervacijaService : IRezervacijaService
    {
        // Dolžina enega termina (enkratna rezervacija = en termin).
        public static readonly TimeSpan DolzinaTermina = TimeSpan.FromHours(1);

        // Statusi, ki zasedajo termin.
        public static readonly StatusRezervacije[] AktivniStatusi =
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
            var blokade = await BlokadeTerminovService.PrekrivajoceAsync(_db, [prostorId], od, doo);
            var zdaj = Zdaj;

            var dnevi = Enumerable.Range(0, steviloDni)
                .Select(i => zacetniDan.AddDays(i))
                .Select(datum => new DanKoledarja(
                    datum,
                    TerminiDneva(prostor, datum)
                        .Select(t => UstvariTermin(t.Zacetek, t.Konec, zasedeno, blokade, zdaj))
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

        public async Task<NovaRezervacijaViewModel?> PripraviRezervacijoAsync(int prostorId, DateTime zacetek)
        {
            var prostor = await _db.SportniProstori
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);
            if (prostor is null)
            {
                return null;
            }

            var napaka = PreveriTermin(prostor, zacetek, 1, Zdaj);
            if (napaka is not null)
            {
                return new NovaRezervacijaViewModel { Prostor = prostor, Zacetek = zacetek, Napaka = napaka };
            }

            var konecDneva = DateOnly.FromDateTime(zacetek).ToDateTime(Urnik.DelovniCas(prostor, zacetek.DayOfWeek).Do);
            var zasedeno = await AktivneRezervacije(prostorId, zacetek, konecDneva).ToListAsync();
            var blokade = await BlokadeTerminovService.PrekrivajoceAsync(_db, [prostorId], zacetek, konecDneva);

            // Trajanje podaljšujemo do zasedene ali blokirane ure, zaprtja ali največjega trajanja.
            var moznaTrajanja = new List<int>();
            for (var ure = 1; ure <= prostor.NajdaljseTrajanjeUr; ure++)
            {
                var zacetekUre = zacetek.AddHours(ure - 1);
                var konecUre = zacetek.AddHours(ure);
                if (konecUre > konecDneva ||
                    zasedeno.Any(r => r.Zacetek < konecUre && r.Konec > zacetekUre) ||
                    blokade.Any(b => b.Zacetek < konecUre && b.Konec > zacetekUre))
                {
                    break;
                }

                moznaTrajanja.Add(ure);
            }

            var prvaBlokada = blokade.FirstOrDefault(b => b.Zacetek <= zacetek && b.Konec > zacetek);
            return new NovaRezervacijaViewModel
            {
                Prostor = prostor,
                Zacetek = zacetek,
                MoznaTrajanja = moznaTrajanja,
                Napaka = moznaTrajanja.Count > 0 ? null
                    : prvaBlokada is not null ? BlokiranTermin(prvaBlokada.Razlog)
                    : ZasedenTermin
            };
        }

        public async Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId, int trajanjeUr = 1)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var prostor = await _db.SportniProstori
                .FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);
            if (prostor is null)
            {
                return RezultatRezervacije.Neuspesno(NeobstojecProstor);
            }

            // Termin preverimo na strežniku (US-18).
            var napaka = PreveriTermin(prostor, zacetek, trajanjeUr, Zdaj);
            if (napaka is not null)
            {
                return RezultatRezervacije.Neuspesno(napaka);
            }

            var konec = zacetek.AddHours(trajanjeUr);
            if (await AktivneRezervacije(prostorId, zacetek, konec).AnyAsync())
            {
                return RezultatRezervacije.Neuspesno(ZasedenTermin);
            }

            // US-26: upravljalec je termin zaprl.
            var blokada = (await BlokadeTerminovService.PrekrivajoceAsync(_db, [prostorId], zacetek, konec)).FirstOrDefault();
            if (blokada is not null)
            {
                return RezultatRezervacije.Neuspesno(BlokiranTermin(blokada.Razlog));
            }

            var rezervacija = new Rezervacija
            {
                SportniProstorId = prostorId,
                UporabnikId = uporabnikId,
                Zacetek = zacetek,
                Konec = konec,
                Status = StatusRezervacije.NeObdelana,
                Cena = Cenik.Izracunaj(prostor, zacetek, trajanjeUr).Skupaj,
                Ustvarjeno = _cas.GetUtcNow().UtcDateTime,
                SportniProstor = prostor
            };

            _db.Rezervacije.Add(rezervacija);
            await _db.SaveChangesAsync();

            // US-17: kdor je termin rezerviral, ne čaka več nanj.
            await CakalnaListaService.OdstraniZaRezervacijoAsync(_db, rezervacija);

            // US-16: obvestilo šele po shranjevanju, ko ima rezervacija Id.
            _db.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Oddana, Zdaj));
            // US-33: potrdilo o oddaji na e-pošto.
            await EPostaBesedila.DodajAsync(_db, rezervacija, VrstaObvestila.Oddana, Zdaj);
            await _db.SaveChangesAsync();

            return RezultatRezervacije.Uspesno(rezervacija);
        }

        public async Task<RezultatIzracunaCene> IzracunajCenoAsync(int prostorId, DateTime zacetek, int trajanjeUr)
        {
            var prostor = await _db.SportniProstori
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);
            if (prostor is null)
            {
                return new RezultatIzracunaCene(null, null, NeobstojecProstor);
            }

            var napaka = PreveriTermin(prostor, zacetek, trajanjeUr, Zdaj);
            return napaka is null
                ? new RezultatIzracunaCene(prostor, Cenik.Izracunaj(prostor, zacetek, trajanjeUr), null)
                : new RezultatIzracunaCene(prostor, null, napaka);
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

            // US-24: nove odločitve pokažemo enkrat.
            var obvestila = rezervacije.Where(r => !r.ObvestiloPrebrano).OrderByDescending(r => r.Obdelano).ToList();
            if (obvestila.Count > 0)
            {
                await _db.Rezervacije
                    .Where(r => r.UporabnikId == uporabnikId && !r.ObvestiloPrebrano)
                    .ExecuteUpdateAsync(n => n.SetProperty(r => r.ObvestiloPrebrano, true));
            }

            return new MojeRezervacijeViewModel
            {
                Placane = await PlacilaService.PlaceneAsync(_db, rezervacije.Select(r => r.Id).ToList()),
                Prihajajoce = prihajajoce.OrderBy(r => r.Zacetek).ToList(),
                Zakljucene = rezervacije.Except(prihajajoce).OrderByDescending(r => r.Zacetek).ToList(),
                Obvestila = obvestila
            };
        }

        public async Task<RezultatRezervacije> PrekliciAsync(int id, string uporabnikId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var rezervacija = await _db.Rezervacije
                .Include(r => r.SportniProstor)
                .FirstOrDefaultAsync(r => r.Id == id);

            // Tujo rezervacijo obravnavamo kot neobstoječo.
            if (rezervacija is null || rezervacija.UporabnikId != uporabnikId)
            {
                return RezultatRezervacije.Neuspesno(NeobstojecaRezervacija);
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
            rezervacija.Preklicano = Zdaj;
            // US-17: obvestimo uporabnike s čakalne liste.
            await CakalnaListaService.ObvestiOSprostitviAsync(_db, rezervacija, Zdaj);
            _db.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Preklicana, Zdaj));
            await EPostaBesedila.DodajAsync(_db, rezervacija, VrstaObvestila.Preklicana, Zdaj);
            await _db.SaveChangesAsync();

            return RezultatRezervacije.Uspesno(rezervacija);
        }

        public const string NeobstojecProstor = "Izbrani športni prostor ne obstaja.";

        public const string NeobstojecaRezervacija = "Rezervacija ne obstaja.";

        public const string ZasedenTermin =
            "Izbrani termin (ali del njega) je že zaseden. Izberite drug termin ali krajše trajanje.";

        public const string ZacetekBlokiranega = "Izbrani termin je zaprt za rezervacije";

        public static string BlokiranTermin(string razlog) =>
            $"{ZacetekBlokiranega} (razlog: {razlog}). Izberite drug termin.";

        // Pravila termina; vrne napako ali null.
        public static string? PreveriTermin(SportniProstor prostor, DateTime zacetek, int trajanjeUr, DateTime zdaj)
        {
            // US-19: omejitev trajanja, ki jo določi upravljalec prostora.
            if (trajanjeUr < 1)
            {
                return "Trajanje rezervacije mora biti vsaj 1 ura.";
            }

            if (trajanjeUr > prostor.NajdaljseTrajanjeUr)
            {
                return $"Najdaljše dovoljeno trajanje rezervacije za ta prostor je {SlovenskaBesedila.Ure(prostor.NajdaljseTrajanjeUr)}.";
            }

            // Delovni čas na izbrani dan (US-22).
            var datum = DateOnly.FromDateTime(zacetek);
            var (odprto, od, doo) = Urnik.DelovniCas(prostor, zacetek.DayOfWeek);
            if (!odprto)
            {
                return $"Prostor je {Urnik.ObDnevih(Urnik.Dan(zacetek.DayOfWeek))} zaprt. Izberite drug dan.";
            }

            if (!TerminiDneva(prostor, datum).Any(t => t.Zacetek == zacetek))
            {
                return $"Termin mora biti v delovnem času prostora ({Urnik.Cas(od, doo)}) in se začeti ob polni uri.";
            }

            if (zacetek.AddHours(trajanjeUr) > datum.ToDateTime(doo))
            {
                return $"Rezervacija se mora končati do zaprtja prostora ({doo.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}).";
            }

            // US-18: termini v preteklosti.
            if (datum < DateOnly.FromDateTime(zdaj))
            {
                return "Izbrani datum je v preteklosti. Rezervirate lahko samo prihodnje termine.";
            }

            if (zacetek <= zdaj)
            {
                return "Izbrana ura je danes že minila. Izberite poznejši termin.";
            }

            return null;
        }

        // Prihajajoča je aktivna rezervacija, ki se še ni začela.
        private static bool JePrihajajoca(Rezervacija rezervacija, DateTime zdaj) =>
            AktivniStatusi.Contains(rezervacija.Status) && rezervacija.Zacetek > zdaj;

        // Rezervacije prostora, ki zasedajo vsaj del intervala [od, do).
        private IQueryable<Rezervacija> AktivneRezervacije(int prostorId, DateTime od, DateTime doo) =>
            _db.Rezervacije.Where(r =>
                r.SportniProstorId == prostorId &&
                AktivniStatusi.Contains(r.Status) &&
                r.Zacetek < doo &&
                r.Konec > od);

        // Vsi enourni termini dneva znotraj delovnega časa prostora.
        public static IEnumerable<(DateTime Zacetek, DateTime Konec)> TerminiDneva(SportniProstor prostor, DateOnly datum)
        {
            // Urnik dneva (US-22); zaprt dan nima terminov.
            var (odprto, od, doo) = Urnik.DelovniCas(prostor, datum.DayOfWeek);
            if (!odprto)
            {
                yield break;
            }

            var zacetek = datum.ToDateTime(od);
            var konecDneva = datum.ToDateTime(doo);

            while (zacetek + DolzinaTermina <= konecDneva)
            {
                yield return (zacetek, zacetek + DolzinaTermina);
                zacetek += DolzinaTermina;
            }
        }

        private static Termin UstvariTermin(
            DateTime zacetek, DateTime konec, List<Rezervacija> zasedeno, List<BlokadaTermina> blokade, DateTime zdaj)
        {
            if (zacetek <= zdaj)
            {
                return new Termin(zacetek, konec, StanjeTermina.Pretekel);
            }

            var blokada = blokade.FirstOrDefault(b => b.Zacetek < konec && b.Konec > zacetek);
            if (blokada is not null)
            {
                return new Termin(zacetek, konec, StanjeTermina.Blokiran, blokada.Razlog);
            }

            return zasedeno.Any(r => r.Zacetek < konec && r.Konec > zacetek)
                ? new Termin(zacetek, konec, StanjeTermina.Zaseden)
                : new Termin(zacetek, konec, StanjeTermina.Prost);
        }
    }
}
