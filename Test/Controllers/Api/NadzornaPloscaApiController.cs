using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API nadzorne plošče upravljalca (US-23).
    [ApiController]
    [Route("api/nadzorna-plosca")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class NadzornaPloscaApiController : ControllerBase
    {
        private readonly INadzornaPloscaService _plosca;

        public NadzornaPloscaApiController(INadzornaPloscaService plosca)
        {
            _plosca = plosca;
        }

        // GET: /api/nadzorna-plosca
        [HttpGet]
        public async Task<ActionResult<NadzornaPlosca>> Pridobi()
        {
            return Ok(await _plosca.PridobiAsync(Izvajalec.Iz(User)));
        }
    }
}
