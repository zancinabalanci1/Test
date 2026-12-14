using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    /// <summary>
    /// Rezervacija v pregledu upravljalca: kdo je rezerviral, kateri prostor, termin in status.
    /// </summary>
    public record RezervacijaZaUpravljalca(
        int Id,
        int ProstorId,
        string Prostor,
        string Uporabnik,
        string Email,
        DateTime Zacetek,
        DateTime Konec,
        StatusRezervacije Status,
        string StatusOpis,
        decimal Cena,
        string? RazlogZavrnitve);

    public enum IzidOdlocitve
    {
        Uspeh,
        NiNajdena,
        Prepovedano,
        Konflikt,
        Neveljavno
    }

    public record RezultatOdlocitve(IzidOdlocitve Izid, string Sporocilo);

    /// <summary>
    /// Ročno potrjevanje in zavrnitev rezervacij za upravljalce (US-24).
    /// </summary>
    public interface IUpravljanjeRezervacijService
    {
        /// <summary>
        /// Prihajajoče rezervacije prostorov, ki jih izvajalec upravlja (administrator vidi vse).
        /// </summary>
        Task<IReadOnlyList<RezervacijaZaUpravljalca>> PrihajajoceAsync(Izvajalec kdo, bool samoCakajoce);

        Task<RezultatOdlocitve> PotrdiAsync(int id, Izvajalec kdo);

        Task<RezultatOdlocitve> ZavrniAsync(int id, string? razlog, Izvajalec kdo);
    }

    public class UpravljanjeRezervacijService : IUpravljanjeRezervacijService
    {
        public const int NajdaljsiRazlog = 300;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public UpravljanjeRezervacijService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyList<RezervacijaZaUpravljalca>> PrihajajoceAsync(Izvajalec kdo, bool samoCakajoce)
        {
            var zdaj = Zdaj;
            var rezervacije = await _db.Rezervacije
                .AsNoTracking()
                .Include(r => r.SportniProstor)
                .Where(r => kdo.JeAdministrator || r.SportniProstor!.UpravljalecId == kdo.Id)
                .Where(r => r.Zacetek >= zdaj)
                .Where(r => !samoCakajoce || r.Status == StatusRezervacije.NeObdelana)
                .OrderBy(r => r.Zacetek)
                .ToListAsync();

            var idji = rezervacije.Select(r => r.UporabnikId).Distinct().ToList();
            var uporabniki = await _db.Users
                .AsNoTracking()
                .Where(u => idji.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id);

            return rezervacije.Select(r =>
            {
                var uporabnik = uporabniki.GetValueOrDefault(r.UporabnikId);
                return new RezervacijaZaUpravljalca(
                    r.Id,
                    r.SportniProstorId,
                    r.SportniProstor!.Naziv,
                    uporabnik?.PolnoIme ?? "Neznan uporabnik",
                    uporabnik?.Email ?? string.Empty,
                    r.Zacetek,
                    r.Konec,
                    r.Status,
                    r.Status.Opis(),
                    (decimal)(r.Konec - r.Zacetek).TotalHours * r.SportniProstor.CenaNaUro,
                    r.RazlogZavrnitve);
            }).ToList();
        }

        public async Task<RezultatOdlocitve> PotrdiAsync(int id, Izvajalec kdo)
        {
            var (rezervacija, napaka) = await PripraviAsync(id, kdo);
            if (napaka is not null)
            {
                return napaka;
            }

            rezervacija!.Status = StatusRezervacije.Potrjena;
            rezervacija.RazlogZavrnitve = null;
            return await ShraniAsync(rezervacija, VrstaObvestila.Potrjena, "potrjena");
        }

        public async Task<RezultatOdlocitve> ZavrniAsync(int id, string? razlog, Izvajalec kdo)
        {
            razlog = string.IsNullOrWhiteSpace(razlog) ? null : razlog.Trim();
            if (razlog?.Length > NajdaljsiRazlog)
            {
                return new RezultatOdlocitve(IzidOdlocitve.Neveljavno,
                    $"Razlog zavrnitve je lahko dolg največ {NajdaljsiRazlog} znakov.");
            }

            var (rezervacija, napaka) = await PripraviAsync(id, kdo);
            if (napaka is not null)
            {
                return napaka;
            }

            // Zavrnjena rezervacija ni več aktivna, zato je termin spet prost.
            rezervacija!.Status = StatusRezervacije.Zavrnjena;
            rezervacija.RazlogZavrnitve = razlog;
            return await ShraniAsync(rezervacija, VrstaObvestila.Zavrnjena, "zavrnjena");
        }

        /// <summary>
        /// Poišče rezervacijo in preveri, ali sme izvajalec o njej odločati.
        /// </summary>
        private async Task<(Rezervacija? Rezervacija, RezultatOdlocitve? Napaka)> PripraviAsync(int id, Izvajalec kdo)
        {
            var rezervacija = await _db.Rezervacije
                .Include(r => r.SportniProstor)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rezervacija is null)
            {
                return (null, new RezultatOdlocitve(IzidOdlocitve.NiNajdena, "Rezervacija ne obstaja."));
            }

            if (!kdo.JeAdministrator && rezervacija.SportniProstor!.UpravljalecId != kdo.Id)
            {
                return (null, new RezultatOdlocitve(IzidOdlocitve.Prepovedano,
                    "Rezervacija je za prostor, ki ga upravlja drug upravljalec."));
            }

            if (rezervacija.Status != StatusRezervacije.NeObdelana)
            {
                return (null, new RezultatOdlocitve(IzidOdlocitve.Konflikt,
                    $"O rezervaciji #{id} je že odločeno (status: {rezervacija.Status.Opis()})."));
            }

            if (rezervacija.Zacetek < Zdaj)
            {
                return (null, new RezultatOdlocitve(IzidOdlocitve.Konflikt,
                    "Termin je že minil, zato o rezervaciji ni več mogoče odločati."));
            }

            return (rezervacija, null);
        }

        private async Task<RezultatOdlocitve> ShraniAsync(Rezervacija rezervacija, VrstaObvestila vrsta, string odlocitev)
        {
            rezervacija.Obdelano = _cas.GetUtcNow().UtcDateTime;

            // Uporabnik bo ob naslednjem ogledu svojih rezervacij videl obvestilo o odločitvi,
            // obvestilo pa dobi tudi med svoja obvestila (US-16).
            rezervacija.ObvestiloPrebrano = false;
            _db.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, vrsta, Zdaj));
            await _db.SaveChangesAsync();

            var termin = rezervacija.Zacetek.ToString("d. M. yyyy HH:mm", CultureInfo.InvariantCulture);
            return new RezultatOdlocitve(IzidOdlocitve.Uspeh,
                $"Rezervacija #{rezervacija.Id} ({rezervacija.SportniProstor!.Naziv}, {termin}) je {odlocitev}. " +
                "Uporabnik bo o tem obveščen.");
        }
    }
}
