using Microsoft.AspNetCore.Mvc;
using Test.Controllers;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class ProstoriControllerTests
    {
        /// <summary>
        /// Ročno napisan nadomestek storitve, da kontroler testiramo ločeno od baze.
        /// </summary>
        private sealed class LaznaProstorService : IProstorService
        {
            public List<SportniProstor> Prostori { get; } = [];

            public List<string> Mesta { get; } = [];

            public IskanjeProstorov? ZadnjeIskanje { get; private set; }

            public Task<IReadOnlyList<SportniProstor>> IsciAsync(IskanjeProstorov iskanje)
            {
                ZadnjeIskanje = iskanje;
                return Task.FromResult<IReadOnlyList<SportniProstor>>(Prostori);
            }

            public Task<SportniProstor?> PridobiAsync(int id) =>
                Task.FromResult(Prostori.FirstOrDefault(p => p.Id == id));

            public Task<IReadOnlyList<string>> PridobiMestaAsync() =>
                Task.FromResult<IReadOnlyList<string>>(Mesta);

            public Task<RazpolozljivostProstora> PridobiRazpolozljivostAsync(SportniProstor prostor) =>
                Task.FromResult(new RazpolozljivostProstora(3, new DateTime(2026, 12, 14, 18, 0, 0)));
        }

        [TestMethod]
        public async Task Test_Index_VrnePogledZRezultatiInMesti()
        {
            var service = new LaznaProstorService();
            service.Prostori.Add(new SportniProstor { Id = 1, Naziv = "Alfa" });
            service.Mesta.Add("Maribor");
            var controller = new ProstoriController(service, new LazneSlike());
            var pogoji = new IskanjeProstorov { Iskanje = "alfa", Tip = TipProstora.Bazen };

            var rezultat = await controller.Index(pogoji);

            var pogled = rezultat as ViewResult;
            Assert.IsNotNull(pogled);
            var model = pogled.Model as ProstoriIndexViewModel;
            Assert.IsNotNull(model);
            Assert.AreSame(pogoji, model.Iskanje);
            Assert.AreSame(pogoji, service.ZadnjeIskanje);
            Assert.AreEqual(1, model.Prostori.Count);
            Assert.AreEqual("Alfa", model.Prostori[0].Naziv);
            CollectionAssert.AreEqual(new List<string> { "Maribor" }, model.Mesta.ToList());
        }

        [TestMethod]
        public async Task Test_Index_BrezPogojev_UporabiPraznePogoje()
        {
            var service = new LaznaProstorService();
            var controller = new ProstoriController(service, new LazneSlike());

            var rezultat = await controller.Index(null!);

            var model = (rezultat as ViewResult)?.Model as ProstoriIndexViewModel;
            Assert.IsNotNull(model);
            Assert.IsNotNull(model.Iskanje);
            Assert.IsFalse(model.Iskanje.ImaPogoje);
            Assert.AreEqual(0, model.Prostori.Count);
        }

        [TestMethod]
        public async Task Test_Podrobnosti_BrezId_VrneNotFound()
        {
            var controller = new ProstoriController(new LaznaProstorService(), new LazneSlike());

            var rezultat = await controller.Podrobnosti(null);

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
        }

        [TestMethod]
        public async Task Test_Podrobnosti_NeobstojecProstor_VrneNotFound()
        {
            var controller = new ProstoriController(new LaznaProstorService(), new LazneSlike());

            var rezultat = await controller.Podrobnosti(42);

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
        }

        [TestMethod]
        public async Task Test_Podrobnosti_ObstojecProstor_VrnePogledSProstorom()
        {
            var service = new LaznaProstorService();
            var prostor = new SportniProstor { Id = 7, Naziv = "Dvorana" };
            service.Prostori.Add(prostor);
            var controller = new ProstoriController(service, new LazneSlike());

            var rezultat = await controller.Podrobnosti(7);

            var model = (rezultat as ViewResult)?.Model as PodrobnostiProstoraViewModel;
            Assert.IsNotNull(model);
            Assert.AreSame(prostor, model.Prostor);
            CollectionAssert.AreEqual(new[] { 11, 12 }, model.Slike.ToList());
            Assert.AreEqual(new RazpolozljivostProstora(3, new DateTime(2026, 12, 14, 18, 0, 0)), model.Razpolozljivost);
        }
    }
}
