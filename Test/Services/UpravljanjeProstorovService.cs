using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    /// <summary>
    /// Kdo izvaja dejanje: upravljalec lahko ureja samo svoje prostore, administrator vse.
    /// </summary>
    public record Izvajalec(string Id, bool JeAdministrator)
    {
        public static Izvajalec Iz(ClaimsPrincipal uporabnik) =>
            new(uporabnik.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
                uporabnik.IsInRole(Vloge.Administrator));
    }

    public enum IzidProstora
    {
        Uspeh,
        NiNajden,
        Prepovedano,
        Konflikt
    }

    public record RezultatProstora(IzidProstora Izid, SportniProstor? Prostor = null, string? Sporocilo = null)
    {
        public static readonly RezultatProstora Neobstojec = new(IzidProstora.NiNajden, Sporocilo: "Prostor ne obstaja.");

        public static readonly RezultatProstora Tuj =
            new(IzidProstora.Prepovedano, Sporocilo: "Ta prostor upravlja drug upravljalec.");
    }

    /// <summary>
    /// Upravljanje športnih prostorov za upravljalce: dodajanje (US-20), urejanje in brisanje (US-21).
    /// </summary>
    public interface IUpravljanjeProstorovService
    {
        /// <summary>
        /// Prostori, ki jih izvajalec upravlja (administrator vidi vse), tudi neaktivni.
        /// </summary>
        Task<IReadOnlyList<SportniProstor>> MojiProstoriAsync(Izvajalec kdo);

        Task<RezultatProstora> PridobiAsync(int id, Izvajalec kdo);

        Task<SportniProstor> UstvariAsync(ProstorPodatki podatki, Izvajalec kdo);

        Task<RezultatProstora> PosodobiAsync(int id, ProstorPodatki podatki, Izvajalec kdo);

        Task<RezultatProstora> IzbrisiAsync(int id, Izvajalec kdo);
    }

    public class UpravljanjeProstorovService : IUpravljanjeProstorovService
    {
        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public UpravljanjeProstorovService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public async Task<IReadOnlyList<SportniProstor>> MojiProstoriAsync(Izvajalec kdo)
        {
            var prostori = await _db.SportniProstori
                .AsNoTracking()
                .Where(p => kdo.JeAdministrator || p.UpravljalecId == kdo.Id)
                .ToListAsync();

            return prostori.OrderBy(p => p.Naziv, StringComparer.InvariantCultureIgnoreCase).ToList();
        }

        public async Task<RezultatProstora> PridobiAsync(int id, Izvajalec kdo)
        {
            var prostor = await _db.SportniProstori.FindAsync(id);
            if (prostor is null)
            {
                return RezultatProstora.Neobstojec;
            }

            // US-21: urejati sme samo pooblaščeni upravljalec (ali administrator).
            if (!kdo.JeAdministrator && prostor.UpravljalecId != kdo.Id)
            {
                return RezultatProstora.Tuj;
            }

            return new RezultatProstora(IzidProstora.Uspeh, prostor);
        }

        public async Task<SportniProstor> UstvariAsync(ProstorPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var prostor = new SportniProstor { UpravljalecId = kdo.Id };
            podatki.Prenesi(prostor);

            _db.SportniProstori.Add(prostor);
            await _db.SaveChangesAsync();
            return prostor;
        }

        public async Task<RezultatProstora> PosodobiAsync(int id, ProstorPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var rezultat = await PridobiAsync(id, kdo);
            if (rezultat.Izid != IzidProstora.Uspeh)
            {
                return rezultat;
            }

            podatki.Prenesi(rezultat.Prostor!);
            await _db.SaveChangesAsync();
            return rezultat with { Sporocilo = $"Spremembe prostora »{rezultat.Prostor!.Naziv}« so shranjene." };
        }

        public async Task<RezultatProstora> IzbrisiAsync(int id, Izvajalec kdo)
        {
            var rezultat = await PridobiAsync(id, kdo);
            if (rezultat.Izid != IzidProstora.Uspeh)
            {
                return rezultat;
            }

            var prostor = rezultat.Prostor!;
            var zdaj = _cas.GetLocalNow().DateTime;
            var imaPrihajajoce = await _db.Rezervacije.AnyAsync(r =>
                r.SportniProstorId == prostor.Id &&
                r.Zacetek >= zdaj &&
                r.Status != StatusRezervacije.Preklicana);

            // Prostora z rezervacijami ne izbrišemo, da uporabniki ne izgubijo svojih terminov.
            if (imaPrihajajoce)
            {
                return new RezultatProstora(IzidProstora.Konflikt, prostor,
                    $"Prostora »{prostor.Naziv}« ni mogoče izbrisati, ker ima prihajajoče rezervacije. " +
                    "Lahko ga označite kot neaktivnega, da se ne bo več prikazoval v iskanju.");
            }

            _db.SportniProstori.Remove(prostor);
            await _db.SaveChangesAsync();
            return rezultat with { Sporocilo = $"Prostor »{prostor.Naziv}« je izbrisan." };
        }
    }
}
