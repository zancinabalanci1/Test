using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidUpravljanja
    {
        Uspeh,
        NiNajden,
        Zavrnjeno
    }

    /// <summary>
    /// Izid administratorjevega dejanja in sporočilo, ki ga pokažemo na strani.
    /// </summary>
    public record RezultatUpravljanja(IzidUpravljanja Izid, string Sporocilo)
    {
        public static readonly RezultatUpravljanja Neobstojec =
            new(IzidUpravljanja.NiNajden, "Uporabnik ne obstaja.");

        public static RezultatUpravljanja Uspesno(string sporocilo) => new(IzidUpravljanja.Uspeh, sporocilo);

        public static RezultatUpravljanja Zavrnjeno(string sporocilo) => new(IzidUpravljanja.Zavrnjeno, sporocilo);
    }

    /// <summary>
    /// Upravljanje uporabnikov za administratorja: seznam in iskanje (US-39),
    /// vloge (US-03) ter aktivacija in deaktivacija računov (US-42).
    /// </summary>
    public interface IUpravljanjeUporabnikovService
    {
        Task<IReadOnlyList<UporabnikVrstica>> SeznamAsync(string? iskanje, string? vloga, bool? aktiven);

        Task<UporabnikPodrobnostiViewModel?> PodrobnostiAsync(string? id);

        Task<RezultatUpravljanja> SpremeniVlogoAsync(string? id, string vloga, string izvajalecId);

        Task<RezultatUpravljanja> NastaviAktivnostAsync(string? id, bool aktiven, string izvajalecId);
    }

    public class UpravljanjeUporabnikovService : IUpravljanjeUporabnikovService
    {
        public const string BrezVloge = "Brez vloge";

        private readonly UserManager<ApplicationUser> _uporabniki;
        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public UpravljanjeUporabnikovService(
            UserManager<ApplicationUser> uporabniki, ApplicationDbContext db, TimeProvider cas)
        {
            _uporabniki = uporabniki;
            _db = db;
            _cas = cas;
        }

        public async Task<IReadOnlyList<UporabnikVrstica>> SeznamAsync(string? iskanje, string? vloga, bool? aktiven)
        {
            var vlogePoUporabniku = (await (
                    from uv in _db.UserRoles
                    join v in _db.Roles on uv.RoleId equals v.Id
                    select new { uv.UserId, v.Name })
                .ToListAsync())
                .ToLookup(x => x.UserId, x => x.Name!);

            var iskani = iskanje?.Trim();

            // Uporabnikov je malo, zato iskanje opravimo v pomnilniku – tako deluje tudi s šumniki (č, š, ž).
            return (await _db.Users.AsNoTracking().ToListAsync())
                .Where(u => string.IsNullOrEmpty(iskani)
                    || Vsebuje(u.PolnoIme, iskani)
                    || Vsebuje(u.Email!, iskani))
                .Select(u => new UporabnikVrstica(
                    u.Id, u.PolnoIme, u.Email!, GlavnaVloga(vlogePoUporabniku[u.Id]), u.Aktiven, u.Ustvarjen))
                .Where(u => string.IsNullOrEmpty(vloga) || u.Vloga == vloga)
                .Where(u => aktiven is null || u.Aktiven == aktiven)
                .OrderBy(u => u.PolnoIme, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public async Task<UporabnikPodrobnostiViewModel?> PodrobnostiAsync(string? id)
        {
            var uporabnik = await NajdiAsync(id);
            if (uporabnik is null)
            {
                return null;
            }

            var zdaj = _cas.GetLocalNow().DateTime;
            var rezervacije = _db.Rezervacije.Where(r => r.UporabnikId == uporabnik.Id);

            return new UporabnikPodrobnostiViewModel
            {
                Id = uporabnik.Id,
                Ime = uporabnik.Ime,
                Priimek = uporabnik.Priimek,
                Email = uporabnik.Email!,
                Telefon = uporabnik.PhoneNumber,
                Vloga = GlavnaVloga(await _uporabniki.GetRolesAsync(uporabnik)),
                Aktiven = uporabnik.Aktiven,
                Ustvarjen = uporabnik.Ustvarjen,
                SteviloRezervacij = await rezervacije.CountAsync(),
                PrihajajoceRezervacije = await rezervacije.CountAsync(
                    r => r.Zacetek >= zdaj && r.Status != StatusRezervacije.Preklicana)
            };
        }

        public async Task<RezultatUpravljanja> SpremeniVlogoAsync(string? id, string vloga, string izvajalecId)
        {
            if (!Vloge.Vse.Contains(vloga))
            {
                return RezultatUpravljanja.Zavrnjeno("Izbrana vloga ne obstaja.");
            }

            var uporabnik = await NajdiAsync(id);
            if (uporabnik is null)
            {
                return RezultatUpravljanja.Neobstojec;
            }

            // Tako administrator ne more po pomoti ostati brez pravic za upravljanje.
            if (uporabnik.Id == izvajalecId)
            {
                return RezultatUpravljanja.Zavrnjeno("Svoje vloge ne morete spremeniti. Za to prosite drugega administratorja.");
            }

            var trenutne = await _uporabniki.GetRolesAsync(uporabnik);
            if (trenutne.Count == 1 && trenutne[0] == vloga)
            {
                return RezultatUpravljanja.Uspesno($"{uporabnik.PolnoIme} že ima vlogo »{vloga}«.");
            }

            // Vsak uporabnik ima natanko eno vlogo.
            var rezultat = await _uporabniki.RemoveFromRolesAsync(uporabnik, trenutne);
            if (rezultat.Succeeded)
            {
                rezultat = await _uporabniki.AddToRoleAsync(uporabnik, vloga);
            }

            if (!rezultat.Succeeded)
            {
                return RezultatUpravljanja.Zavrnjeno(Opis(rezultat));
            }

            return RezultatUpravljanja.Uspesno($"Vloga uporabnika {uporabnik.PolnoIme} je spremenjena v »{vloga}«.");
        }

        public async Task<RezultatUpravljanja> NastaviAktivnostAsync(string? id, bool aktiven, string izvajalecId)
        {
            var uporabnik = await NajdiAsync(id);
            if (uporabnik is null)
            {
                return RezultatUpravljanja.Neobstojec;
            }

            if (uporabnik.Id == izvajalecId)
            {
                return RezultatUpravljanja.Zavrnjeno("Svojega računa ne morete deaktivirati.");
            }

            if (uporabnik.Aktiven == aktiven)
            {
                return RezultatUpravljanja.Uspesno(aktiven
                    ? $"Račun uporabnika {uporabnik.PolnoIme} je že aktiven."
                    : $"Račun uporabnika {uporabnik.PolnoIme} je že deaktiviran.");
            }

            uporabnik.Aktiven = aktiven;
            var rezultat = await _uporabniki.UpdateAsync(uporabnik);

            // Nov varnostni žig razveljavi vse odprte prijave – deaktiviran uporabnik je takoj odjavljen.
            if (rezultat.Succeeded && !aktiven)
            {
                rezultat = await _uporabniki.UpdateSecurityStampAsync(uporabnik);
            }

            if (!rezultat.Succeeded)
            {
                return RezultatUpravljanja.Zavrnjeno(Opis(rezultat));
            }

            return RezultatUpravljanja.Uspesno(aktiven
                ? $"Račun uporabnika {uporabnik.PolnoIme} je znova aktiven."
                : $"Račun uporabnika {uporabnik.PolnoIme} je deaktiviran. Njegovi podatki in rezervacije so ohranjeni.");
        }

        private async Task<ApplicationUser?> NajdiAsync(string? id) =>
            string.IsNullOrEmpty(id) ? null : await _uporabniki.FindByIdAsync(id);

        /// <summary>
        /// Če ima uporabnik več vlog, prikažemo tisto z največ pravicami.
        /// </summary>
        private static string GlavnaVloga(IEnumerable<string> vloge) =>
            Vloge.Vse.LastOrDefault(vloge.Contains) ?? BrezVloge;

        private static bool Vsebuje(string besedilo, string iskano) =>
            besedilo.Contains(iskano, StringComparison.CurrentCultureIgnoreCase);

        private static string Opis(IdentityResult rezultat) =>
            string.Join(" ", rezultat.Errors.Select(e => e.Description));
    }
}
