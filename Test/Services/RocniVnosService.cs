using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidRocnegaVnosa
    {
        Uspeh,
        NiNajden,
        Prepovedano,
        Neveljavno,
        Zaseden
    }

    public record RezultatRocnegaVnosa(IzidRocnegaVnosa Izid, string Sporocilo, Rezervacija? Rezervacija = null, string? Stranka = null);

    // Upravljalec ročno vnese rezervacijo, dogovorjeno zunaj aplikacije (US-25).
    public interface IRocniVnosService
    {
        // Aktivni prostori, za katere lahko izvajalec vnaša rezervacije.
        Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo);

        Task<RezultatRocnegaVnosa> VnesiAsync(RocniVnosPodatki podatki, Izvajalec kdo);
    }

    public class RocniVnosService : IRocniVnosService
    {
        // Lastnik rezervacij zunanjih strank, ki nimajo računa.
        public const string ZunanjaStranka = "zunanja-stranka";
        public const string ManjkaStranka = "Vnesite ime stranke ali e-poštni naslov registriranega uporabnika.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public RocniVnosService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo) =>
            await _db.SportniProstori.AsNoTracking()
                .Where(p => p.Aktiven && (kdo.JeAdministrator || p.UpravljalecId == kdo.Id))
                .OrderBy(p => p.Naziv)
                .ToListAsync();

        public async Task<RezultatRocnegaVnosa> VnesiAsync(RocniVnosPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var prostor = await _db.SportniProstori.FirstOrDefaultAsync(p => p.Id == podatki.ProstorId && p.Aktiven);
            if (prostor is null)
            {
                return new RezultatRocnegaVnosa(IzidRocnegaVnosa.NiNajden, RezervacijaService.NeobstojecProstor);
            }

            if (!kdo.JeAdministrator && prostor.UpravljalecId != kdo.Id)
            {
                return new RezultatRocnegaVnosa(IzidRocnegaVnosa.Prepovedano, RezultatProstora.Tuj.Sporocilo!);
            }

            // Registriran uporabnik po e-pošti, sicer zunanja stranka.
            var email = podatki.Email?.Trim();
            var uporabnik = string.IsNullOrEmpty(email)
                ? null
                : await _db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == email.ToUpperInvariant() || u.Email == email);
            var stranka = uporabnik?.PolnoIme ?? Ocisti(podatki.Stranka);
            if (stranka is null)
            {
                return new RezultatRocnegaVnosa(IzidRocnegaVnosa.Neveljavno, ManjkaStranka);
            }

            // Ista pravila kot pri spletni rezervaciji (US-18, US-19, US-22).
            var zacetek = podatki.Zacetek!.Value;
            var napaka = RezervacijaService.PreveriTermin(prostor, zacetek, podatki.TrajanjeUr, Zdaj);
            if (napaka is not null)
            {
                return new RezultatRocnegaVnosa(IzidRocnegaVnosa.Neveljavno, napaka);
            }

            var konec = zacetek.AddHours(podatki.TrajanjeUr);
            var zasedeno = await _db.Rezervacije.AnyAsync(r =>
                r.SportniProstorId == prostor.Id && RezervacijaService.AktivniStatusi.Contains(r.Status) &&
                r.Zacetek < konec && r.Konec > zacetek);
            if (zasedeno)
            {
                return new RezultatRocnegaVnosa(IzidRocnegaVnosa.Zaseden, RezervacijaService.ZasedenTermin);
            }

            var blokada = (await BlokadeTerminovService.PrekrivajoceAsync(_db, [prostor.Id], zacetek, konec)).FirstOrDefault();
            if (blokada is not null)
            {
                return new RezultatRocnegaVnosa(IzidRocnegaVnosa.Zaseden, RezervacijaService.BlokiranTermin(blokada.Razlog));
            }

            var rezervacija = new Rezervacija
            {
                SportniProstorId = prostor.Id,
                SportniProstor = prostor,
                UporabnikId = uporabnik?.Id ?? ZunanjaStranka,
                Zacetek = zacetek,
                Konec = konec,
                Status = StatusRezervacije.Potrjena,
                Cena = Cenik.Izracunaj(prostor, zacetek, podatki.TrajanjeUr).Skupaj,
                Ustvarjeno = _cas.GetUtcNow().UtcDateTime,
                Obdelano = Zdaj,
                RocniVnos = true,
                Stranka = uporabnik is null ? stranka : null,
                StrankaKontakt = uporabnik is null ? Ocisti(podatki.Kontakt) : null,
                Opomba = Ocisti(podatki.Opomba)
            };
            _db.Rezervacije.Add(rezervacija);
            await _db.SaveChangesAsync();

            // Registriran uporabnik dobi obvestilo in potrdilo s pravili prostora (US-16, US-33, US-36).
            if (uporabnik is not null)
            {
                rezervacija.ObvestiloPrebrano = false;
                _db.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Potrjena, Zdaj));
                await EPostaBesedila.DodajAsync(_db, rezervacija, VrstaObvestila.Potrjena, Zdaj);
                await _db.SaveChangesAsync();
            }

            var sporocilo = $"Rezervacija #{rezervacija.Id} za »{prostor.Naziv}« ({stranka}) je vnesena in potrjena." +
                (uporabnik is null ? string.Empty : " Uporabnik je prejel potrdilo po e-pošti.");
            return new RezultatRocnegaVnosa(IzidRocnegaVnosa.Uspeh, sporocilo, rezervacija, stranka);
        }

        private static string? Ocisti(string? besedilo) =>
            string.IsNullOrWhiteSpace(besedilo) ? null : besedilo.Trim();
    }
}
