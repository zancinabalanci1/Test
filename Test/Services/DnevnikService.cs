using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    // Revizijska sled pomembnih sprememb v sistemu (US-41).
    public interface IDnevnikService
    {
        Task ZapisiAsync(HttpContext kontekst);

        Task<StranDnevnika> PregledAsync(DnevnikFilter filter);
    }

    public class DnevnikService : IDnevnikService
    {
        public const string Neprijavljen = "neprijavljen uporabnik";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public DnevnikService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public async Task ZapisiAsync(HttpContext kontekst)
        {
            var uporabnik = kontekst.User;
            var vrednosti = kontekst.Request.RouteValues;
            _db.Dnevnik.Add(new ZapisDnevnika
            {
                Cas = _cas.GetLocalNow().DateTime,
                UporabnikId = uporabnik.FindFirstValue(ClaimTypes.NameIdentifier),
                Uporabnik = uporabnik.Identity?.Name ?? Neprijavljen,
                Metoda = kontekst.Request.Method,
                Pot = Skrajsaj(kontekst.Request.Path.HasValue ? kontekst.Request.Path.Value! : "/", 300),
                Akcija = Skrajsaj($"{vrednosti["controller"]}/{vrednosti["action"]}", 150),
                Status = kontekst.Response.StatusCode
            });
            await _db.SaveChangesAsync();
        }

        public async Task<StranDnevnika> PregledAsync(DnevnikFilter filter)
        {
            ArgumentNullException.ThrowIfNull(filter);

            var poizvedba = _db.Dnevnik.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(filter.Iskanje))
            {
                var iskanje = filter.Iskanje.Trim().ToLower();
                poizvedba = poizvedba.Where(z =>
                    z.Uporabnik.ToLower().Contains(iskanje) || z.Akcija.ToLower().Contains(iskanje) || z.Pot.ToLower().Contains(iskanje));
            }

            if (filter.Od is DateOnly od)
            {
                var odCas = od.ToDateTime(TimeOnly.MinValue);
                poizvedba = poizvedba.Where(z => z.Cas >= odCas);
            }

            if (filter.Do is DateOnly doo)
            {
                var doCas = doo.AddDays(1).ToDateTime(TimeOnly.MinValue);
                poizvedba = poizvedba.Where(z => z.Cas < doCas);
            }

            if (filter.SamoNeuspesni)
            {
                poizvedba = poizvedba.Where(z => z.Status >= 400);
            }

            var skupaj = await poizvedba.CountAsync();
            var strani = Math.Max(1, (skupaj + DnevnikFilter.NaStran - 1) / DnevnikFilter.NaStran);
            var stran = Math.Min(filter.Stran, strani);
            var zapisi = await poizvedba
                .OrderByDescending(z => z.Cas).ThenByDescending(z => z.Id)
                .Skip((stran - 1) * DnevnikFilter.NaStran)
                .Take(DnevnikFilter.NaStran)
                .Select(z => new ZapisDnevnikaDto(z.Id, z.Cas, z.UporabnikId, z.Uporabnik, z.Metoda, z.Pot, z.Akcija, z.Status, z.Status < 400))
                .ToListAsync();
            return new StranDnevnika(zapisi, skupaj, stran, strani);
        }

        private static string Skrajsaj(string besedilo, int najvec) => besedilo.Length <= najvec ? besedilo : besedilo[..najvec];
    }

    // Po vsakem zahtevku, ki spreminja podatke (POST, PUT, PATCH, DELETE), zapiše revizijsko sled.
    public class RevizijskaSledMiddleware
    {
        private static readonly HashSet<string> Spremembe = new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "PATCH", "DELETE" };

        private readonly RequestDelegate _naslednji;

        public RevizijskaSledMiddleware(RequestDelegate naslednji)
        {
            _naslednji = naslednji;
        }

        public async Task InvokeAsync(HttpContext kontekst, IDnevnikService dnevnik)
        {
            await _naslednji(kontekst);
            if (Spremembe.Contains(kontekst.Request.Method))
            {
                await dnevnik.ZapisiAsync(kontekst);
            }
        }
    }
}
