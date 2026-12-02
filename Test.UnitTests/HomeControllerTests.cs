using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Test.Controllers;
using Test.Models;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class HomeControllerTests
    {
        private static HomeController UstvariKontroler(string traceId = "zahteva-123")
        {
            var httpContext = new DefaultHttpContext { TraceIdentifier = traceId };
            return new HomeController
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext }
            };
        }

        [TestMethod]
        public void Test_Index_VrnePogled()
        {
            var controller = UstvariKontroler();

            var rezultat = controller.Index();

            Assert.IsInstanceOfType(rezultat, typeof(ViewResult));
        }

        [TestMethod]
        public void Test_Error_BrezAktivnosti_UporabiTraceIdentifier()
        {
            var prejsnja = Activity.Current;
            Activity.Current = null;
            try
            {
                var controller = UstvariKontroler("zahteva-123");

                var model = (controller.Error() as ViewResult)?.Model as ErrorViewModel;

                Assert.IsNotNull(model);
                Assert.AreEqual("zahteva-123", model.RequestId);
                Assert.IsTrue(model.ShowRequestId);
            }
            finally
            {
                Activity.Current = prejsnja;
            }
        }

        [TestMethod]
        public void Test_Error_ZAktivnostjo_UporabiIdAktivnosti()
        {
            using var aktivnost = new Activity("TestnaAktivnost").Start();
            var controller = UstvariKontroler();

            var model = (controller.Error() as ViewResult)?.Model as ErrorViewModel;

            Assert.IsNotNull(model);
            Assert.AreEqual(aktivnost.Id, model.RequestId);
        }

        [TestMethod]
        public void Test_ErrorViewModel_BrezRequestId_NePrikazeId()
        {
            var model = new ErrorViewModel { RequestId = null };

            Assert.IsFalse(model.ShowRequestId);
        }
    }
}
