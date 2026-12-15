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
        internal static readonly StatusRezervacije[] AktivniStatusi =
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

            var konecDneva = DateOnly.FromDateTime(zacetek).ToDateTime(prostor.DelovniCasDo);
            var zasedeno = await AktivneRezervacije(prostorId, zacetek, konecDneva).ToListAsync();

            // Trajanje lahko podaljšujemo uro za uro, dokler ne naletimo na zasedeno uro,
            // zaprtje prostora ali najdaljše dovoljeno trajanje.
            var moznaTrajanja = new List<int>();
            for (var ure = 1; ure <= prostor.NajdaljseTrajanjeUr; ure++)
            {
                var zacetekUre = zacetek.AddHours(ure - 1);
                var konecUre = zacetek.AddHours(ure);
                if (konecUre > konecDneva || zasedeno.Any(r => r.Zacetek < konecUre && r.Konec > zacetekUre))
                {
                    break;
                }

                moznaTrajanja.Add(ure);
            }

            return new NovaRezervacijaViewModel
            {
                Prostor = prostor,
                Zacetek = zacetek,
                MoznaTrajanja = moznaTrajanja,
                Napaka = moznaTrajanja.Count == 0 ? ZasedenTermin : null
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

            // Strežniško preverjanje termina – ne zanašamo se na to, kar je prikazano v brskalniku (US-18).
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

            var rezervacija = new Rezervacija
            {
                SportniProstorId = prostorId,
                UporabnikId = uporabnikId,
                Zacetek = zacetek,
                Konec = konec,
                Status = StatusRezervacije.NeObdelana,
                Ustvarjeno = _cas.GetUtcNow().UtcDateTime,
                SportniProstor = prostor
            };

            _db.Rezervacije.Add(rezervacija);
            await _db.SaveChangesAsync();

            // US-16: obvestilo o oddaji – šele po shranjevanju, ko ima rezervacija številko.
            _db.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Oddana, Zdaj));
            await _db.SaveChangesAsync();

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

            // US-24: nove odločitve upravljalca pokažemo enkrat, nato jih označimo kot prebrane.
            var obvestila = rezervacije.Where(r => !r.ObvestiloPrebrano).OrderByDescending(r => r.Obdelano).ToList();
            if (obvestila.Count > 0)
            {
                await _db.Rezervacije
                    .Where(r => r.UporabnikId == uporabnikId && !r.ObvestiloPrebrano)
                    .ExecuteUpdateAsync(n => n.SetProperty(r => r.ObvestiloPrebrano, true));
            }

            return new MojeRezervacijeViewModel
            {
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

            // Tuje rezervacije obravnavamo enako kot neobstoječe – uporabnik ne izve, da obstajajo.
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
            _db.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Preklicana, Zdaj));
            await _db.SaveChangesAsync();

            return RezultatRezervacije.Uspesno(rezervacija);
        }

        public const string NeobstojecProstor = "Izbrani športni prostor ne obstaja.";

        public const string NeobstojecaRezervacija = "Rezervacija ne obstaja.";

        public const string ZasedenTermin =
            "Izbrani termin (ali del njega) je že zaseden. Izberite drug termin ali krajše trajanje.";

        /// <summary>
        /// Preveri pravila za termin rezervacije. Vrne opis napake ali null, če je termin veljaven.
        /// </summary>
        private static string? PreveriTermin(SportniProstor prostor, DateTime zacetek, int trajanjeUr, DateTime zdaj)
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

            // Delovni čas.
            var datum = DateOnly.FromDateTime(zacetek);
            if (!TerminiDneva(prostor, datum).Any(t => t.Zacetek == zacetek))
            {
                return $"Termin mora biti v delovnem času prostora ({prostor.DelovniCasOpis}) in se začeti ob polni uri.";
            }

            if (zacetek.AddHours(trajanjeUr) > datum.ToDateTime(prostor.DelovniCasDo))
            {
                return $"Rezervacija se mora končati do zaprtja prostora ({prostor.DelovniCasDo.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}).";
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
        internal static IEnumerable<(DateTime Zacetek, DateTime Konec)> TerminiDneva(SportniProstor prostor, DateOnly datum)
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
