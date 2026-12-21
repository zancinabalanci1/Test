using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API revizijske sledi; samo za administratorja (US-41).
    [ApiController]
    [Route("api/dnevnik")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Administrator)]
    public class DnevnikApiController : ControllerBase
    {
        private readonly IDnevnikService _dnevnik;

        public DnevnikApiController(IDnevnikService dnevnik)
        {
            _dnevnik = dnevnik;
        }

        // GET: /api/dnevnik?iskanje=&od=&do=&samoNeuspesni=&stran= – 200, 400 neveljaven filter, 401, 403
        [HttpGet]
        public async Task<ActionResult<StranDnevnika>> Pregled([FromQuery] DnevnikFilter filter)
        {
            return Ok(await _dnevnik.PregledAsync(filter));
        }
    }
}
