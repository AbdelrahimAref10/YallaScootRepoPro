using Application.Features.SiteContent;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Presentation.Response;

namespace Volt.Server.Controllers.General
{
    /// <summary>Public landing page content (app store links, biography). No sign-in.</summary>
    [Route("api/general/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class SiteContentController : ControllerBase
    {
        private readonly IMediator _mediator;

        public SiteContentController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [ResponseCache(Duration = 60)]
        [ProducesResponseType(typeof(SiteContentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Get()
        {
            var result = await _mediator.Send(new GetSiteContentQuery());
            if (result.IsFailure)
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            return Ok(result.Value);
        }
    }
}
