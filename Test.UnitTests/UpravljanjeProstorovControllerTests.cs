using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    /// <summary>
    /// Lažna storitev za upravljanje prostorov – uporabljata jo testi MVC in API kontrolerja.
    /// </summary>
    internal sealed class LaznoUpravljanjeProstorov : IUpravljanjeProstorovService
    {
        public static readonly SportniProstor Prostor = new()
        {
            Id = 5,
            Naziv = "Telovadnica Tabor",
            Naslov = "Ljubljanska 10",
            Mesto = "Maribor",
            Kapaciteta = 60,
            CenaNaUro = 35m
        };

        public RezultatProstora Rezultat { get; set; } = new(IzidProstora.Uspeh, Prostor, "Shranjeno.");
        public Izvajalec? PrejetiIzvajalec { get; private set; }
        public ProstorPodatki? PrejetiPodatki { get; private set; }
        public int? PrejetiId { get; private set; }

        public Task<IReadOnlyList<SportniProstor>> MojiProstoriAsync(Izvajalec kdo)
        {
            PrejetiIzvajalec = kdo;
            return Task.FromResult<IReadOnlyList<SportniProstor>>([Prostor]);
        }

        public Task<RezultatProstora> PridobiAsync(int id, Izvajalec kdo)
        {
            (PrejetiId, PrejetiIzvajalec) = (id, kdo);
            return Task.FromResult(Rezultat);
        }

        public Task<SportniProstor> UstvariAsync(ProstorPodatki podatki, Izvajalec kdo)
        {
            (PrejetiPodatki, PrejetiIzvajalec) = (podatki, kdo);
            return Task.FromResult(Prostor);
        }

        public Task<RezultatProstora> PosodobiAsync(int id, ProstorPodatki podatki, Izvajalec kdo)
        {
            (PrejetiId, PrejetiPodatki, PrejetiIzvajalec) = (id, podatki, kdo);
            return Task.FromResult(Rezultat);
        }

        public Task<RezultatProstora> IzbrisiAsync(int id, Izvajalec kdo)
        {
            (PrejetiId, PrejetiIzvajalec) = (id, kdo);
            return Task.FromResult(Rezultat);
        }
    }

    internal sealed class PrazenTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }

    [TestClass]
    public sealed class UpravljanjeProstorovControllerTests
    {
        private static UpravljanjeProstorovController Kontroler(LaznoUpravljanjeProstorov upravljanje)
        {
            var uporabnik = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "marko"), new Claim(ClaimTypes.Role, Vloge.Upravljalec)], "Test"));
            var http = new DefaultHttpContext { User = uporabnik };

            return new UpravljanjeProstorovController(upravljanje)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontroler_SamoUpravljalecInAdministrator()
        {
            var avtorizacija = typeof(UpravljanjeProstorovController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.AreEqual("Upravljalec,Administrator", avtorizacija?.Roles);
        }

        [TestMethod]
        public async Task Test_Index_PrikazeMojeProstore()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();

            var rezultat = await Kontroler(upravljanje).Index() as ViewResult;

            Assert.HasCount(1, (IReadOnlyList<SportniProstor>)rezultat!.Model!);
            Assert.AreEqual(new Izvajalec("marko", false), upravljanje.PrejetiIzvajalec);
        }

        [TestMethod]
        public void Test_Dodaj_Get_PrazenObrazec()
        {
            var rezultat = Kontroler(new LaznoUpravljanjeProstorov()).Dodaj() as ViewResult;

            Assert.IsInstanceOfType<ProstorPodatki>(rezultat?.Model);
        }

        [TestMethod]
        public async Task Test_Dodaj_NeveljavniPodatki_PonovnoObrazec()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();
            var controller = Kontroler(upravljanje);
            controller.ModelState.AddModelError("Naziv", "Naziv je obvezen.");
            var model = new ProstorPodatki();

            var rezultat = await controller.Dodaj(model) as ViewResult;

            Assert.AreSame(model, rezultat?.Model);
            Assert.IsNull(upravljanje.PrejetiPodatki);
        }

        [TestMethod]
        public async Task Test_Dodaj_VeljavniPodatki_ShraniInPreusmeri()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();
            var controller = Kontroler(upravljanje);
            var model = new ProstorPodatki { Naziv = "Nova" };

            var rezultat = await controller.Dodaj(model) as RedirectToActionResult;

            Assert.AreEqual(nameof(UpravljanjeProstorovController.Index), rezultat?.ActionName);
            Assert.AreSame(model, upravljanje.PrejetiPodatki);
            Assert.AreEqual("Prostor »Telovadnica Tabor« je dodan in že viden v iskanju.",
                controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Uredi_Get_NapolniObrazec()
        {
            var controller = Kontroler(new LaznoUpravljanjeProstorov());

            var rezultat = await controller.Uredi(5) as ViewResult;

            Assert.AreEqual("Telovadnica Tabor", (rezultat?.Model as ProstorPodatki)?.Naziv);
            Assert.AreEqual(5, controller.ViewData[UpravljanjeProstorovController.KljucId]);
        }

        [TestMethod]
        public async Task Test_Uredi_Get_Neobstojec_NotFound()
        {
            var upravljanje = new LaznoUpravljanjeProstorov { Rezultat = RezultatProstora.Neobstojec };

            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(upravljanje).Uredi(9));
        }

        [TestMethod]
        public async Task Test_Uredi_Get_TujProstor_Forbid()
        {
            var upravljanje = new LaznoUpravljanjeProstorov { Rezultat = RezultatProstora.Tuj };

            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(upravljanje).Uredi(5));
        }

        [TestMethod]
        public async Task Test_Uredi_Post_NeveljavniPodatki()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();
            var controller = Kontroler(upravljanje);
            controller.ModelState.AddModelError("Mesto", "Mesto je obvezno.");

            var rezultat = await controller.Uredi(5, new ProstorPodatki()) as ViewResult;

            Assert.IsNotNull(rezultat);
            Assert.AreEqual(5, controller.ViewData[UpravljanjeProstorovController.KljucId]);
            Assert.IsNull(upravljanje.PrejetiPodatki);
        }

        [TestMethod]
        public async Task Test_Uredi_Post_Shrani()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();
            var controller = Kontroler(upravljanje);

            var rezultat = await controller.Uredi(5, new ProstorPodatki()) as RedirectToActionResult;

            Assert.AreEqual(nameof(UpravljanjeProstorovController.Index), rezultat?.ActionName);
            Assert.AreEqual(5, upravljanje.PrejetiId);
            Assert.AreEqual("Shranjeno.", controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Uredi_Post_TujProstor_Forbid()
        {
            var upravljanje = new LaznoUpravljanjeProstorov { Rezultat = RezultatProstora.Tuj };

            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(upravljanje).Uredi(5, new ProstorPodatki()));
        }

        [TestMethod]
        public async Task Test_Izbrisi_Uspeh_Sporocilo()
        {
            var controller = Kontroler(new LaznoUpravljanjeProstorov());

            var rezultat = await controller.Izbrisi(5) as RedirectToActionResult;

            Assert.AreEqual(nameof(UpravljanjeProstorovController.Index), rezultat?.ActionName);
            Assert.AreEqual("Shranjeno.", controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Izbrisi_Konflikt_Napaka()
        {
            var upravljanje = new LaznoUpravljanjeProstorov
            {
                Rezultat = new RezultatProstora(IzidProstora.Konflikt, Sporocilo: "Ima rezervacije.")
            };
            var controller = Kontroler(upravljanje);

            Assert.IsInstanceOfType<RedirectToActionResult>(await controller.Izbrisi(5));
            Assert.AreEqual("Ima rezervacije.", controller.TempData[UporabnikiController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Izbrisi_Neobstojec_NotFound()
        {
            var upravljanje = new LaznoUpravljanjeProstorov { Rezultat = RezultatProstora.Neobstojec };

            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(upravljanje).Izbrisi(5));
        }
    }
}
