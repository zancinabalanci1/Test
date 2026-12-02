using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.UnitTests
{
    /// <summary>
    /// Pomožni razred: vsak test dobi svojo, prazno SQLite bazo v pomnilniku.
    /// Baza obstaja, dokler je povezava odprta (Dispose jo zapre).
    /// </summary>
    internal sealed class TestnaBaza : IDisposable
    {
        private readonly SqliteConnection _povezava;

        public TestnaBaza()
        {
            _povezava = new SqliteConnection("DataSource=:memory:");
            _povezava.Open();

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(_povezava)
                .Options;

            Kontekst = new ApplicationDbContext(options);
            Kontekst.Database.EnsureCreated();
        }

        public ApplicationDbContext Kontekst { get; }

        public SportniProstor Dodaj(
            string naziv,
            string mesto = "Maribor",
            string naslov = "Glavna ulica 1",
            TipProstora tip = TipProstora.Telovadnica,
            decimal cena = 20m,
            int kapaciteta = 20,
            bool aktiven = true)
        {
            var prostor = new SportniProstor
            {
                Naziv = naziv,
                Mesto = mesto,
                Naslov = naslov,
                Tip = tip,
                CenaNaUro = cena,
                Kapaciteta = kapaciteta,
                Aktiven = aktiven
            };

            Kontekst.SportniProstori.Add(prostor);
            Kontekst.SaveChanges();
            return prostor;
        }

        public void Dispose()
        {
            Kontekst.Dispose();
            _povezava.Dispose();
        }
    }
}
