using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public class ProstorService : IProstorService
    {
        // Primerjava, ki pravilno obravnava šumnike (č, š, ž) – SQLite tega sam ne zna.
        private static readonly StringComparer PrimerjavaImen = StringComparer.InvariantCultureIgnoreCase;

        private readonly ApplicationDbContext _db;

        public ProstorService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IReadOnlyList<SportniProstor>> IsciAsync(IskanjeProstorov iskanje)
        {
            ArgumentNullException.ThrowIfNull(iskanje);

            // 1. Pogoje, ki jih zna baza, izvedemo v SQL.
            IQueryable<SportniProstor> poizvedba = _db.SportniProstori
                .AsNoTracking()
                .Where(p => p.Aktiven);

            if (!string.IsNullOrWhiteSpace(iskanje.Mesto))
            {
                var mesto = iskanje.Mesto.Trim();
                poizvedba = poizvedba.Where(p => p.Mesto == mesto);
            }

            if (iskanje.Tip.HasValue)
            {
                var tip = iskanje.Tip.Value;
                poizvedba = poizvedba.Where(p => p.Tip == tip);
            }

            if (iskanje.MaxCena is decimal maxCena && maxCena >= 0)
            {
                poizvedba = poizvedba.Where(p => p.CenaNaUro <= maxCena);
            }

            if (iskanje.MinKapaciteta is int minKapaciteta && minKapaciteta > 0)
            {
                poizvedba = poizvedba.Where(p => p.Kapaciteta >= minKapaciteta);
            }

            IEnumerable<SportniProstor> rezultat = await poizvedba.ToListAsync();

            // 2. Iskanje po besedilu (naziv / naslov / mesto) – neobčutljivo na velike črke in šumnike.
            if (!string.IsNullOrWhiteSpace(iskanje.Iskanje))
            {
                var besedilo = iskanje.Iskanje.Trim();
                rezultat = rezultat.Where(p =>
                    p.Naziv.Contains(besedilo, StringComparison.OrdinalIgnoreCase) ||
                    p.Naslov.Contains(besedilo, StringComparison.OrdinalIgnoreCase) ||
                    p.Mesto.Contains(besedilo, StringComparison.OrdinalIgnoreCase));
            }

            // 3. Razvrščanje.
            rezultat = iskanje.Razvrsti switch
            {
                RazvrstiPo.CenaNarascajoce => rezultat.OrderBy(p => p.CenaNaUro).ThenBy(p => p.Naziv, PrimerjavaImen),
                RazvrstiPo.CenaPadajoce => rezultat.OrderByDescending(p => p.CenaNaUro).ThenBy(p => p.Naziv, PrimerjavaImen),
                RazvrstiPo.Kapaciteta => rezultat.OrderByDescending(p => p.Kapaciteta).ThenBy(p => p.Naziv, PrimerjavaImen),
                _ => rezultat.OrderBy(p => p.Naziv, PrimerjavaImen)
            };

            return rezultat.ToList();
        }

        public async Task<SportniProstor?> PridobiAsync(int id)
        {
            return await _db.SportniProstori
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id && p.Aktiven);
        }

        public async Task<IReadOnlyList<string>> PridobiMestaAsync()
        {
            var mesta = await _db.SportniProstori
                .AsNoTracking()
                .Where(p => p.Aktiven)
                .Select(p => p.Mesto)
                .Distinct()
                .ToListAsync();

            return mesta.Order(PrimerjavaImen).ToList();
        }
    }
}
