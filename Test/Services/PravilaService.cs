using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidPravil
    {
        Uspeh,
        NiNajden,
        Prepovedano
    }

    public record RezultatPravil(IzidPravil Izid, string Sporocilo, SportniProstor? Prostor = null);

    // Pravila uporabe in pomembne informacije prostora, ki se pošljejo ob rezervaciji (US-36).
    public interface IPravilaService
    {
        // Pravila aktivnega prostora za vse obiskovalce ali null.
        Task<SportniProstor?> JavnaAsync(int prostorId);

        // Prostor za urejanje pravil (upravljalec prostora ali administrator).
        Task<RezultatPravil> PridobiAsync(int prostorId, Izvajalec kdo);

        Task<RezultatPravil> ShraniAsync(int prostorId, PravilaPodatki podatki, Izvajalec kdo);
    }

    public class PravilaService : IPravilaService
    {
        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public PravilaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public Task<SportniProstor?> JavnaAsync(int prostorId) =>
            _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);

        public async Task<RezultatPravil> PridobiAsync(int prostorId, Izvajalec kdo)
        {
            var prostor = await _db.SportniProstori.FirstOrDefaultAsync(p => p.Id == prostorId);
            if (prostor is null)
            {
                return new RezultatPravil(IzidPravil.NiNajden, RezultatProstora.Neobstojec.Sporocilo!);
            }

            return !kdo.JeAdministrator && prostor.UpravljalecId != kdo.Id
                ? new RezultatPravil(IzidPravil.Prepovedano, RezultatProstora.Tuj.Sporocilo!)
                : new RezultatPravil(IzidPravil.Uspeh, string.Empty, prostor);
        }

        public async Task<RezultatPravil> ShraniAsync(int prostorId, PravilaPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var rezultat = await PridobiAsync(prostorId, kdo);
            if (rezultat.Izid != IzidPravil.Uspeh)
            {
                return rezultat;
            }

            var prostor = rezultat.Prostor!;
            prostor.PravilaUporabe = Ocisti(podatki.PravilaUporabe);
            prostor.PomembneInformacije = Ocisti(podatki.PomembneInformacije);
            prostor.PravilaPosodobljena = _cas.GetLocalNow().DateTime;
            await _db.SaveChangesAsync();

            var sporocilo = prostor.PravilaUporabe is null && prostor.PomembneInformacije is null
                ? $"Pravila za »{prostor.Naziv}« so odstranjena. Potrdila rezervacij bodo vsebovala le osnovne podatke o prostoru."
                : $"Pravila za »{prostor.Naziv}« so shranjena. Uporabniki jih bodo prejeli v potrdilu ob vsaki novi rezervaciji.";
            return new RezultatPravil(IzidPravil.Uspeh, sporocilo, prostor);
        }

        // Odstrani prazne vrstice in presledke na robovih; prazno besedilo pomeni »brez pravil«.
        public static string? Ocisti(string? besedilo)
        {
            if (string.IsNullOrWhiteSpace(besedilo))
            {
                return null;
            }

            var vrstice = besedilo.ReplaceLineEndings("\n").Split('\n')
                .Select(v => v.Trim())
                .Where(v => v.Length > 0);
            return string.Join("\n", vrstice);
        }

        // Pravila kot seznam vrstic za prikaz.
        public static IReadOnlyList<string> Vrstice(string? besedilo) =>
            Ocisti(besedilo)?.Split('\n') ?? [];
    }
}
