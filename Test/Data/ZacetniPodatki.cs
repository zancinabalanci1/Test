using Test.Models;

namespace Test.Data
{
    // Napolni prazno bazo z začetnimi prostori.
    public static class ZacetniPodatki
    {
        public static void Napolni(ApplicationDbContext db)
        {
            ArgumentNullException.ThrowIfNull(db);

            if (db.SportniProstori.Any())
            {
                return;
            }

            db.SportniProstori.AddRange(Prostori());
            db.SaveChanges();
        }

        public static IReadOnlyList<SportniProstor> Prostori() =>
        [
            new SportniProstor
            {
                Naziv = "Telovadnica Tabor",
                Opis = "Velika šolska telovadnica s parketom, primerna za košarko, odbojko in rekreacijo.",
                Naslov = "Ljubljanska ulica 10",
                Mesto = "Maribor",
                Tip = TipProstora.Telovadnica,
                Kapaciteta = 60,
                CenaNaUro = 35m,
                DelovniCasOd = new TimeOnly(16, 0),
                DelovniCasDo = new TimeOnly(22, 0),
                NajdaljseTrajanjeUr = 3,
                PravilaUporabe = "Vstop v telovadnico je dovoljen samo v čistih športnih copatih.\n" +
                    "Hrana in pijača (razen vode) v telovadnici nista dovoljeni.\n" +
                    "Po uporabi rekvizite pospravite na svoje mesto.",
                PomembneInformacije = "Vhod skozi stranska vrata šole. Parkiranje je na šolskem parkirišču."
            },
            new SportniProstor
            {
                Naziv = "Športna dvorana Lent",
                Opis = "Večnamenska dvorana s tribuno za 300 gledalcev, primerna za tekme in dogodke.",
                Naslov = "Usnjarska ulica 5",
                Mesto = "Maribor",
                Tip = TipProstora.SportnaDvorana,
                Kapaciteta = 300,
                CenaNaUro = 80m,
                DelovniCasOd = new TimeOnly(8, 0),
                DelovniCasDo = new TimeOnly(23, 0),
                NajdaljseTrajanjeUr = 4,
                PravilaUporabe = "Pridite najmanj 10 minut pred začetkom termina.\n" +
                    "Na igrišče samo v športni obutvi, ki ne pušča sledi.\n" +
                    "Garderobe izpraznite najkasneje 15 minut po koncu termina.",
                PomembneInformacije = "Ključ garderobe dobite na recepciji ob glavnem vhodu."
            },
            new SportniProstor
            {
                Naziv = "Nogometno igrišče Tezno",
                Opis = "Igrišče z umetno travo in razsvetljavo za večerne termine.",
                Naslov = "Ptujska cesta 120",
                Mesto = "Maribor",
                Tip = TipProstora.NogometnoIgrisce,
                Kapaciteta = 30,
                CenaNaUro = 50m,
                DelovniCasOd = new TimeOnly(9, 0),
                DelovniCasDo = new TimeOnly(22, 0),
                NajdaljseTrajanjeUr = 2
            },
            new SportniProstor
            {
                Naziv = "Teniški center Pristan",
                Opis = "Štiri peščena teniška igrišča, izposoja loparjev na recepciji.",
                Naslov = "Mladinska ulica 3",
                Mesto = "Maribor",
                Tip = TipProstora.TeniskoIgrisce,
                Kapaciteta = 4,
                CenaNaUro = 15m,
                DelovniCasOd = new TimeOnly(7, 0),
                DelovniCasDo = new TimeOnly(21, 0),
                NajdaljseTrajanjeUr = 2
            },
            new SportniProstor
            {
                Naziv = "Košarkarsko igrišče Tivoli",
                Opis = "Zunanje asfaltno igrišče z dvema košema.",
                Naslov = "Celovška cesta 25",
                Mesto = "Ljubljana",
                Tip = TipProstora.KosarkarskoIgrisce,
                Kapaciteta = 12,
                CenaNaUro = 10m,
                DelovniCasOd = new TimeOnly(8, 0),
                DelovniCasDo = new TimeOnly(20, 0),
                NajdaljseTrajanjeUr = 2
            },
            new SportniProstor
            {
                Naziv = "Fitnes Bežigrad",
                Opis = "Fitnes z napravami za moč in kardio, možnost najema celotnega prostora.",
                Naslov = "Dunajska cesta 80",
                Mesto = "Ljubljana",
                Tip = TipProstora.Fitnes,
                Kapaciteta = 25,
                CenaNaUro = 40m,
                DelovniCasOd = new TimeOnly(6, 0),
                DelovniCasDo = new TimeOnly(23, 0),
                NajdaljseTrajanjeUr = 3
            },
            new SportniProstor
            {
                Naziv = "Odbojkarsko igrišče ob Savinji",
                Opis = "Igrišče za odbojko na mivki ob reki.",
                Naslov = "Savinjsko nabrežje 2",
                Mesto = "Celje",
                Tip = TipProstora.OdbojkarskoIgrisce,
                Kapaciteta = 12,
                CenaNaUro = 12m,
                DelovniCasOd = new TimeOnly(9, 0),
                DelovniCasDo = new TimeOnly(21, 0),
                NajdaljseTrajanjeUr = 2
            },
            new SportniProstor
            {
                Naziv = "Mestni bazen Celje",
                Opis = "25-metrski pokriti bazen, najem posameznih prog za klube.",
                Naslov = "Partizanska cesta 14",
                Mesto = "Celje",
                Tip = TipProstora.Bazen,
                Kapaciteta = 80,
                CenaNaUro = 60m,
                DelovniCasOd = new TimeOnly(6, 0),
                DelovniCasDo = new TimeOnly(21, 0),
                NajdaljseTrajanjeUr = 4
            }
        ];
    }
}
