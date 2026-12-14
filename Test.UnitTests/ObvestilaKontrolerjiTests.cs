using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewComponents;
using Test.ViewModels;

namespace Test.UnitTests
{
    /// <summary>
    /// Stran z obvestili, zvonček v meniju in REST API /api/obvestila (US-16).
    /// </summary>
    [TestClass]
    public sealed class ObvestilaKontrolerjiTests
    {
        private sealed class LaznaObvestila : IObvestilaService
        {
            public bool Uspeh { get; set; } = true;
            public int Stevilo { get; set; } = 3;
            public string? PrejetiUporabnik { get; private set; }
            public int? PrejetId { get; private set; }

            public Task<IReadOnlyList<Obvestilo>> PridobiAsync(string uporabnikId)
            {
                PrejetiUporabnik = uporabnikId;
                return Task.FromResult<IReadOnlyList<Obvestilo>>(
                [
                    new Obvestilo
                    {
                        Id = 4, UporabnikId = uporabnikId, RezervacijaId = 7, Vrsta = VrstaObvestila.Opomnik,
                        Naslov = "Opomnik na termin", Besedilo = "Jutri ob 10:00 …", Ustvarjeno = new DateTime(2026, 12, 14, 10, 0, 0)
                    }
                ]);
            }

            public Task<int> SteviloNeprebranihAsync(string uporabnikId)
            {
                PrejetiUporabnik = uporabnikId;
                return Task.FromResult(Stevilo);
            }

            public Task<bool> OznaciPrebranoAsync(int id, string uporabnikId) => Zabelezi(id, uporabnikId);

            public Task<int> OznaciVsaPrebranaAsync(string uporabnikId)
            {
                PrejetiUporabnik = uporabnikId;
                return Task.FromResult(Stevilo);
            }

            public Task<bool> IzbrisiAsync(int id, string uporabnikId) => Zabelezi(id, uporabnikId);

            public Task<int> UstvariOpomnikeAsync(string uporabnikId) => throw new NotSupportedException();

            private Task<bool> Zabelezi(int id, string uporabnikId)
            {
                (PrejetId, PrejetiUporabnik) = (id, uporabnikId);
                return Task.FromResult(Uspeh);
            }
        }

        private static HttpContext Http(string? id = "ana") => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(id is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"))
        };

        // ---------- MVC: /Obvestila ----------

