using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Test.Models;

namespace Test.Data
{
    /// <summary>
    /// Podatkovni kontekst aplikacije. Deduje od IdentityDbContext, zato vsebuje tudi
    /// tabele za uporabnike (ApplicationUser z imenom in priimkom) in vloge.
    /// </summary>
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<SportniProstor> SportniProstori => Set<SportniProstor>();

        public DbSet<Rezervacija> Rezervacije => Set<Rezervacija>();

        public DbSet<Obvestilo> Obvestila => Set<Obvestilo>();

        public DbSet<SlikaProstora> SlikeProstorov => Set<SlikaProstora>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<SportniProstor>(entity =>
            {
                // SQLite ne zna primerjati ali razvrščati tipa decimal, zato ceno hranimo kot REAL.
                entity.Property(p => p.CenaNaUro).HasConversion<double>();
                entity.HasIndex(p => p.Mesto);
            });

            builder.Entity<Rezervacija>(entity =>
            {
                entity.HasOne(r => r.SportniProstor)
                    .WithMany(p => p.Rezervacije)
                    .HasForeignKey(r => r.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(r => new { r.SportniProstorId, r.Zacetek });
            });

            builder.Entity<Obvestilo>(entity =>
            {
                // Obvestilo ostane, tudi če rezervacijo (npr. skupaj s prostorom) izbrišemo (US-16).
                entity.HasOne(o => o.Rezervacija)
                    .WithMany()
                    .HasForeignKey(o => o.RezervacijaId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(o => new { o.UporabnikId, o.Prebrano });
            });

            builder.Entity<SlikaProstora>(entity =>
            {
                // Fotografije izbrišemo skupaj s prostorom (US-08).
                entity.HasOne(s => s.SportniProstor)
                    .WithMany()
                    .HasForeignKey(s => s.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
