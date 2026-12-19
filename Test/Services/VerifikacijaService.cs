using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    public enum IzidVerifikacije
    {
        Poslano,
        Potrjeno,
        ZePotrjen,
        ZeUporabljena,
        Neveljavna,
        Potekla,
        NiNajden
    }

    public record RezultatVerifikacije(IzidVerifikacije Izid, string Sporocilo, string? Email = null);

    // Potrditev e-poštnega naslova prek enkratne povezave (US-05).
    public interface IVerifikacijaService
    {
        // Pošlje novo potrditveno povezavo v nabiralnik; prejšnja povezava s tem ne velja več.
        Task<RezultatVerifikacije> PosljiAsync(string uporabnikId, string osnova);

        Task<RezultatVerifikacije> PotrdiAsync(string? uporabnikId, string? zeton);

        Task<bool> JePotrjenAsync(string uporabnikId);
    }

    public class VerifikacijaService : IVerifikacijaService
    {
        public const int VeljavnostUr = 24;
        public const string NeveljavnaPovezava = "Potrditvena povezava ni veljavna. Zahtevajte novo povezavo v svojem profilu.";
        public const string Potekla = "Potrditvena povezava je potekla (velja 24 ur). Zahtevajte novo povezavo v svojem profilu.";
        public const string ZeUporabljena = "Ta povezava ni več veljavna – vaš e-poštni naslov je že potrjen.";
        public const string Zadeva = "Potrdite svoj e-poštni naslov – ŠportRezerviraj";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public VerifikacijaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<RezultatVerifikacije> PosljiAsync(string uporabnikId, string osnova)
        {
            var uporabnik = await _db.Users.FirstOrDefaultAsync(u => u.Id == uporabnikId);
            if (uporabnik is null)
            {
                return new RezultatVerifikacije(IzidVerifikacije.NiNajden, "Uporabnik ne obstaja.");
            }

            if (uporabnik.EmailConfirmed)
            {
                return new RezultatVerifikacije(IzidVerifikacije.ZePotrjen,
                    $"Vaš e-poštni naslov {uporabnik.Email} je že potrjen.", uporabnik.Email);
            }

            var zeton = NovZeton();
            uporabnik.VerifikacijaZeton = Zgostitev(zeton);
            uporabnik.VerifikacijaVelja = Zdaj.AddHours(VeljavnostUr);
            var povezava = $"{osnova.TrimEnd('/')}/Verifikacija/Potrdi?uporabnik={Uri.EscapeDataString(uporabnik.Id)}&zeton={zeton}";
            _db.EPostnaSporocila.Add(new EPostnoSporocilo
            {
                UporabnikId = uporabnik.Id,
                Prejemnik = uporabnik.Email!,
                Zadeva = Zadeva,
                Besedilo = Besedilo(uporabnik.Ime, povezava),
                Poslano = Zdaj
            });
            await _db.SaveChangesAsync();

            return new RezultatVerifikacije(IzidVerifikacije.Poslano,
                $"Povezavo za potrditev e-poštnega naslova smo poslali na {uporabnik.Email}.", uporabnik.Email);
        }

        public async Task<RezultatVerifikacije> PotrdiAsync(string? uporabnikId, string? zeton)
        {
            if (string.IsNullOrWhiteSpace(uporabnikId) || string.IsNullOrWhiteSpace(zeton))
            {
                return new RezultatVerifikacije(IzidVerifikacije.Neveljavna, NeveljavnaPovezava);
            }

            var uporabnik = await _db.Users.FirstOrDefaultAsync(u => u.Id == uporabnikId);
            if (uporabnik is null)
            {
                return new RezultatVerifikacije(IzidVerifikacije.Neveljavna, NeveljavnaPovezava);
            }

            if (!Ujema(uporabnik.VerifikacijaZeton, zeton))
            {
                // Žeton se po uporabi izbriše, zato ponovna uporaba povezave ne uspe.
                return uporabnik.EmailConfirmed
                    ? new RezultatVerifikacije(IzidVerifikacije.ZeUporabljena, ZeUporabljena, uporabnik.Email)
                    : new RezultatVerifikacije(IzidVerifikacije.Neveljavna, NeveljavnaPovezava);
            }

            if (uporabnik.VerifikacijaVelja!.Value < Zdaj)
            {
                return new RezultatVerifikacije(IzidVerifikacije.Potekla, Potekla, uporabnik.Email);
            }

            uporabnik.EmailConfirmed = true;
            uporabnik.EPostaPotrjena = Zdaj;
            uporabnik.VerifikacijaZeton = null;
            uporabnik.VerifikacijaVelja = null;
            await _db.SaveChangesAsync();

            return new RezultatVerifikacije(IzidVerifikacije.Potrjeno,
                $"Hvala! Vaš e-poštni naslov {uporabnik.Email} je potrjen.", uporabnik.Email);
        }

        public Task<bool> JePotrjenAsync(string uporabnikId) =>
            _db.Users.AnyAsync(u => u.Id == uporabnikId && u.EmailConfirmed);

        // Osnovni naslov aplikacije za povezave v sporočilih, npr. https://localhost:5001.
        public static string Osnova(Microsoft.AspNetCore.Http.HttpRequest zahteva) =>
            $"{zahteva.Scheme}://{zahteva.Host}{zahteva.PathBase}";

        public static string Besedilo(string ime, string povezava) =>
            (string.IsNullOrWhiteSpace(ime) ? "Pozdravljeni," : $"Pozdravljeni, {ime},") + "\n\n" +
            "hvala za registracijo v aplikaciji ŠportRezerviraj. Za potrditev e-poštnega naslova odprite spodnjo povezavo:\n\n" +
            povezava + "\n\n" +
            $"Povezava velja {VeljavnostUr} ur in jo lahko uporabite samo enkrat. Če se niste registrirali vi, sporočilo prezrite.\n\n" +
            "Lep pozdrav,\nekipa ŠportRezerviraj";

        // Naključen 256-bitni žeton v šestnajstiški obliki (varen za URL).
        public static string NovZeton() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

        // V bazi hranimo samo zgoščeno vrednost žetona.
        public static string Zgostitev(string zeton) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(zeton)));

        private static bool Ujema(string? hranjen, string zeton) =>
            hranjen is not null &&
            CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hranjen), Encoding.ASCII.GetBytes(Zgostitev(zeton)));
    }
}