        private static ObvestilaController Mvc(LaznaObvestila obvestila, string? id = "ana")
        {
            var http = Http(id);
            return new ObvestilaController(obvestila)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Mvc_ZahtevaPrijavo()
        {
            Assert.IsNotNull(typeof(ObvestilaController).GetCustomAttribute<AuthorizeAttribute>());
        }

        [TestMethod]
        public async Task Test_Mvc_Index()
        {
            var obvestila = new LaznaObvestila();

            var model = (await Mvc(obvestila).Index() as ViewResult)?.Model as IReadOnlyList<Obvestilo>;

            Assert.AreEqual(4, model?.Single().Id);
            Assert.AreEqual("ana", obvestila.PrejetiUporabnik);
        }

        [TestMethod]
        public async Task Test_Mvc_BrezIdentitete_PrazenUporabnik()
        {
            var obvestila = new LaznaObvestila();

            await Mvc(obvestila, id: null).Index();

            Assert.AreEqual(string.Empty, obvestila.PrejetiUporabnik);
        }

        [TestMethod]
        public async Task Test_Mvc_Prebrano()
        {
            var obvestila = new LaznaObvestila();

            var rezultat = await Mvc(obvestila).Prebrano(4) as RedirectToActionResult;

            Assert.AreEqual(nameof(ObvestilaController.Index), rezultat?.ActionName);
            Assert.AreEqual((4, "ana"), (obvestila.PrejetId, obvestila.PrejetiUporabnik));

            obvestila.Uspeh = false;
            Assert.IsInstanceOfType<NotFoundResult>(await Mvc(obvestila).Prebrano(99));
        }

        [TestMethod]
        [DataRow(3, "Vsa obvestila so označena kot prebrana (3).")]
        [DataRow(0, "Ni neprebranih obvestil.")]
        public async Task Test_Mvc_VsaPrebrana(int stevilo, string sporocilo)
        {
            var controller = Mvc(new LaznaObvestila { Stevilo = stevilo });

            Assert.IsInstanceOfType<RedirectToActionResult>(await controller.VsaPrebrana());
            Assert.AreEqual(sporocilo, controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Mvc_Izbrisi()
        {
            var obvestila = new LaznaObvestila();
            var controller = Mvc(obvestila);

            Assert.IsInstanceOfType<RedirectToActionResult>(await controller.Izbrisi(4));
            Assert.AreEqual("Obvestilo je izbrisano.", controller.TempData[RacunController.KljucSporocila]);

            obvestila.Uspeh = false;
            Assert.IsInstanceOfType<NotFoundResult>(await Mvc(obvestila).Izbrisi(4));
        }

        // ---------- Zvonček v meniju ----------

        private static ZvoncekObvestilViewComponent Zvoncek(LaznaObvestila obvestila, string? id)
        {
            var viewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary());
            return new ZvoncekObvestilViewComponent(obvestila)
            {
                ViewComponentContext = new ViewComponentContext
                {
                    ViewContext = new ViewContext { HttpContext = Http(id), ViewData = viewData }
                }
            };
        }

        [TestMethod]
        public async Task Test_Zvoncek_PrijavljenUporabnik_SteviloNeprebranih()
        {
            var obvestila = new LaznaObvestila { Stevilo = 2 };

            var rezultat = await Zvoncek(obvestila, "ana").InvokeAsync() as ViewViewComponentResult;

            Assert.AreEqual(2, rezultat?.ViewData?.Model);
            Assert.AreEqual("ana", obvestila.PrejetiUporabnik);
        }

        [TestMethod]
        public async Task Test_Zvoncek_Anonimen_NicNePrikaze()
        {
            var obvestila = new LaznaObvestila();

            var rezultat = await Zvoncek(obvestila, null).InvokeAsync() as ContentViewComponentResult;

            Assert.AreEqual(string.Empty, rezultat?.Content);
            Assert.IsNull(obvestila.PrejetiUporabnik);
        }

        // ---------- API: /api/obvestila ----------

        private static ObvestilaApiController Api(LaznaObvestila obvestila, string? id = "ana") =>
            new(obvestila) { ControllerContext = new ControllerContext { HttpContext = Http(id) } };

        private static void PreveriNiNajdeno(IActionResult rezultat)
        {
            var napaka = rezultat as ObjectResult;
            Assert.AreEqual(StatusCodes.Status404NotFound, napaka?.StatusCode);
            Assert.AreEqual(ObvestilaApiController.NeobstojeceObvestilo, (napaka?.Value as ProblemDetails)?.Title);
        }

        [TestMethod]
        public void Test_Api_ZahtevaPrijavo()
        {
            Assert.IsNotNull(typeof(ObvestilaApiController).GetCustomAttribute<AuthorizeAttribute>());
        }

        [TestMethod]
        public async Task Test_Api_Seznam()
        {
            var obvestila = new LaznaObvestila();

            var seznam = ((await Api(obvestila).Seznam()).Result as OkObjectResult)?.Value as IReadOnlyList<ObvestiloDto>;

            Assert.AreEqual(
                new ObvestiloDto(4, VrstaObvestila.Opomnik, "Opomnik na termin", "Jutri ob 10:00 …",
                    new DateTime(2026, 12, 14, 10, 0, 0), false, 7),
                seznam?.Single());
        }

        [TestMethod]
        public async Task Test_Api_Neprebrana_InVsaPrebrana()
        {
            var obvestila = new LaznaObvestila { Stevilo = 5 };

            Assert.AreEqual(new SteviloDto(5), ((await Api(obvestila).Neprebrana()).Result as OkObjectResult)?.Value);
            Assert.AreEqual(new SteviloDto(5), ((await Api(obvestila, id: null).VsaPrebrana()).Result as OkObjectResult)?.Value);
            Assert.AreEqual(string.Empty, obvestila.PrejetiUporabnik);
        }

        [TestMethod]
        public async Task Test_Api_Prebrano()
        {
            var obvestila = new LaznaObvestila();
            Assert.IsInstanceOfType<NoContentResult>(await Api(obvestila).Prebrano(4));
            Assert.AreEqual((4, "ana"), (obvestila.PrejetId, obvestila.PrejetiUporabnik));

            obvestila.Uspeh = false;
            PreveriNiNajdeno(await Api(obvestila).Prebrano(99));
        }

        [TestMethod]
        public async Task Test_Api_Izbrisi()
        {
            var obvestila = new LaznaObvestila();
            Assert.IsInstanceOfType<NoContentResult>(await Api(obvestila).Izbrisi(4));

            obvestila.Uspeh = false;
            PreveriNiNajdeno(await Api(obvestila).Izbrisi(4));
        }
    }
}
