using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;

namespace Test.Controllers.Api
{
    // REST API za sledenje izplačilom upravljalcem (US-32).
    [ApiController]
    [Route("api/izplacila")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class IzplacilaApiController : ControllerBase
    {
        private readonly IIzplacilaService _izplacila;

        public IzplacilaApiController(IIzplacilaService izplacila)
        {
            _izplacila = izplacila;
        }

        // GET: /api/izplacila – mesečna izplačila, najnovejša najprej, in skupni zneski
        [HttpGet]
        public async Task<ActionResult<PregledIzplacil>> Pridobi()
        {
            return Ok(await _izplacila.PridobiAsync(Izvajalec.Iz(User)));
        }
    }
}
