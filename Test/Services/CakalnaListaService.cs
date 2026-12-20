using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidCakalneListe
    {
        Uspeh,
        NiNajden,
        Neveljavno,
        Prost,
        Podvojena
    }

    public record RezultatCakalneListe(IzidCakalneListe Izid, string Sporocilo, MestoNaCakalniListi? Mesto = null);

    // Čakalna lista za zasedene termine (US-17).
    public interface ICakalnaListaService
    {
        Task<RezultatCakalneListe> PrijaviAsync(string uporabnikId, CakalnaListaPodatki podatki);

        // Prihajajoči vnosi uporabnika z mestom na seznamu.
        Task<IReadOnlyList<MestoNaCakalniListi>> MojeAsync(string uporabnikId);

        Task<bool> OdstraniAsync(int id, string uporabnikId);
    }

    public class CakalnaListaService : ICakalnaListaService
    {
        public const string ProstTermin = "Termin je prost – rezervirate ga lahko takoj.";
        public const string SvojTermin = "Ta termin ste že rezervirali sami.";

        private static readonly CultureInfo Sl = CultureInfo.InvariantCulture;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public CakalnaListaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<RezultatCakalneListe> PrijaviAsync(string uporabnikId, CakalnaListaPodatki podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var prostor = await _db.SportniProstori.FirstOrDefaultAsync(p => p.Id == podatki.ProstorId && p.Aktiven);
            if (prostor is null)
            {
                return new RezultatCakalneListe(IzidCakalneListe.NiNajden, RezervacijaService.NeobstojecProstor);
            }

            var zacetek = podatki.Zacetek!.Value;
            var napaka = RezervacijaService.PreveriTermin(prostor, zacetek, podatki.TrajanjeUr, Zdaj);
            if (napaka is not null)
            {
                return new RezultatCakalneListe(IzidCakalneListe.Neveljavno, napaka);
            }

            var konec = zacetek.AddHours(podatki.TrajanjeUr);
            var zasedeno = await Aktivne(_db, prostor.Id, zacetek, konec).Select(r => r.UporabnikId).ToListAsync();
            if (zasedeno.Contains(uporabnikId))
            {
                return new RezultatCakalneListe(IzidCakalneListe.Neveljavno, SvojTermin);
            }

            if (zasedeno.Count == 0)
            {
                // Termin, ki ga je zaprl upravljalec, se ne bo sprostil s preklicem.
                var blokada = (await BlokadeTerminovService.PrekrivajoceAsync(_db, [prostor.Id], zacetek, konec)).FirstOrDefault();
                return blokada is null
                    ? new RezultatCakalneListe(IzidCakalneListe.Prost, ProstTermin)
                    : new RezultatCakalneListe(IzidCakalneListe.Neveljavno, RezervacijaService.BlokiranTermin(blokada.Razlog));
            }

            var obstojeca = await _db.CakalneListe.FirstOrDefaultAsync(c =>
                c.UporabnikId == uporabnikId && c.SportniProstorId == prostor.Id && c.Zacetek == zacetek && c.Konec == konec);
            if (obstojeca is not null)
            {
                var mesto = await MestoAsync(obstojeca);
                return new RezultatCakalneListe(IzidCakalneListe.Podvojena,
                    $"Na čakalni listi za ta termin že ste ({mesto.Mesto}. na seznamu).", mesto);
            }

            var vnos = new CakalnaLista
            {
                SportniProstorId = prostor.Id,
                SportniProstor = prostor,
                UporabnikId = uporabnikId,
                Zacetek = zacetek,
                Konec = konec,
                Prijavljeno = Zdaj
            };
            _db.CakalneListe.Add(vnos);
            await _db.SaveChangesAsync();

            var novo = await MestoAsync(vnos);
            return new RezultatCakalneListe(IzidCakalneListe.Uspeh,
                $"Prijavljeni ste na čakalno listo za »{prostor.Naziv}«, {Termin(zacetek, konec)}. " +
                $"Ste {novo.Mesto}. na seznamu. Ko se termin sprosti, vas obvestimo.", novo);
        }

        public async Task<IReadOnlyList<MestoNaCakalniListi>> MojeAsync(string uporabnikId)
        {
            var zdaj = Zdaj;
            var moji = await _db.CakalneListe.AsNoTracking().Include(c => c.SportniProstor)
                .Where(c => c.UporabnikId == uporabnikId && c.Konec > zdaj)
                .OrderBy(c => c.Zacetek)
                .ToListAsync();

            var mesta = new List<MestoNaCakalniListi>();
            foreach (var vnos in moji)
            {
                mesta.Add(await MestoAsync(vnos));
            }

            return mesta;
        }

        public async Task<bool> OdstraniAsync(int id, string uporabnikId)
        {
            var vnos = await _db.CakalneListe.FirstOrDefaultAsync(c => c.Id == id && c.UporabnikId == uporabnikId);
            if (vnos is null)
            {
                return false;
            }

            _db.CakalneListe.Remove(vnos);
            await _db.SaveChangesAsync();
            return true;
        }

        // Mesto v vrsti: prej prijavljeni za isti termin istega prostora.
        private async Task<MestoNaCakalniListi> MestoAsync(CakalnaLista vnos)
        {
            var vrsta = await _db.CakalneListe.AsNoTracking()
                .Where(c => c.SportniProstorId == vnos.SportniProstorId && c.Zacetek == vnos.Zacetek && c.Konec == vnos.Konec)
                .OrderBy(c => c.Prijavljeno).ThenBy(c => c.Id)
                .Select(c => c.Id)
                .ToListAsync();

            return new MestoNaCakalniListi(vnos.Id, vnos.SportniProstorId, vnos.SportniProstor!.Naziv, vnos.Zacetek, vnos.Konec,
                vrsta.IndexOf(vnos.Id) + 1, vrsta.Count, vnos.Obvescen is not null, vnos.Prijavljeno);
        }

        // Ko se termin sprosti (preklic ali zavrnitev), obvestimo čakajoče na prostih terminih.
        // Klicatelj shrani spremembe skupaj s spremembo rezervacije.
        public static async Task ObvestiOSprostitviAsync(ApplicationDbContext db, Rezervacija sproscena, DateTime zdaj)
        {
            var cakajoci = await db.CakalneListe
                .Where(c => c.SportniProstorId == sproscena.SportniProstorId && c.Obvescen == null &&
                    c.Zacetek < sproscena.Konec && c.Konec > sproscena.Zacetek && c.Konec > zdaj)
                .OrderBy(c => c.Prijavljeno).ThenBy(c => c.Id)
                .ToListAsync();

            foreach (var vnos in cakajoci)
            {
                // Termin mora biti prost tudi od drugih rezervacij.
                var seZaseden = await Aktivne(db, vnos.SportniProstorId, vnos.Zacetek, vnos.Konec).AnyAsync(r => r.Id != sproscena.Id);
                if (seZaseden)
                {
                    continue;
                }

                vnos.Obvescen = zdaj;
                var naziv = sproscena.SportniProstor!.Naziv;
                var besedilo = $"Termin {Termin(vnos.Zacetek, vnos.Konec)} v »{naziv}«, na katerega ste čakali, je spet prost. " +
                    "Rezervirajte ga, preden ga zasede kdo drug.";
                db.Obvestila.Add(new Obvestilo
                {
                    UporabnikId = vnos.UporabnikId,
                    Vrsta = VrstaObvestila.TerminSproscen,
                    Naslov = "Termin se je sprostil",
                    Besedilo = besedilo,
                    Ustvarjeno = zdaj
                });

                var email = await db.Users.Where(u => u.Id == vnos.UporabnikId).Select(u => u.Email).FirstOrDefaultAsync();
                if (!string.IsNullOrEmpty(email))
                {
                    db.EPostnaSporocila.Add(new EPostnoSporocilo
                    {
                        UporabnikId = vnos.UporabnikId,
                        Prejemnik = email,
                        Zadeva = $"Termin se je sprostil – {naziv}",
                        Besedilo = "Pozdravljeni,\n\n" + besedilo + "\n\nČakalno listo si lahko ogledate v aplikaciji pod »Moja čakalna lista«.\n\nLep pozdrav,\nekipa ŠportRezerviraj",
                        Poslano = zdaj
                    });
                }
            }
        }

        // Kdor rezervira termin, ga odstranimo s čakalne liste za ta termin.
        public static async Task OdstraniZaRezervacijoAsync(ApplicationDbContext db, Rezervacija rezervacija)
        {
            var vnosi = await db.CakalneListe
                .Where(c => c.UporabnikId == rezervacija.UporabnikId && c.SportniProstorId == rezervacija.SportniProstorId &&
                    c.Zacetek < rezervacija.Konec && c.Konec > rezervacija.Zacetek)
                .ToListAsync();
            db.CakalneListe.RemoveRange(vnosi);
        }

        public static string Termin(DateTime zacetek, DateTime konec) =>
            $"{zacetek.ToString("d. M. yyyy", Sl)} {zacetek.ToString("HH:mm", Sl)}–{konec.ToString("HH:mm", Sl)}";

        private static IQueryable<Rezervacija> Aktivne(ApplicationDbContext db, int prostorId, DateTime od, DateTime doo) =>
            db.Rezervacije.Where(r => r.SportniProstorId == prostorId && RezervacijaService.AktivniStatusi.Contains(r.Status) &&
                r.Zacetek < doo && r.Konec > od);
    }
}
