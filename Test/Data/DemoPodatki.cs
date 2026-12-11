using Microsoft.AspNetCore.Identity;
using Test.Models;

namespace Test.Data
{
    /// <summary>
    /// Vloge in demo računi z nekaj rezervacijami, da je aplikacija po vsakem zagonu
    /// (tudi na Azure, kjer se baza ob deployu ustvari na novo) pripravljena za predstavitev.
    /// Gesla so namenoma javna – gre samo za demo račune.
    /// </summary>
    public static class DemoPodatki
    {
        public const string GesloDemo = "Demo1234";

        public static readonly (string Email, string Ime, string Priimek, string Vloga)[] Racuni =
        [
            ("uporabnik@demo.si", "Ana", "Novak", Vloge.Uporabnik),
            ("upravljalec@demo.si", "Marko", "Kranjc", Vloge.Upravljalec),
            ("admin@demo.si", "Admin", "Sistema", Vloge.Administrator)
        ];

        public static async Task NapolniAsync(
            ApplicationDbContext db,
            UserManager<ApplicationUser> uporabniki,
            RoleManager<IdentityRole> vloge,
            TimeProvider cas)
        {
            foreach (var vloga in Vloge.Vse)
            {
                if (!await vloge.RoleExistsAsync(vloga))
                {
                    await vloge.CreateAsync(new IdentityRole(vloga));
                }
            }

            foreach (var (email, ime, priimek, vloga) in Racuni)
            {
                if (await uporabniki.FindByEmailAsync(email) is not null)
                {
                    continue;
                }

                var uporabnik = new ApplicationUser { UserName = email, Email = email, Ime = ime, Priimek = priimek };
                await uporabniki.CreateAsync(uporabnik, GesloDemo);
                await uporabniki.AddToRoleAsync(uporabnik, vloga);
            }

            await DodajDemoRezervacijeAsync(db, uporabniki, cas);
        }

        private static async Task DodajDemoRezervacijeAsync(
            ApplicationDbContext db, UserManager<ApplicationUser> uporabniki, TimeProvider cas)
        {
            if (db.Rezervacije.Any() || !db.SportniProstori.Any())
            {
                return;
            }

            var ana = await uporabniki.FindByEmailAsync(Racuni[0].Email);
            var prostori = db.SportniProstori.OrderBy(p => p.Id).Take(2).ToList();
            var danes = DateOnly.FromDateTime(cas.GetLocalNow().DateTime);

            Rezervacija Rezervacija(SportniProstor prostor, int cezDni, int ure, StatusRezervacije status)
            {
                // Začetek je ob odprtju prostora, da je termin vedno znotraj delovnega časa.
                var zacetek = danes.AddDays(cezDni).ToDateTime(prostor.DelovniCasOd);
                return new Rezervacija
                {
                    SportniProstorId = prostor.Id,
                    UporabnikId = ana!.Id,
                    Zacetek = zacetek,
                    Konec = zacetek.AddHours(ure),
                    Status = status
                };
            }

            db.Rezervacije.AddRange(
                Rezervacija(prostori[0], 2, 2, StatusRezervacije.Potrjena),
                Rezervacija(prostori[^1], 5, 1, StatusRezervacije.NeObdelana),
                Rezervacija(prostori[0], -3, 1, StatusRezervacije.Potrjena),
                Rezervacija(prostori[^1], 1, 1, StatusRezervacije.Preklicana));
            await db.SaveChangesAsync();
        }
    }
}
